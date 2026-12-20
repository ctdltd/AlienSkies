using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// Moons, and the planet a moon circles. A moon of the planet underfoot is drawn like a sibling planet, as a phased
/// disc once it is big enough. Standing on a moon, its planet hangs in the sky as a big banded disc lit from the side
/// the sun is on, and passes in front of the sun once per moon orbit when the orbits line up.
/// </summary>
public sealed partial class SkyRenderer
{
    private static readonly SKColor MoonLight = new(226, 222, 214);
    private static readonly SKColor MoonLabel = new(215, 215, 205, 190);

    /// <summary>A moon or the parent planet as seen this frame, for drawing (nearest last) and the info overlay.</summary>
    private readonly record struct NearBody(string Name, SiblingView View, double Altitude, double Azimuth, bool IsParent,
                                            bool Candidate, double RadiusEarth);

    private readonly List<NearBody> _nearBodies = [];

    /// <summary>How much of the host sun the parent planet hides this frame (0 to 1), for the overlay.</summary>
    private double _parentEclipse;

    /// <summary>
    /// Works out where the moons and the parent planet are, and dims any sun the parent planet covers so the sky
    /// darkens during the eclipse. Called before the sky colour is chosen.
    /// </summary>
    private void PlaceNearBodies(SkyScene scene, HorizonBasis horizon, SaverSettings s, Vector3d viewerOffsetAu, List<Sun> suns)
    {
        _nearBodies.Clear();
        _parentEclipse = 0;
        double t = scene.TimeDays;
        var frame = scene.Frame;
        double hostAt1Au = AlienSky.HostApparentMagnitude(scene.Sky.Planet, 1.0);
        var parentOffset = frame.ParentOffsetAu(t);

        if (s.ShowMoons)
        {
            foreach (var moon in scene.Moons)
            {
                var view = SiblingPlanet.ObserveBody(parentOffset + moon.OffsetAu(t, frame), viewerOffsetAu,
                    moon.RadiusEarth * SiblingPlanet.EarthRadiusAu, moon.GeometricAlbedo, hostAt1Au);
                var (alt, az) = horizon.ToHorizontal(view.Direction);
                _nearBodies.Add(new NearBody(moon.Name, view, alt, az, false, moon.Candidate, moon.RadiusEarth));
            }
        }

        if (scene.Config.MoonOf is { } self)
        {
            var view = SiblingPlanet.ObserveBody(parentOffset, viewerOffsetAu,
                self.ParentRadiusEarth * SiblingPlanet.EarthRadiusAu, self.ParentAlbedo, hostAt1Au);
            var (alt, az) = horizon.ToHorizontal(view.Direction);
            _nearBodies.Add(new NearBody(self.ParentName, view, alt, az, true, false, self.ParentRadiusEarth));

            // The planet is always nearer than the suns, so whatever part of a sun's disc it overlaps is hidden.
            var parentLocal = horizon.ToLocal(view.Direction);
            for (int i = 0; i < suns.Count; i++)
            {
                double sep = Math.Acos(Math.Clamp(Vector3d.Dot(suns[i].Local, parentLocal), -1, 1));
                double covered = AlienSky.CoveredFraction(suns[i].AngularRadius, view.AngularRadius, sep);
                if (covered <= 0) continue;
                if (i == 0) _parentEclipse = covered;
                suns[i] = suns[i] with { Magnitude = suns[i].Magnitude - 2.5 * Math.Log10(Math.Max(1 - covered, 1e-6)) };
            }
        }
        _nearBodies.Sort((a, b) => b.View.DistanceAu.CompareTo(a.View.DistanceAu)); // far first, so near ones cover them
    }

    /// <summary>Draws the moons and the parent planet, farthest first. Goes on after the suns: they are all in front of them.</summary>
    private void DrawNearBodies(SKCanvas canvas, SkyScene scene, HorizonBasis horizon, Camera cam, SaverSettings s,
                                double limit, double day, SKColor hostColor, float density)
    {
        if (_nearBodies.Count == 0) return;
        using var labelFont = new SKFont(_typeface, 12 * density);
        foreach (var body in _nearBodies)
        {
            var local = horizon.ToLocal(body.View.Direction);
            // A big planet can stick up over the horizon while its centre is below it.
            if (s.ShowGround && local.Z < -Math.Sin(body.View.AngularRadius)) continue;
            if (cam.Project(local) is not SKPoint p) continue;
            double depth = Math.Max(Vector3d.Dot(local, cam.Forward), 0.05);
            float discR = (float)(body.View.AngularRadius * cam.Focal / depth);

            if (body.IsParent)
            {
                DrawParentPlanet(canvas, scene, horizon, cam, body, local, p, discR, day, hostColor);
                continue;
            }

            bool resolved = discR >= 2.5f * density;
            if (body.View.Magnitude > limit && !resolved) continue;
            float labelOffset;
            if (discR >= 10 * density)
            {
                // Big enough to show its face: bands on a gassy moon, darker patches on a rocky one.
                DrawGlobe(canvas, scene, horizon, cam, body, local, p, discR, day, hot: false);
                labelOffset = discR + 5 * density;
            }
            else if (resolved)
            {
                DrawPhasedDisc(canvas, cam, horizon, body.View, local, p, discR, MoonLight, Lerp(PlanetNight, _skyColor, Math.Min(0.85, 1.2 * day)));
                labelOffset = discR + 5 * density;
            }
            else
            {
                float r = (float)Math.Clamp((0.9 + (limit - body.View.Magnitude) * 0.45) * s.StarScale, 0.9, 8) * density;
                byte alpha = (byte)Math.Clamp((limit - body.View.Magnitude + 0.6) / 2.5 * 255, 80, 255);
                _fill.Color = MoonLight.WithAlpha(alpha);
                canvas.DrawCircle(p, r, _fill);
                labelOffset = r + 5 * density;
            }

            if (s.LabelMagnitudeLimit > -30)
            {
                string label = body.Candidate ? $"{body.Name} (candidate)" : body.Name;
                _fill.Color = MoonLabel;
                canvas.DrawText(label, p.X + labelOffset, p.Y + 4 * density, SKTextAlign.Left, labelFont, _fill);
                ReserveLabel(label, p.X + labelOffset, p.Y + 4 * density, labelFont);
            }
        }
    }

    /// <summary>
    /// The planet a moon circles: cloud bands across its equator (which lies in its orbit plane), the lit side toward
    /// the sun, a darker limb, and an unlit side that hides the stars behind it. A hot giant's night side glows dull red.
    /// </summary>
    private void DrawParentPlanet(SKCanvas canvas, SkyScene scene, HorizonBasis horizon, Camera cam, NearBody body,
                                  Vector3d local, SKPoint p, float r, double day, SKColor sunColor)
    {
        DrawGlobe(canvas, scene, horizon, cam, body, local, p, r, day, hot: scene.Config.SemiMajorAxisAu < 0.1);

        // With the sun behind it, sunlight bent through the planet's upper atmosphere rings its edge.
        if (_parentEclipse > 0 && body.RadiusEarth >= 2)
        {
            _stroke.Color = Lerp(sunColor, SKColors.White, 0.3).WithAlpha((byte)(60 + 170 * _parentEclipse));
            _stroke.StrokeWidth = Math.Max(1.2f, r * 0.012f);
            canvas.DrawCircle(p, r, _stroke);
        }
    }

    /// <summary>
    /// A world big enough to show its face: base colour and cloud bands across its equator (taken to lie in the
    /// system's orbit plane), or darker patches on a rocky one, clipped to the lit part; a darker limb; and an unlit
    /// side that hides the stars behind it.
    /// </summary>
    private void DrawGlobe(SKCanvas canvas, SkyScene scene, HorizonBasis horizon, Camera cam, NearBody body,
                           Vector3d local, SKPoint p, float r, double day, bool hot)
    {
        var view = body.View;
        var palette = ParentPalette(body.Name, body.RadiusEarth);
        bool rocky = body.RadiusEarth < 2;

        // Unlit side: near black at night; by day the sky's own light scatters in front of it.
        var night = hot ? new SKColor(70, 18, 8) : new SKColor(10, 10, 14);
        _fill.Color = Lerp(night, _skyColor, Math.Min(0.85, 1.2 * day));
        canvas.DrawCircle(p, r, _fill);

        float starAngle = ScreenAngle(cam, horizon, local, p, view.TowardStar);
        float poleAngle = ScreenAngle(cam, horizon, local, p, PerpendicularOnSky(scene.Frame.OrbitNormal, view.Direction));

        using var lit = LitPath(r, view.PhaseAngle);
        canvas.Save();
        canvas.Translate(p.X, p.Y);
        canvas.RotateDegrees(starAngle);
        canvas.ClipPath(lit, antialias: true);
        canvas.RotateDegrees(poleAngle - starAngle - 90); // x now runs along the planet's equator

        _fill.Color = palette[0];
        canvas.DrawCircle(0, 0, r, _fill);
        uint h = Hash(body.Name);
        if (rocky)
        {
            // Dark plains scattered over the face, fixed per world, like the Moon's maria.
            for (int i = 0; i < 7; i++)
            {
                h = h * 1_664_525 + 1_013_904_223;
                float x = ((h >> 8) % 1000 / 1000f * 1.6f - 0.8f) * r, y = ((h >> 18) % 1000 / 1000f * 1.6f - 0.8f) * r;
                float size = (0.12f + (h >> 4) % 100 / 400f) * r;
                _fill.Color = palette[1].WithAlpha(150);
                canvas.DrawOval(new SKRect(x - size * 1.3f, y - size, x + size * 1.3f, y + size), _fill);
            }
        }
        else
        {
            // Cloud bands: fixed per planet, spaced by latitude so they crowd toward the limb like a globe's.
            double lat = -90;
            while (lat < 90)
            {
                h = h * 1_664_525 + 1_013_904_223;
                double width = 5 + (h >> 8) % 12;
                double top = Math.Min(lat + width, 90);
                float y0 = (float)(-r * Math.Sin(lat * Units.Deg)), y1 = (float)(-r * Math.Sin(top * Units.Deg));
                _fill.Color = palette[(int)((h >> 16) % (uint)palette.Length)].WithAlpha((byte)(110 + (h >> 4) % 120));
                canvas.DrawRect(-r, Math.Min(y0, y1), 2 * r, Math.Abs(y1 - y0), _fill);
                lat = top;
            }
        }
        // A Jupiter-like giant gets a great oval storm in its southern belt.
        if (body.RadiusEarth >= 6 && Hash(body.Name) % 3 == 0)
        {
            _fill.Color = new SKColor(196, 112, 80, 210);
            canvas.DrawOval(new SKRect(-0.42f * r, 0.30f * r, -0.12f * r, 0.42f * r), _fill);
        }
        canvas.Restore();

        // Limb darkening over the lit part, then a thin terminator shade so the crescent edge reads.
        canvas.Save();
        canvas.Translate(p.X, p.Y);
        canvas.RotateDegrees(starAngle);
        canvas.ClipPath(lit, antialias: true);
        using (var limb = SKShader.CreateRadialGradient(new SKPoint(0, 0), r,
                   [SKColors.Black.WithAlpha(0), SKColors.Black.WithAlpha(0), SKColors.Black.WithAlpha(45), SKColors.Black.WithAlpha(120)],
                   [0, 0.5f, 0.85f, 1],
                   SKShaderTileMode.Clamp))
        using (var limbPaint = new SKPaint { IsAntialias = true, Shader = limb })
            canvas.DrawCircle(0, 0, r, limbPaint);
        canvas.Restore();

    }

    /// <summary>The lit part of a disc of radius <paramref name="r"/> centred on the origin, with the star toward +x.</summary>
    private static SKPath LitPath(float r, double phaseAngle)
    {
        double cosA = Math.Cos(phaseAngle);
        float e = (float)(r * Math.Abs(cosA));
        using var builder = new SKPathBuilder();
        builder.ArcTo(new SKRect(-r, -r, r, r), -90, 180, true);
        builder.ArcTo(new SKRect(-e, -r, e, r), 90, cosA >= 0 ? 180 : -180, false);
        builder.Close();
        return builder.Detach();
    }

    /// <summary>On-screen angle, degrees, of a direction along the sky at <paramref name="local"/> (0 = right, 90 = down).</summary>
    private static float ScreenAngle(Camera cam, HorizonBasis horizon, Vector3d local, SKPoint p, Vector3d alongSky)
    {
        if (alongSky == Vector3d.Zero) return 0;
        var nudged = (local + horizon.ToLocal(alongSky) * 0.002).Normalized();
        return cam.Project(nudged) is SKPoint q && (q - p).Length > 1e-4f
            ? (float)(Math.Atan2(q.Y - p.Y, q.X - p.X) / Units.Deg)
            : 0;
    }

    /// <summary>The part of <paramref name="v"/> across the line of sight <paramref name="direction"/>, normalised.</summary>
    private static Vector3d PerpendicularOnSky(Vector3d v, Vector3d direction)
    {
        var across = v - direction * Vector3d.Dot(v, direction);
        return across.Length < 1e-9 ? Vector3d.Zero : across.Normalized();
    }

    /// <summary>Base colour then band colours: Jupiter tans, Saturn golds, ice-giant blues, or a rocky world's greys.</summary>
    private static SKColor[] ParentPalette(string name, double radiusEarth)
    {
        if (radiusEarth < 2)
            return [new(178, 174, 166), new(112, 108, 102)];
        if (radiusEarth < 6)
            return Hash(name) % 2 == 0
                ? [new(120, 170, 210), new(90, 140, 200), new(150, 195, 225)]   // Neptune
                : [new(170, 215, 220), new(150, 200, 210), new(190, 228, 230)]; // Uranus
        return (Hash(name) % 3) switch
        {
            0 => [new(222, 200, 168), new(176, 132, 96), new(236, 222, 196), new(160, 110, 80), new(206, 176, 140)], // Jupiter
            1 => [new(226, 206, 156), new(200, 176, 120), new(238, 224, 184), new(214, 190, 140)],                   // Saturn
            _ => [new(214, 194, 176), new(184, 150, 132), new(230, 214, 198), new(196, 170, 150)], // rosier
        };
    }

    private static uint Hash(string name)
    {
        unchecked
        {
            uint h = 2_166_136_261;
            foreach (char c in name.ToUpperInvariant()) h = (h ^ c) * 16_777_619;
            return h;
        }
    }

    /// <summary>Overlay lines for the parent planet (standing on a moon) and the moons in the sky; empty when there are none.</summary>
    private IEnumerable<string> NearBodySummary(SkyScene scene)
    {
        foreach (var b in _nearBodies.Where(b => b.IsParent))
        {
            double across = 2 * b.View.AngularRadius / Units.Deg;
            string where = b.Altitude < -b.View.AngularRadius ? "below the horizon" : $"altitude {b.Altitude / Units.Deg:0}°";
            string eclipse = _parentEclipse >= 0.999 ? "  ·  hiding the sun"
                : _parentEclipse > 0 ? $"  ·  covering {_parentEclipse:0%} of the sun" : "";
            yield return $"{b.Name} fills {across:0.#}° of the sky, {b.View.IlluminatedFraction:0%} lit, {where}{eclipse}";
        }
        var moons = _nearBodies.Where(b => !b.IsParent).OrderBy(b => b.View.Magnitude).ToList();
        if (moons.Count == 0) yield break;
        string Describe(NearBody m)
        {
            string name = m.Candidate ? $"{m.Name} (candidate)" : m.Name;
            if (m.Altitude < 0) return $"{name} below the horizon";
            double across = 2 * m.View.AngularRadius / Units.Deg;
            string size = across >= 0.1 ? $"{across:0.#}° wide" : $"mag {m.View.Magnitude:0.0}";
            return $"{name} {size}, {m.View.IlluminatedFraction:0%} lit (az {m.Azimuth / Units.Deg:0}°, alt {m.Altitude / Units.Deg:0}°)";
        }
        string label = scene.Config.MoonOf is null ? (moons.Count == 1 ? "Moon" : "Moons") : "Other moons";
        yield return $"{label}: {string.Join(", ", moons.Take(3).Select(Describe))}{(moons.Count > 3 ? $"  ·  {moons.Count - 3} more" : "")}";
    }
}

using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// SkiaSharp renderer: a rectilinear (gnomonic) camera standing on the planet.
/// Shared by every host (Windows screen saver, Android screen saver, Android live wallpaper);
/// each host just hands it an <see cref="SKCanvas"/>.
/// </summary>
public sealed partial class SkyRenderer : IDisposable
{
    private static readonly SKColor NightSky = new(3, 4, 12);
    private static readonly SKColor DaySky = new(78, 120, 190);
    private static readonly SKColor NightGround = new(14, 12, 10);
    private static readonly SKColor DayGround = new(52, 48, 40);
    private static readonly SKColor SolGold = new(255, 210, 90);

    private readonly SKTypeface _typeface =
        SKTypeface.FromFamilyName(OperatingSystem.IsWindows() ? "Segoe UI" : OperatingSystem.IsMacOS() ? "Helvetica Neue" : "sans-serif") ?? SKTypeface.Default;
    private readonly SKPaint _fill = new() { IsAntialias = true, Style = SKPaintStyle.Fill };
    private readonly SKPaint _stroke = new() { IsAntialias = true, Style = SKPaintStyle.Stroke };

    /// <summary>The viewer's own time of day, for dimming daylight during their night. Null = this device's clock.</summary>
    public Func<TimeSpan>? LocalTimeOfDay { get; set; }

    /// <param name="azimuthOffsetDeg">Extra yaw: the next monitor of a panorama, or a live-wallpaper home-screen swipe.</param>
    /// <param name="density">Device pixels per logical pixel (1 on a typical desktop, ~3 on phones).</param>
    public void Draw(SKCanvas canvas, SKSizeI size, SkyScene scene, SaverSettings s,
                     double azimuthOffsetDeg = 0, float density = 1f)
    {
        if (scene.Flight is { } flight) DrawFlight(canvas, size, flight, s, azimuthOffsetDeg, density);
        else DrawSurface(canvas, size, scene, s, azimuthOffsetDeg, density);
    }

    /// <summary>The view from a planet's surface (everything except flights).</summary>
    private void DrawSurface(SKCanvas canvas, SKSizeI size, SkyScene scene, SaverSettings s,
                             double azimuthOffsetDeg, float density)
    {
        double t = scene.TimeDays;
        var horizon = scene.Frame.Horizon(t);
        var planetOffset = scene.Frame.PlanetOffsetAu(t);
        // Host first, then companions: a second star in a wide binary, or the partner in a circumbinary pair.
        var suns = scene.Sky.SunsFromPlanet(planetOffset, t, s.ShowVariableStars)
            .Select(v => new Sun(v.Name, horizon.ToLocal(v.Direction), v.DistanceAu, v.ApparentMagnitude, v.AngularRadius,
                                 BvToColor(v.ColorBV, s.ColorBoost), v.VisibleFraction, v.Variation))
            .ToList();
        // Standing on a moon, its planet can pass in front of a sun and darken the sky.
        PlaceNearBodies(scene, horizon, s, planetOffset, suns);
        var hostColor = suns[0].Color;
        var sunsToDraw = suns.ToList(); // a black hole draws the ones behind it itself, lensed

        // Daylight: 0 at astronomical twilight (-18°), full once a sun is 6° up, scaled by how bright
        // it looks. Our Sun (mag -26.7) gives full daylight; a dim red dwarf seen from a close orbit
        // (TRAPPIST-1 from planet e, about -21) gives a deep-twilight sky, and so does Toliman (about -19)
        // standing alone in the sky of an α Cen A planet. With two suns up, the brighter one wins.
        double day = 0;
        var skyTint = hostColor;
        if (s.Atmosphere)
        {
            foreach (var sun in suns)
            {
                double d = SmoothStep(-18 * Units.Deg, 6 * Units.Deg, sun.Altitude) * sun.Strength;
                if (d > day) (day, skyTint) = (d, sun.Color);
            }
        }
        // Daylight brightness turns the whole effect down (sky, ground, wash-out), and more so during the viewer's
        // own night, so a sunlit alien noon doesn't light up a dark bedroom. The sun itself still shines.
        day *= s.DaylightScale(LocalTimeOfDay?.Invoke() ?? DateTime.Now.TimeOfDay);
        _skyColor = Lerp(NightSky, Lerp(DaySky, skyTint, 0.35), day);
        canvas.Clear(_skyColor);
        // Daylight washes stars out. "Stars in daylight" holds back part of that wash, for the stars only:
        // the sky itself still brightens, so the stars show over a blue sky.
        double starDay = day * (1 - Math.Clamp(s.StarsInDaylight, 0, 1));
        // Inside a globular cluster its glow brightens the whole sky, so the eye sees fewer faint stars.
        double darkLimit = s.LimitingMagnitude - (scene.Sky.Cluster?.LeastLimitDrop ?? 0);
        double limit = darkLimit - starDay * (darkLimit + 3.5);

        var cam = new Camera(size, s.ViewAzimuthDeg + azimuthOffsetDeg, s.ViewAltitudeDeg, s.FieldOfViewDeg);
        _placedNames.Clear();

        if (scene.Sky.Galaxies is { } galaxies)
        {
            if (s.ShowMilkyWay) DrawGalaxySky(canvas, size, galaxies, horizon, cam, s, s.ViewAzimuthDeg + azimuthOffsetDeg, day, density);
        }
        else if (s.ShowMilkyWay) DrawMilkyWay(canvas, size, scene, horizon, s, s.ViewAzimuthDeg + azimuthOffsetDeg, day);
        if (scene.Sky.Cluster is { } cluster) DrawClusterGlow(canvas, size, cluster, horizon, s, s.ViewAzimuthDeg + azimuthOffsetDeg, day);
        // Stars kept through daylight need to stand out against a blue sky, not blend into it.
        _daylightStarBoost = (float)Math.Max(0, day - starDay);
        if (s.ShowOrbitPlane) DrawOrbitPlane(canvas, scene, horizon, cam, starDay, density);
        if (s.ShowConstellations) DrawConstellations(canvas, size, scene, horizon, cam, s, starDay, density);
        DrawStars(canvas, scene, horizon, cam, s, limit, density);
        if (s.ShowSiblingPlanets) DrawSiblings(canvas, scene, horizon, cam, s, planetOffset, limit, density);
        else _siblingSightings.Clear();
        // A black hole bends everything drawn so far (stars, Milky Way, figures) around itself.
        if (scene.Sky.BlackHole is not null) DrawBlackHole(canvas, size, scene, horizon, cam, s, planetOffset, limit, starDay, day, density, sunsToDraw);
        else _blackHoleSighting = null;
        // A neutron star's beams and disk go under the suns, so the star itself (drawn as a sun) sits on top.
        if (scene.Sky.NeutronStar is not null) DrawNeutronStar(canvas, scene, horizon, cam, s, planetOffset, day, density);
        else _neutronSighting = null;
        // Names go on after the stars and planets, so they can step around those labels.
        if (s.ShowConstellations && s.ShowConstellationNames)
            DrawConstellationNames(canvas, size, Lerp(new SKColor(140, 175, 235), new SKColor(235, 240, 255), _daylightStarBoost)
                .WithAlpha((byte)(140 * (1 - starDay) + 110 * _daylightStarBoost)), density);
        // Nearer suns pass in front. One crossing a hotter star's face shows as a dark disc against it.
        double brightestSurface = suns.Max(x => x.SurfaceBrightness);
        foreach (var sun in sunsToDraw.OrderByDescending(x => x.DistanceAu))
        {
            // Only against a larger disc: a star covering a far smaller one (a neutron star) is no dark silhouette.
            bool inTransit = suns.Any(o => o.DistanceAu > sun.DistanceAu && o.VisibleFraction < 1 && o.AngularRadius > sun.AngularRadius);
            DrawSun(canvas, sun, cam, density, inTransit ? sun.SurfaceBrightness / brightestSurface : 1);
        }
        // Moons and the planet a moon circles are nearer than any sun, so they go on top.
        DrawNearBodies(canvas, scene, horizon, cam, s, limit, day, hostColor, density);
        if (scene.Starship is { } ship) DrawStarship(canvas, size, ship, cam, density);
        if (s.ShowGround) DrawGround(canvas, cam, size, day);
        float infoTop = size.Height;
        if (s.ShowInfo)
        {
            string? variableLine = s.ShowVariableStars && scene.Sky.HostVariable is { } hv ? hv.Star.Describe(hv.At(t)) : null;
            infoTop = DrawInfo(canvas, size, scene, horizon, suns, s.MarkSol, s.DriftInfo, density, variableLine);
        }
        if (s.MarkSol) DrawSolPointer(canvas, size, scene, horizon, cam, infoTop, s.ShowGround, density);
    }

    private void DrawStars(SKCanvas canvas, SkyScene scene, HorizonBasis horizon, Camera cam,
                           SaverSettings s, double limit, float density, bool labels = true)
    {
        using var labelFont = new SKFont(_typeface, 12 * density);
        double t = scene.TimeDays;
        foreach (var star in scene.Sky.Stars)
        {
            bool isSol = star.IsSol && s.MarkSol;
            // A variable star's light swings around its catalog level: a Mira can climb out of sight and back, a flare pop up.
            double mag = star.ApparentMagnitude, bv = star.ColorBV;
            if (star.Variable is { } variable)
            {
                if (!s.ShowVariableStars)
                {
                    if (mag > s.LimitingMagnitude) continue; // only kept for its brightest moments
                }
                else
                {
                    var light = variable.At(t);
                    mag += light.DeltaMagnitude;
                    bv += light.DeltaBV;
                }
            }
            if (mag > limit && !isSol) continue;

            var local = horizon.ToLocal(star.Direction);
            if (s.ShowGround && local.Z < 0) continue;
            if (cam.Project(local) is not SKPoint p) continue;

            if (mag <= limit)
            {
                float r = (float)Math.Clamp((0.7 + (limit - mag) * 0.45) * s.StarScale, 0.6, 7) * density;
                byte alpha = (byte)Math.Clamp((limit - mag + 0.6) / 2.5 * 255, 60, 255);
                var color = BvToColor(bv, s.ColorBoost);
                if (_daylightStarBoost > 0)
                {
                    // On a bright sky: whiter, more opaque and a touch larger, with a darker rim so faint ones still read.
                    float k = _daylightStarBoost;
                    color = Lerp(color, SKColors.White, 0.5 * k);
                    alpha = (byte)(alpha + (255 - alpha) * k);
                    r *= 1 + 0.35f * k;
                    _fill.Color = new SKColor(20, 30, 60, (byte)(70 * k));
                    canvas.DrawCircle(p, r + 1.2f * density, _fill);
                }
                if (star.ApparentMagnitude < BrightStarHalo)
                {
                    // Brighter than any star in Earth's sky (a giant a fraction of a light-year off, inside a globular
                    // cluster): a soft halo, growing with brightness, so it doesn't stop at the size cap.
                    float halo = r * (float)Math.Min(1.6 + 0.35 * (BrightStarHalo - star.ApparentMagnitude), 5);
                    _fill.Color = color.WithAlpha((byte)(alpha * 0.16));
                    canvas.DrawCircle(p, halo, _fill);
                    _fill.Color = color.WithAlpha((byte)(alpha * 0.22));
                    canvas.DrawCircle(p, (r + halo) * 0.5f, _fill);
                }
                _fill.Color = color.WithAlpha(alpha);
                canvas.DrawCircle(p, r, _fill);
            }

            if (!labels) continue;
            if (isSol)
            {
                _stroke.Color = SolGold.WithAlpha(200);
                _stroke.StrokeWidth = 1.2f * density;
                canvas.DrawCircle(p, 9 * density, _stroke);

                double ly = star.DistanceParsecs * Units.LightYearsPerParsec;
                _fill.Color = SolGold;
                float x = p.X + 12 * density;
                string detail = $"{ly:#,0.#} ly · mag {star.ApparentMagnitude:0.0}";
                if (SolFactsFor(scene).Figure is string figure) detail += $" · in {figure}";
                canvas.DrawText("Sun (Sol)", x, p.Y - 1 * density, SKTextAlign.Left, labelFont, _fill);
                canvas.DrawText(detail, x, p.Y + labelFont.Spacing - 1 * density, SKTextAlign.Left, labelFont, _fill);
                ReserveLabel("Sun (Sol)", x, p.Y - 1 * density, labelFont);
                ReserveLabel(detail, x, p.Y + labelFont.Spacing - 1 * density, labelFont);
            }
            // Labels go by the catalog level, so a flare doesn't flash a name on and off.
            else if (star.Name is not null && star.ApparentMagnitude < s.LabelMagnitudeLimit)
            {
                _fill.Color = new SKColor(200, 210, 230, 170);
                canvas.DrawText(star.Name, p.X + 6 * density, p.Y + 4 * density, SKTextAlign.Left, labelFont, _fill);
                ReserveLabel(star.Name, p.X + 6 * density, p.Y + 4 * density, labelFont);
            }
        }
    }

    /// <summary>Stars brighter than this magnitude get a halo (Sirius, the brightest from Earth, is −1.5).</summary>
    private const double BrightStarHalo = -3;

    private float _daylightStarBoost;
    private SKColor _skyColor = NightSky;

    private void DrawConstellations(SKCanvas canvas, SKSizeI size, SkyScene scene, HorizonBasis horizon, Camera cam,
                                    SaverSettings s, double day, float density, bool labels = true)
    {
        bool names = s.ShowConstellationNames && labels;
        if (names) BeginConstellationNames();
        // Blue figures vanish on a blue sky, so they turn pale as kept-through-daylight stars do.
        _stroke.Color = Lerp(new SKColor(110, 150, 220), new SKColor(235, 240, 255), _daylightStarBoost)
            .WithAlpha((byte)(90 * (1 - day) + 70 * _daylightStarBoost));
        _stroke.StrokeWidth = 1f * density;
        foreach (var (constellation, fromId, toId) in scene.ConstellationLines)
        {
            if (!scene.StarsById.TryGetValue(fromId, out var a) || !scene.StarsById.TryGetValue(toId, out var b)) continue;
            var la = horizon.ToLocal(a.Direction);
            var lb = horizon.ToLocal(b.Direction);
            if (s.ShowGround && (la.Z < 0 || lb.Z < 0)) continue;
            if (cam.Project(la) is SKPoint pa && cam.Project(lb) is SKPoint pb)
            {
                canvas.DrawLine(pa, pb, _stroke);
                if (names) { AddFigureStar(constellation, pa, size); AddFigureStar(constellation, pb, size); }
            }
        }
    }

    /// <summary>Smallest disc radius a sun is drawn with, and the smallest radius its glow is sized from, in density-independent pixels.</summary>
    private const float MinSunRadius = 1, MinSunGlowBase = 3;

    /// <param name="relativeSurface">Surface brightness against the brightest sun's, for a sun crossing another's face,
    /// so a cool red dwarf in front of a hotter star shows dark. 1 otherwise.</param>
    private void DrawSun(SKCanvas canvas, Sun sun, Camera cam, float density, double relativeSurface = 1)
    {
        if (cam.Project(sun.Local) is not SKPoint p) return;
        // True angular size, so a sun's width shows its star's radius and how close the planet is. The floor only keeps
        // the smallest from vanishing: on a phone at 100° a 3 dp one drew every sun under about 0.9° (ours is 0.53°) alike.
        float r = (float)Math.Max(MinSunRadius * density, sun.AngularRadius * cam.Focal);
        // A fainter sun gets a tighter glow: 6 disc radii for a full-daylight star, 2 for one too faint to light the sky.
        // Small discs keep the glow of a larger one, so a tiny sun still stands out from the stars.
        float glowR = Math.Max(r, MinSunGlowBase * density) * (float)(2 + 4 * sun.Strength);
        // A variable sun's glow swells in a flare and shrinks as it fades, beyond what the magnitude alone shows once
        // a sun is bright enough for full daylight.
        double v = sun.Variation;
        glowR *= (float)Math.Clamp(Math.Pow(v, 0.3), 0.6, 2.5);
        byte glowAlpha = (byte)Math.Clamp(150 * Math.Pow(v, 0.5), 35, 235);

        // A brown dwarf's dim face glows faintly and reads as deep colour rather than paled towards white.
        double face = sun.DiscBrightness;
        using (var glow = SKShader.CreateRadialGradient(p, glowR, [sun.Color.WithAlpha((byte)(glowAlpha * Math.Sqrt(face))), sun.Color.WithAlpha(0)], SKShaderTileMode.Clamp))
        using (var glowPaint = new SKPaint { IsAntialias = true, Shader = glow })
            canvas.DrawCircle(p, glowR, glowPaint);

        var disc = Lerp(sun.Color, SKColors.White, 0.4 * face); // the disc itself reads paler than its glow
        if (v > 1) disc = Lerp(disc, SKColors.White, Math.Clamp((v - 1) / 3, 0, 0.8)); // a flare's white-hot flash
        double shade = Math.Pow(relativeSurface, 0.3) * Math.Min(1, Math.Pow(v, 0.35));
        _fill.Color = Lerp(SKColors.Black, disc, face * Math.Clamp(shade, 0.25, 1));
        canvas.DrawCircle(p, r, _fill);
    }

    private void DrawGround(SKCanvas canvas, Camera cam, SKSizeI size, double day)
    {
        // The horizon is a great circle, so in a gnomonic projection it is a straight line.
        var a = cam.Project(Camera.Local(cam.AzimuthRad - 0.6, 0));
        var b = cam.Project(Camera.Local(cam.AzimuthRad + 0.6, 0));
        if (a is not SKPoint p1 || b is not SKPoint p2 || Math.Abs(p2.X - p1.X) < 1e-3) return;

        float slope = (p2.Y - p1.Y) / (p2.X - p1.X);
        float y0 = p1.Y - slope * p1.X, yW = y0 + slope * size.Width;
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, y0);
        builder.LineTo(size.Width, yW);
        builder.LineTo(size.Width, size.Height + 1);
        builder.LineTo(0, size.Height + 1);
        builder.Close();
        using var path = builder.Detach();
        _fill.Color = Lerp(NightGround, DayGround, day);
        canvas.DrawPath(path, _fill);
    }

    /// <returns>The top of the text block, so other overlay pieces can keep clear of it.</returns>
    private float DrawInfo(SKCanvas canvas, SKSizeI size, SkyScene scene, HorizonBasis horizon,
                          IReadOnlyList<Sun> suns, bool markSol, bool drift, float density, string? variableLine = null)
    {
        var c = scene.Config;
        var p = scene.Sky.Planet;
        var moon = c.MoonOf;
        string spin = c.TidallyLocked ? (moon is null ? "tidally locked" : $"locked facing {moon.ParentName}")
            : $"day {Math.Abs(c.RotationPeriodHours):0.#} h";
        string imaginary = p.IsImaginary && !p.PlanetName.Contains("imaginary", StringComparison.OrdinalIgnoreCase) ? "imaginary " : "";
        string orbit = moon is null
            ? $"orbit {c.SemiMajorAxisAu:0.###} AU / {c.OrbitalPeriodDays:0.##} d"
            : $"orbit {moon.DistanceAu * MoonDefinition.KmPerAu:#,0} km / {moon.PeriodDays:0.##} d round {moon.ParentName}";
        var lines = new List<string>
        {
            moon is null
                ? $"The sky from {imaginary}{p.PlanetName}  ·  orbiting {p.HostName}, {scene.DistanceFromEarthLy:#,0.#} ly from Earth"
                : $"The sky from {imaginary}{p.PlanetName}{(moon.Candidate ? " (candidate exomoon)" : "")}  ·  a moon of {moon.ParentName}, " +
                  $"orbiting {p.HostName}, {scene.DistanceFromEarthLy:#,0.#} ly from Earth",
            $"Viewed from {c.LocationText}",
            $"{char.ToUpperInvariant(orbit[0])}{orbit[1..]}  ·  {spin}  ·  " +
            $"{LocalTimeText(scene, horizon, suns[0])}  ·  {suns[0].Name} at {suns[0].Altitude / Units.Deg:0}° altitude, mag {suns[0].Magnitude:0.0}",
        };
        if (scene.Sky.Cluster is { } inCluster)
            lines.Add($"Inside {inCluster.Cluster.Name}: {inCluster.Stars.Count:#,0} of its brightest stars are drawn where a model of the cluster " +
                      "puts them (made-up places, real numbers); the glow is the millions more");
        else if (scene.Sky.Galaxies is { } galaxies)
            lines.Add(GalaxySummary(galaxies));
        else if (scene.Sky.IsSparse)
            lines.Add("Far from Earth: our star catalogs miss many of the stars near here, so this sky looks emptier than it is");
        string[] ordinals = ["Second", "Third", "Fourth", "Fifth"];
        foreach (var (sun, i) in suns.Skip(1).Select((s, i) => (s, i)))
            lines.Add($"{(i < ordinals.Length ? ordinals[i] : "Another")} sun {sun.Name}: {sun.Altitude / Units.Deg:0}° altitude, mag {sun.Magnitude:0.0}, {sun.DistanceAu:0.#} AU away");
        lines.AddRange(NearBodySummary(scene));
        if (SiblingSummary() is string siblings) lines.Add(siblings);
        if (BlackHoleSummary() is string blackHole) lines.Add(blackHole);
        if (NeutronStarSummary() is string neutronStar) lines.Add(neutronStar);
        if (scene.Sky.BrownDwarf is { } bd) lines.Add(BrownDwarfSummary(bd));
        if (variableLine is not null) lines.Add(variableLine);

        // Where to look for home, even when it is off-screen or below the horizon.
        if (markSol && scene.StarsById.TryGetValue(AlienSky.SolId, out var sol))
        {
            var (alt, az) = horizon.ToHorizontal(sol.Direction);
            string where = alt < 0 ? "below the horizon" : $"azimuth {az / Units.Deg:0}°, altitude {alt / Units.Deg:0}°";
            lines.Add($"Sun (Sol): {where}{SolDescription(scene)}  ·  this light left it {sol.DistanceParsecs * Units.LightYearsPerParsec:#,0.#} years ago");
        }

        using var font = new SKFont(_typeface, 13 * density);
        // Shrink to fit narrow screens (phones in portrait).
        float widest = lines.Max(l => font.MeasureText(l));
        float maxWidth = size.Width - 32 * density;
        if (widest > maxWidth) font.Size *= 0.97f * maxWidth / widest; // a little slack: glyph metrics do not scale exactly

        _fill.Color = new SKColor(210, 215, 225, 160);
        var (x, lift) = OverlayDrift(size, lines.Max(l => font.MeasureText(l)), density, drift);
        float y = size.Height - 16 * density - lift - (lines.Count - 1) * font.Spacing;
        float top = y - font.Size;
        foreach (var line in lines)
        {
            canvas.DrawText(line, x, y, SKTextAlign.Left, font, _fill);
            y += font.Spacing;
        }
        return top;
    }

    // ---- helpers -----------------------------------------------------------

    /// <summary>A star close enough to show a disc and light the sky: the host, or a companion in a multiple system.</summary>
    private readonly record struct Sun(string Name, Vector3d Local, double DistanceAu, double Magnitude, double AngularRadius,
                                       SKColor Color, double VisibleFraction = 1, double Variation = 1)
    {
        /// <summary>Light per unit of disc area, eclipse and variability aside (it depends only on the star's temperature).</summary>
        public double SurfaceBrightness =>
            Math.Pow(10, -0.4 * Magnitude) / Math.Max(VisibleFraction, 1e-4) / Math.Max(Variation, 1e-4) / (AngularRadius * AngularRadius);

        public double Altitude => Math.Asin(Math.Clamp(Local.Z, -1, 1));

        /// <summary>
        /// How bright the disc itself is drawn, 0 to 1: 1 for any star (even a red dwarf's surface outshines the full
        /// Moon's many times over), less for a disc whose light per area is below about three full Moons' worth.
        /// Only brown dwarfs get there: a T dwarf's face is a dull glowing red, a Y dwarf's all but black.
        /// </summary>
        public double DiscBrightness
        {
            get
            {
                // Full Moon: magnitude −12.7 over a disc 0.26° in radius. Reference: three times its surface brightness.
                const double MoonRadius = 0.26 * Math.PI / 180, Reference = -12.7 - 1.2;
                double perArea = Magnitude + 2.5 * Math.Log10(AngularRadius * AngularRadius / (MoonRadius * MoonRadius));
                return Math.Clamp(Math.Pow(10, -0.1 * (perArea - Reference)), 0.03, 1); // fourth root: eyes adapt
            }
        }

        /// <summary>0 for a star too faint to light the sky (mag -12), 1 for full daylight (mag -26).</summary>
        public double Strength => Math.Clamp((-Magnitude - 12) / 14.0, 0, 1);
    }

    /// <summary>One overlay line for a brown dwarf host: what it is, and that nearly all its light is out of sight.</summary>
    private static string BrownDwarfSummary(BrownDwarf bd)
    {
        double share = VisibleShare(bd);
        string visible = (share * 100).ToString("G2", System.Globalization.CultureInfo.InvariantCulture) + "%";
        return $"Brown dwarf {bd.Name} ({bd.SpectralType}): {bd.MassJupiter:0} Jupiter masses, {bd.RadiusSolar / 0.10045:0.0}× Jupiter's size, " +
               $"{bd.TemperatureK:#,0} K  ·  {visible} of its light is visible; the rest is infrared";
    }

    /// <summary>
    /// Share of a brown dwarf's light the eye could see: its V-band light against its total, the way the Sun's
    /// (M_V 4.83, M_bol 4.74, about 45% visible by this measure) compares.
    /// </summary>
    private static double VisibleShare(BrownDwarf bd)
    {
        double vRelative = Math.Pow(10, -0.4 * (bd.AbsoluteV - Units.SunAbsoluteV));
        return Math.Clamp(0.45 * vRelative / bd.LuminositySolar, 0, 1);
    }

    /// <summary>Black-body star colour (<see cref="StarColor"/>), saturated by the "Star colour boost" setting.</summary>
    private static SKColor BvToColor(double bv, double boost)
    {
        var (r, g, b) = StarColor.FromBV(bv, boost);
        static byte B(double v) => (byte)Math.Clamp(Math.Round(v * 255), 0, 255);
        return new SKColor(B(r), B(g), B(b));
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static SKColor Lerp(SKColor a, SKColor b, double t) => new(
        (byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t));

    public void Dispose()
    {
        _fill.Dispose();
        _stroke.Dispose();
        _milkyWayPaint.Dispose();
        _milkyWaySurface?.Dispose();
        DisposeBlackHole();
        DisposeNeutronStar();
        DisposeClusterGlow();
        DisposeGalaxyGlow();
        _typeface.Dispose();
    }

    /// <summary>Rectilinear camera in the observer's local (east, north, up) frame.</summary>
    private readonly struct Camera
    {
        private readonly Vector3d _forward, _right, _up;
        private readonly float _cx, _cy;
        public readonly double Focal;
        public readonly double AzimuthRad;

        public Camera(SKSizeI size, double azimuthDeg, double altitudeDeg, double fovDeg)
        {
            AzimuthRad = azimuthDeg * Units.Deg;
            double alt = Math.Clamp(altitudeDeg, -89, 89) * Units.Deg;
            _forward = Local(AzimuthRad, alt);
            _right = Vector3d.Cross(_forward, Vector3d.UnitZ).Normalized();
            _up = Vector3d.Cross(_right, _forward);
            _cx = size.Width / 2f;
            _cy = size.Height / 2f;
            // Field of view applies to the longer screen edge, so portrait phones keep a wide sky.
            float halfLong = Math.Max(_cx, _cy);
            Focal = halfLong / Math.Tan(Math.Clamp(fovDeg, 10, 160) * Units.Deg / 2);
        }

        /// <summary>Unit vector in (east, north, up) for an azimuth (from north, toward east) and altitude.</summary>
        public static Vector3d Local(double az, double alt) =>
            new(Math.Cos(alt) * Math.Sin(az), Math.Cos(alt) * Math.Cos(az), Math.Sin(alt));

        public Vector3d Forward => _forward;
        public float CenterX => _cx;
        public float CenterY => _cy;

        /// <summary>Which way to turn toward a direction on screen (+x right, +y down), even when it is behind the camera.</summary>
        public SKPoint ScreenDirection(Vector3d local) =>
            new((float)Vector3d.Dot(local, _right), -(float)Vector3d.Dot(local, _up));

        /// <summary>The local direction seen at a pixel: the inverse of <see cref="Project"/>.</summary>
        public Vector3d Unproject(float px, float py) =>
            (_forward * Focal + _right * (px - _cx) + _up * (_cy - py)).Normalized();

        /// <summary>
        /// The transform that draws a square picture of <paramref name="pixels"/> a side lying in a plane in space: its middle
        /// at <paramref name="centre"/>, its right edge at centre + <paramref name="u"/>, its top at centre + <paramref name="v"/>.
        /// </summary>
        public SKMatrix PlaneMatrix(Vector3d centre, Vector3d u, Vector3d v, int pixels)
        {
            double k = 2.0 / pixels;
            var (dx, dy, origin) = (u * k, v * -k, centre - u + v);
            var (forward, right, up) = (_forward, _right, _up);
            var (focal, cx, cy) = (Focal, _cx, _cy);
            float X(Vector3d p) => (float)(focal * Vector3d.Dot(p, right) + cx * Vector3d.Dot(p, forward));
            float Y(Vector3d p) => (float)(-focal * Vector3d.Dot(p, up) + cy * Vector3d.Dot(p, forward));
            float Z(Vector3d p) => (float)Vector3d.Dot(p, forward);
            return new SKMatrix(X(dx), X(dy), X(origin), Y(dx), Y(dy), Y(origin), Z(dx), Z(dy), Z(origin));
        }

        public SKPoint? Project(Vector3d local)
        {
            double depth = Vector3d.Dot(local, _forward);
            if (depth <= 1e-3) return null;
            double x = Vector3d.Dot(local, _right) / depth * Focal;
            double y = Vector3d.Dot(local, _up) / depth * Focal;
            if (Math.Abs(x) > 4 * _cx || Math.Abs(y) > 4 * _cy) return null;
            return new SKPoint(_cx + (float)x, _cy - (float)y);
        }
    }
}

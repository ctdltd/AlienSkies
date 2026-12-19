using System.Diagnostics;
using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// A neutron star in the sky: the star itself is drawn as a sun (a tiny, brilliant point; see <see cref="AlienSky"/>),
/// and here go what surrounds it: a pulsar's two sweeping beams, an X-ray binary's accretion disk, its label and the
/// overlay line.
/// <para>
/// The beams are radio waves and X-rays, invisible to the eye, and a millisecond pulsar turns hundreds of times a
/// second, so they are drawn as faint light, slowed to one turn every <see cref="SaverSettings.PulsarBeamSeconds"/>.
/// The spin axis leans 20° from the orbit's axis and each beam sits 70° from the spin axis, so as it turns a beam
/// passes close to the planet, and when it points straight at it the star flashes.
/// </para>
/// </summary>
public sealed partial class SkyRenderer
{
    private const double SpinAxisLean = 20 * Units.Deg, MagneticTilt = 70 * Units.Deg, BeamHalfWidth = 5 * Units.Deg;

    /// <summary>
    /// A neutron star's disk is drawn at least this wide (radius), or from a planet far enough out to be safe it would be
    /// a few pixels across; the overlay states the enlargement, as for a black hole's ring.
    /// </summary>
    private const double MinNeutronDiskRadius = 5 * Units.Deg;

    /// <summary>Seconds on the clock that turns pulsar beams. Null = a clock of the renderer's own.</summary>
    public Func<double>? PulsarClockSeconds { get; set; }
    private readonly Stopwatch _pulsarClock = Stopwatch.StartNew();

    private readonly SKPaint _beamPaint = new() { IsAntialias = true, BlendMode = SKBlendMode.Plus, Color = SKColors.White };

    /// <summary>What the overlay says about the neutron star this frame, or null when there is none.</summary>
    private (NeutronStar Star, double DistanceAu, double TurnSeconds, double DiskEnlarged)? _neutronSighting;

    private void DrawNeutronStar(SKCanvas canvas, SkyScene scene, HorizonBasis horizon, Camera cam, SaverSettings s,
                                 Vector3d planetOffset, double day, float density)
    {
        var ns = scene.Sky.NeutronStar!;
        _neutronSighting = null;
        if (scene.Sky.NeutronStarFromPlanet(planetOffset, scene.TimeDays) is not { } seen) return;
        var (dir, dist) = seen;
        var local = horizon.ToLocal(dir);

        // The axis the system turns about: the X-ray binary's orbit, or the planet's own for a pulsar host.
        var orbitAxis = horizon.ToLocal(ns.IsBinary ? scene.Sky.PairOrbitNormal : scene.Frame.OrbitNormal);
        double turn = Math.Max(ns.SpinPeriodSeconds ?? 0, s.PulsarBeamSeconds);
        double enlarged = 1;

        if (ns.DiskRadiusAu > 0)
        {
            double outerTrue = ns.DiskRadiusAu / dist;
            double outer = Math.Max(outerTrue, MinNeutronDiskRadius);
            enlarged = outer / outerTrue;
            // The inner edge is a few km out, far below a pixel: the disk runs right into the star.
            // Opened to at least 25°: drawn this small, a disk seen nearly edge-on would vanish into the star's glow.
            var disk = DiskAt(orbitAxis, local, outer * 0.02, outer, ns.DiskGlow, minOpenDeg: 25);
            if (cam.Project(local) is SKPoint centre)
            {
                // Added as light, so it brightens a daytime sky instead of laying a dark film over it.
                DrawDiskHalf(canvas, cam, disk, centre, 0, far: true, image: 1, _beamPaint);
                DrawDiskHalf(canvas, cam, disk, centre, 0, far: false, image: 1, _beamPaint);
            }
        }
        _neutronSighting = (ns, dist, ns.IsPulsar && s.PulsarBeamSeconds > 0 ? turn : 0, enlarged);

        if (ns.IsPulsar && s.PulsarBeamSeconds > 0 && orbitAxis.Length > 0.5)
            DrawPulsarBeams(canvas, cam, local * dist, orbitAxis, turn, day, density);

        if (s.LabelMagnitudeLimit > -30 && (!s.ShowGround || local.Z > 0) && cam.Project(local) is SKPoint p)
        {
            using var font = new SKFont(_typeface, 12 * density);
            string label = $"{ns.Name} {(ns.IsPulsar ? "pulsar" : "neutron star")}";
            float x = p.X + 10 * density, y = p.Y - 8 * density;
            _fill.Color = new SKColor(190, 200, 255, 190);
            canvas.DrawText(label, x, y, SKTextAlign.Left, font, _fill);
            ReserveLabel(label, x, y, font);
        }
    }

    /// <summary>Both beams, as soft-edged strips of light running out from the star, and a flash when one points at us.</summary>
    /// <param name="star">The neutron star's position relative to the planet, in AU (local east, north, up).</param>
    private void DrawPulsarBeams(SKCanvas canvas, Camera cam, Vector3d star, Vector3d orbitAxis, double turnSeconds, double day,
                                 float density)
    {
        // Spin axis: the orbit's axis leaned by SpinAxisLean towards a fixed direction in the orbit plane.
        var inPlane = Vector3d.Cross(orbitAxis, Math.Abs(orbitAxis.Z) < 0.9 ? Vector3d.UnitZ : new Vector3d(1, 0, 0)).Normalized();
        var spin = (orbitAxis * Math.Cos(SpinAxisLean) + inPlane * Math.Sin(SpinAxisLean)).Normalized();
        var e1 = Vector3d.Cross(spin, inPlane).Normalized();
        var e2 = Vector3d.Cross(spin, e1);
        double seconds = PulsarClockSeconds?.Invoke() ?? _pulsarClock.Elapsed.TotalSeconds;
        double phase = 2 * Math.PI * (seconds / turnSeconds % 1);
        var beam = spin * Math.Cos(MagneticTilt) + (e1 * Math.Cos(phase) + e2 * Math.Sin(phase)) * Math.Sin(MagneticTilt);

        double dist = star.Length;
        var toPlanet = -star / dist;
        float fade = (float)(1 - 0.75 * day);
        double flash = 0;
        foreach (var b in new[] { beam, -beam })
        {
            DrawBeam(canvas, cam, star, b, dist, fade);
            double off = Math.Acos(Math.Clamp(Vector3d.Dot(b, toPlanet), -1, 1));
            flash = Math.Max(flash, Math.Pow(Math.Max(0, 1 - off / (3 * BeamHalfWidth)), 2));
        }

        if (flash > 0.01 && cam.Project(star / dist) is SKPoint p)
        {
            float r = (float)(12 + 70 * flash) * density;
            using var shader = SKShader.CreateRadialGradient(p, r,
                [new SKColor(210, 220, 255, (byte)(230 * flash * fade)), new SKColor(160, 170, 255, 0)], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { IsAntialias = true, Shader = shader, BlendMode = SKBlendMode.Plus };
            canvas.DrawCircle(p, r, paint);
        }
    }

    /// <summary>
    /// One beam: a cone from the star along <paramref name="b"/>, out to a few times the planet's distance, as a strip
    /// three vertices wide (dark edges, bright middle) that fades with distance.
    /// </summary>
    private void DrawBeam(SKCanvas canvas, Camera cam, Vector3d star, Vector3d b, double dist, float fade)
    {
        const int Steps = 40;
        double length = 4 * dist, tan = Math.Tan(BeamHalfWidth);
        var points = new SKPoint[(Steps + 1) * 3];
        var colors = new SKColor[points.Length];
        var ok = new bool[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            double u = (double)i / Steps;
            double along = length * u * u; // closer samples near the star, where the beam bends most on screen
            var centre = star + b * along;
            if (centre.Length < 0.05 * dist) continue; // the beam passing through the planet itself
            var across = Vector3d.Cross(b, centre);
            if (across.Length < 1e-12) continue;
            across = across.Normalized() * (along * tan + 0.002 * dist);
            var mid = cam.Project(centre.Normalized());
            var left = cam.Project((centre - across).Normalized());
            var right = cam.Project((centre + across).Normalized());
            if (mid is not SKPoint m || left is not SKPoint l || right is not SKPoint r) continue;
            ok[i] = true;
            points[i * 3] = l;
            points[i * 3 + 1] = m;
            points[i * 3 + 2] = r;
            byte a = (byte)(150 * fade * Math.Pow(1 - u, 1.5) * Math.Min(1, u * 12));
            // Premultiplied, as Skia blends vertex colours.
            colors[i * 3 + 1] = new SKColor((byte)(200 * a / 255), (byte)(210 * a / 255), a, a);
            colors[i * 3] = colors[i * 3 + 2] = SKColors.Transparent;
        }
        var indices = new List<ushort>(Steps * 12);
        for (int i = 0; i < Steps; i++)
        {
            if (!ok[i] || !ok[i + 1]) continue;
            for (int k = 0; k < 2; k++)
            {
                int a = i * 3 + k, c = a + 1, d = a + 3, e = d + 1;
                indices.Add((ushort)a); indices.Add((ushort)c); indices.Add((ushort)d);
                indices.Add((ushort)c); indices.Add((ushort)e); indices.Add((ushort)d);
            }
        }
        if (indices.Count == 0) return;
        using var vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, points, null, colors, indices.ToArray());
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, _beamPaint);
    }

    /// <summary>One line for the info overlay.</summary>
    private string? NeutronStarSummary()
    {
        if (_neutronSighting is not { } seen) return null;
        var (ns, dist, turn, enlarged) = seen;
        string what = ns.IsPulsar ? "Pulsar" : "Neutron star";
        string spin = ns.SpinPeriodSeconds is double p
            ? p < 1 ? $", spins {1 / p:#,0} times a second" : $", spins once every {p:0.##} s"
            : "";
        string beams = turn > 0 && ns.SpinPeriodSeconds is double q && turn > q * 1.01
            ? $"  ·  its beams (radio and X-rays) are drawn as light, slowed {turn / q:#,0}×"
            : turn > 0 ? "  ·  its beams (radio and X-rays) are drawn as light" : "";
        string disk = enlarged > 1.5 ? $"  ·  disk drawn {enlarged:#,0}× larger" : "";
        return $"{what} {ns.Name}: {ns.MassSolar:0.0#} solar masses, {2 * ns.RadiusKm:0} km across, {dist:0.###} AU away{spin}{beams}{disk}";
    }

    private void DisposeNeutronStar() => _beamPaint.Dispose();
}

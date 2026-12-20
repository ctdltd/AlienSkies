using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// A black hole in the sky: its shadow, the gravitational lens around it, and (for X-ray binaries) its accretion disk.
/// <para>
/// The lens is a point-mass lens with the sky at infinity: a ray passing at angle θ from the hole arrives from
/// β = θ − θE²/θ, where θE = √(4GM / c²D) is the Einstein radius. Lensing keeps surface brightness, so the lensed view
/// is just the unlensed one resampled: the region around the hole is drawn again into a small offscreen bitmap and
/// every pixel picks up the colour at its source position. The stars there turn into arcs, a star right behind the
/// hole into a full Einstein ring, and the Milky Way and constellation figures bend round it.
/// </para>
/// <para>
/// The resampling map depends only on the ring's size in pixels, so it is built once and reused. Skia's CPU raster
/// would be slow at this as a textured mesh; a gather over ~150k pixels is about a millisecond.
/// </para>
/// </summary>
public sealed partial class SkyRenderer
{
    /// <summary>The lens region reaches this many Einstein radii from the hole; the bending fades out over its outer part.</summary>
    private const float LensReach = 4f;

    /// <summary>Widest lens bitmap worked on, in pixels.</summary>
    private const int MaxLensPixels = 520;

    /// <summary>Shadow radius in Einstein radii when the ring is drawn enlarged.</summary>
    private const float EnlargedShadow = 0.42f;

    private SKSurface? _lensSurface;
    private SKBitmap? _lensBitmap;
    private int _lensSize;
    private float _lensKeyRing, _lensKeyShadow;
    private int[] _lensIndex = [];
    private byte[] _lensWx = [], _lensWy = [];

    /// <summary>What the overlay says about the black hole this frame, or null when there is none.</summary>
    private (string Name, double MassSolar, double DistanceAu, double Enlarged)? _blackHoleSighting;

    /// <param name="suns">The suns of this frame. Those farther away than the hole are drawn here, lensed, and removed.</param>
    private void DrawBlackHole(SKCanvas canvas, SKSizeI size, SkyScene scene, HorizonBasis horizon, Camera cam, SaverSettings s,
                               Vector3d planetOffset, double limit, double starDay, double day, float density, List<Sun> suns)
    {
        var bh = scene.Sky.BlackHole!;
        if (scene.Sky.BlackHoleFromPlanet(planetOffset, scene.TimeDays) is not { } seen) return;
        var (dir, dist) = seen;

        // True sizes, in radians: the Einstein ring and the shadow (the photon sphere seen from afar, 3√3 GM/c²).
        double rg = BlackHoleBinary.GravitationalRadiusAuPerSolarMass * bh.MassSolar;
        double ringTrue = Math.Sqrt(4 * rg / dist);
        double ring = Math.Max(ringTrue, Math.Max(0, s.BlackHoleRingDeg) / 2 * Units.Deg);
        bool enlarged = ring > ringTrue * 1.01;
        double shadow = enlarged ? ring * EnlargedShadow : 3 * Math.Sqrt(3) * rg / dist;
        _blackHoleSighting = (bh.Name, bh.MassSolar, dist, ring / ringTrue);

        var local = horizon.ToLocal(dir);
        if (s.ShowGround && local.Z < -ring * LensReach) return;
        if (cam.Project(local) is not SKPoint p) return;

        float ringPx = (float)(ring * cam.Focal);
        float shadowPx = (float)(shadow * cam.Focal);
        int reach = (int)Math.Ceiling(ringPx * LensReach);
        bool lens = ringPx >= 1.5f && reach <= 2000;
        if (p.X + reach < 0 || p.Y + reach < 0 || p.X - reach > size.Width || p.Y - reach > size.Height) return;

        // A sun beyond the hole (the companion star of a tight X-ray binary, seen from far out, is often right
        // next to it) is drawn first, so the lens can bend it into arcs or a ring.
        var behind = suns.Where(x => x.DistanceAu > dist).ToList();
        foreach (var sun in behind) DrawSun(canvas, sun, cam, density);
        suns.RemoveAll(x => x.DistanceAu > dist);

        var disk = DiskGeometry(scene, horizon, bh, local, dist, ring, shadow);
        var shadowColor = Lerp(SKColors.Black, _skyColor, day); // the daytime sky is lit in front of the hole

        if (lens)
        {
            // Big rings (a narrow field of view, or a phone's dense screen) are worked at reduced resolution, so the
            // cost stays near a millisecond or two; they are magnified anyway.
            float scale = Math.Max(1, (2 * reach + 1) / (float)MaxLensPixels);
            int n = (int)Math.Ceiling((2 * reach + 1) / scale);
            if (!EnsureLens(n, ringPx / scale, shadowPx / scale)) return;
            // The unlensed view of the region, drawn the same way as the main sky.
            var off = _lensSurface!.Canvas;
            off.Clear(_skyColor);
            off.Save();
            off.Scale(1 / scale);
            off.Translate(reach - p.X, reach - p.Y);
            if (s.ShowMilkyWay) DrawMilkyWay(off, size, scene, horizon, s, cam.AzimuthRad / Units.Deg, day);
            if (s.ShowOrbitPlane) DrawOrbitPlane(off, scene, horizon, cam, starDay, density);
            if (s.ShowConstellations) DrawConstellations(off, size, scene, horizon, cam, s, starDay, density, labels: false);
            DrawStars(off, scene, horizon, cam, s, limit, density, labels: false);
            // Suns behind the hole are lensed with everything else.
            foreach (var sun in behind) DrawSun(off, sun, cam, density);
            off.Restore();
            Resample(shadowColor);

            using var clipBuilder = new SKPathBuilder();
            clipBuilder.AddCircle(p.X, p.Y, reach - 1);
            using var clip = clipBuilder.Detach();
            canvas.Save();
            canvas.ClipPath(clip, antialias: true);
            canvas.DrawBitmap(_lensBitmap!, new SKRect(p.X - reach, p.Y - reach, p.X - reach + n * scale, p.Y - reach + n * scale),
                new SKSamplingOptions(scale > 1 ? SKFilterMode.Linear : SKFilterMode.Nearest), null);
            canvas.Restore();
            // A clean edge for the shadow, whatever the bitmap's resolution.
            _fill.Color = shadowColor;
            canvas.DrawCircle(p, shadowPx, _fill);
        }
        else
        {
            _fill.Color = shadowColor;
            canvas.DrawCircle(p, Math.Max(shadowPx, 0.5f), _fill);
        }
        if (disk is { } d)
        {
            // Light from the far half of the disk passes the hole and is bent into a halo over and under the shadow;
            // the near half crosses in front of it.
            using var shadowBuilder = new SKPathBuilder();
            shadowBuilder.AddCircle(p.X, p.Y, shadowPx);
            using var shadowPath = shadowBuilder.Detach();
            canvas.Save();
            canvas.ClipPath(shadowPath, SKClipOperation.Difference, antialias: true);
            DrawDiskHalf(canvas, cam, d, p, lens ? ringPx : 0, far: true, image: 1);
            if (lens) DrawDiskHalf(canvas, cam, d, p, ringPx, far: true, image: -1);
            canvas.Restore();
            DrawDiskHalf(canvas, cam, d, p, 0, far: false, image: 1);
        }

        if (s.LabelMagnitudeLimit > -30)
        {
            using var font = new SKFont(_typeface, 12 * density);
            string label = $"{bh.Name} black hole";
            float x = p.X + Math.Max(ringPx * 1.3f, 8 * density), y = p.Y - Math.Max(ringPx * 0.9f, 6 * density);
            _fill.Color = new SKColor(225, 200, 160, 190);
            canvas.DrawText(label, x, y, SKTextAlign.Left, font, _fill);
            ReserveLabel(label, x, y, font);
        }
    }

    /// <summary>One line for the info overlay.</summary>
    private string? BlackHoleSummary()
    {
        if (_blackHoleSighting is not { } seen) return null;
        var (name, mass, dist, enlarged) = seen;
        string scale = enlarged > 1.5 ? $"  ·  its lensing is drawn {enlarged:#,0}× larger than life" : "";
        return $"Black hole {name}: {mass:0.#} solar masses, {dist:0.#} AU away{scale}";
    }

    // ---- lens ------------------------------------------------------------------

    private bool EnsureLens(int n, float ringPx, float shadowPx)
    {
        if (_lensSurface is null || _lensSize != n)
        {
            _lensSurface?.Dispose();
            _lensBitmap?.Dispose();
            var info = new SKImageInfo(n, n, SKImageInfo.PlatformColorType, SKAlphaType.Premul);
            _lensSurface = SKSurface.Create(info);
            _lensBitmap = new SKBitmap(info);
            _lensSize = n;
            _lensKeyRing = -1;
            if (_lensSurface is null) return false;
        }
        // Rebuild the map only when the ring changes by a visible amount (the hole's distance drifts as the planet orbits).
        if (Math.Abs(_lensKeyRing - ringPx) > 0.25f || Math.Abs(_lensKeyShadow - shadowPx) > 0.25f)
        {
            BuildLensMap(n, ringPx, shadowPx);
            (_lensKeyRing, _lensKeyShadow) = (ringPx, shadowPx);
        }
        return true;
    }

    /// <summary>
    /// For each output pixel, the source pixel (top-left of a 2×2 block, with bilinear weights) it sees through the lens;
    /// -1 inside the shadow. The deflection θE²/θ fades to nothing at the region's edge, so it joins the sky around it.
    /// </summary>
    private void BuildLensMap(int n, float ring, float shadow)
    {
        int count = n * n;
        if (_lensIndex.Length != count) { _lensIndex = new int[count]; _lensWx = new byte[count]; _lensWy = new byte[count]; }
        float c = (n - 1) / 2f, reach = c, fadeFrom = reach * 0.55f;
        float ring2 = ring * ring;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = y * n + x;
            float dx = x - c, dy = y - c;
            float theta = MathF.Sqrt(dx * dx + dy * dy);
            if (theta <= shadow) { _lensIndex[i] = -1; continue; }
            float fade = theta <= fadeFrom ? 1 : theta >= reach ? 0 : 1 - (float)SmoothStep(fadeFrom, reach, theta);
            float beta = theta - ring2 / theta * fade;
            float sx = c + dx * beta / theta, sy = c + dy * beta / theta;
            sx = Math.Clamp(sx, 0, n - 1.001f);
            sy = Math.Clamp(sy, 0, n - 1.001f);
            int ix = (int)sx, iy = (int)sy;
            _lensIndex[i] = iy * n + ix;
            _lensWx[i] = (byte)((sx - ix) * 16);
            _lensWy[i] = (byte)((sy - iy) * 16);
        }
    }

    private void Resample(SKColor shadow)
    {
        using var srcPixels = _lensSurface!.PeekPixels();
        if (srcPixels is null) return;
        int n = _lensSize;
        ReadOnlySpan<uint> src = srcPixels.GetPixelSpan<uint>();
        Span<uint> dst = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(_lensBitmap!.GetPixelSpan());
        // Opaque, so byte order doesn't matter beyond putting the channels where the platform expects them.
        uint black = _lensBitmap.ColorType == SKColorType.Bgra8888
            ? 0xFF000000u | ((uint)shadow.Red << 16) | ((uint)shadow.Green << 8) | shadow.Blue
            : 0xFF000000u | ((uint)shadow.Blue << 16) | ((uint)shadow.Green << 8) | shadow.Red;
        var index = _lensIndex;
        var wxs = _lensWx;
        var wys = _lensWy;
        for (int i = 0; i < index.Length; i++)
        {
            int k = index[i];
            if (k < 0) { dst[i] = black; continue; }
            uint wx = wxs[i], wy = wys[i];
            uint a = src[k];
            if ((wx | wy) == 0) { dst[i] = a; continue; }
            // Bilinear in 1/16 steps on two channels at a time (weights sum to 256, so each lane stays in 16 bits).
            uint w00 = (16 - wx) * (16 - wy), w10 = wx * (16 - wy), w01 = (16 - wx) * wy, w11 = wx * wy;
            uint b = src[k + 1], c = src[k + n], d = src[k + n + 1];
            uint rb = (a & 0x00FF00FF) * w00 + (b & 0x00FF00FF) * w10 + (c & 0x00FF00FF) * w01 + (d & 0x00FF00FF) * w11;
            uint ag = ((a >> 8) & 0x00FF00FF) * w00 + ((b >> 8) & 0x00FF00FF) * w10 + ((c >> 8) & 0x00FF00FF) * w01 + ((d >> 8) & 0x00FF00FF) * w11;
            dst[i] = ((rb >> 8) & 0x00FF00FF) | (ag & 0xFF00FF00);
        }
        _lensBitmap.NotifyPixelsChanged();
    }

    // ---- accretion disk ------------------------------------------------------------

    /// <summary>The disk as seen from the planet: where its points fall, which way it turns, how bright it is.</summary>
    private readonly record struct Disk(Vector3d Center, Vector3d U, Vector3d V, double Inner, double Outer,
                                        Vector3d Spin, float Glow, double FarSign);

    private static Disk? DiskGeometry(SkyScene scene, HorizonBasis horizon, BlackHoleBinary bh, Vector3d local, double dist,
                                      double ring, double shadow)
    {
        if (bh.DiskGlow <= 0) return null;
        // Its real size where that is larger than the enlarged drawing (a planet close in); otherwise scaled to the ring.
        double outer = Math.Max(bh.DiskRadiusAu / dist, ring * 2.0);
        double inner = Math.Max(shadow * 1.25, Math.Min(outer * 0.3, 6 * BlackHoleBinary.GravitationalRadiusAuPerSolarMass * bh.MassSolar / dist));
        return DiskAt(horizon.ToLocal(scene.Sky.PairOrbitNormal), local, inner, outer, bh.DiskGlow);
    }

    /// <summary>A disk in the plane with (local) normal <paramref name="normal"/>, centred on <paramref name="local"/>; radii in radians.</summary>
    /// <param name="minOpenDeg">Least angle the disk is opened from edge-on.</param>
    private static Disk DiskAt(Vector3d normal, Vector3d local, double inner, double outer, double glow, double minOpenDeg = 8)
    {
        // Real disks flare and have thickness, so even edge-on one sees a little of their face; keep at least 8°
        // (an infinitely thin disk exactly edge-on would collapse into a line).
        double open = Vector3d.Dot(normal, local);
        double minOpen = Math.Sin(minOpenDeg * Units.Deg);
        if (Math.Abs(open) < minOpen)
        {
            var across = (normal - local * open).Normalized();
            normal = (across * Math.Cos(minOpenDeg * Units.Deg) + local * (open < 0 ? -minOpen : minOpen)).Normalized();
        }
        // U lies in the disk and across the line of sight (the long axis of the ellipse); V is in the disk, at right angles.
        var u = Vector3d.Cross(normal, local).Normalized();
        if (u.Length < 0.5) u = Vector3d.Cross(local, Math.Abs(local.Z) < 0.9 ? Vector3d.UnitZ : new Vector3d(1, 0, 0)).Normalized();
        var v = Vector3d.Cross(normal, u).Normalized();
        // A point at +V is farther from the planet when V leans away along the line of sight.
        double farSign = Vector3d.Dot(v, local) >= 0 ? 1 : -1;
        return new Disk(local, u, v, inner, outer, normal, (float)glow, farSign);
    }

    /// <summary>
    /// Half of the disk as nested rings of small quads: white-hot inside, orange at the rim, and brighter on the side
    /// turning towards the planet (relativistic beaming, toned down).
    /// <para>
    /// The far half is drawn through the lens point by point: a piece of disk at depth z behind the hole is bent as if
    /// by a ring of radius θE·√(z / half the disk's size), so the bending fades to nothing where the disk passes level
    /// with the hole and the two halves still meet. <paramref name="image"/> 1 is the outer (primary) image, -1 the
    /// inner one on the opposite side of the hole.
    /// </para>
    /// </summary>
    /// <param name="paint">How the disk is laid over the sky: normally drawn over it (null), or added as light.</param>
    private void DrawDiskHalf(SKCanvas canvas, Camera cam, Disk d, SKPoint hole, float ringPx, bool far, int image, SKPaint? paint = null)
    {
        const int Rings = 8, Segments = 24;
        double start = far == (d.FarSign > 0) ? 0 : Math.PI;
        double tilt = Math.Abs(Vector3d.Dot(d.V, d.Center)); // how far V leans along the line of sight
        // One mesh of Gouraud-shaded triangles: a single draw call, and smooth from ring to ring.
        int cols = Segments + 1;
        var points = new SKPoint[(Rings + 1) * cols];
        var colors = new SKColor[points.Length];
        var ok = new bool[points.Length];
        for (int r = 0; r <= Rings; r++)
        {
            double t = (double)r / Rings;
            double radius = d.Inner + (d.Outer - d.Inner) * t * t; // spacing grows outwards: more rings at the hot edge
            double heat = 1 - t;
            var baseColor = Lerp(new SKColor(255, 130, 40), new SKColor(255, 242, 220), heat * heat);
            double alpha = d.Glow * (0.25 + 0.75 * heat) * Math.Sqrt(1 - t) * (image < 0 ? 0.6 : 1);
            for (int k = 0; k <= Segments; k++)
            {
                int i = r * cols + k;
                double angle = start + Math.PI * k / Segments;
                ok[i] = Corner(radius, angle, out points[i]);
                // Line-of-sight speed of the gas here: positive where it moves towards the planet.
                var radial = d.U * Math.Cos(angle) + d.V * Math.Sin(angle);
                double towards = -Vector3d.Dot(Vector3d.Cross(d.Spin, radial), d.Center);
                byte a = (byte)Math.Clamp(alpha * (1 + 0.45 * towards) * 255, 0, 255);
                // Premultiplied, as Skia blends vertex colours.
                colors[i] = new SKColor((byte)(baseColor.Red * a / 255), (byte)(baseColor.Green * a / 255), (byte)(baseColor.Blue * a / 255), a);
            }
        }
        var indices = new List<ushort>(Rings * Segments * 6);
        for (int r = 0; r < Rings; r++)
        for (int k = 0; k < Segments; k++)
        {
            int a = r * cols + k, b = a + 1, c = a + cols, e = c + 1;
            if (!(ok[a] && ok[b] && ok[c] && ok[e])) continue;
            indices.Add((ushort)a); indices.Add((ushort)b); indices.Add((ushort)c);
            indices.Add((ushort)b); indices.Add((ushort)e); indices.Add((ushort)c);
        }
        if (indices.Count == 0) return;
        using var vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, points, null, colors, indices.ToArray());
        _fill.Color = SKColors.White;
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint ?? _fill);

        bool Corner(double radius, double angle, out SKPoint point)
        {
            var dir = (d.Center + (d.U * Math.Cos(angle) + d.V * Math.Sin(angle)) * radius).Normalized();
            if (cam.Project(dir) is not SKPoint pt) { point = default; return false; }
            if (ringPx > 0)
            {
                double depth = radius * Math.Abs(Math.Sin(angle)) * tilt; // how far behind the hole, in the same units as radius
                double e2 = (double)ringPx * ringPx * Math.Min(1, depth / (0.5 * d.Outer));
                float bx = pt.X - hole.X, by = pt.Y - hole.Y;
                double beta = Math.Sqrt(bx * bx + by * by);
                if (beta < 1e-3) { bx = 0; by = -1; beta = 1e-3; }
                double theta = (beta + image * Math.Sqrt(beta * beta + 4 * e2)) / 2;
                pt = new SKPoint(hole.X + (float)(bx / beta * theta), hole.Y + (float)(by / beta * theta));
            }
            point = pt;
            return true;
        }
    }

    private void DisposeBlackHole()
    {
        _lensSurface?.Dispose();
        _lensBitmap?.Dispose();
    }
}

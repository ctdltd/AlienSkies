using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using AlienSkies.Core.Travel;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// Skies beyond the Milky Way (<see cref="GalaxySky"/>). Each galaxy seen from outside is one face-on picture lying in its
/// disc plane. A flat picture seen by the flat-screen camera is a plain perspective transform, so one image draw shows it
/// correctly from any distance and angle, at rest or in flight; its round bulge is a glow on top. The galaxy underfoot is a
/// glow sampled from <see cref="GalaxyGlow"/> on a small bitmap and stretched, like a globular cluster's.
/// </summary>
public sealed partial class SkyRenderer
{
    private const int GalaxyPictureSize = 768, GalaxyGlowPixels = 160;

    /// <summary>The picture is stored this many times brighter than face-on, leaving room for a tilted disc's longer sight lines.</summary>
    private const double GalaxyHeadroom = 1.6;

    private static readonly SKColor GalaxyCool = new(165, 188, 240), GalaxyWarm = new(250, 222, 176);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SKImage> GalaxyPictures = new();

    private SKBitmap? _galaxyGlow;
    private int[] _galaxyPixels = [];

    /// <summary>The galaxies in the sky of a planet beyond the Milky Way's disc, in place of the Milky Way band.</summary>
    private void DrawGalaxySky(SKCanvas canvas, SKSizeI size, GalaxySky sky, HorizonBasis horizon, Camera cam, SaverSettings s,
                               double azimuthDeg, double day, float density)
    {
        double opacity = Math.Clamp(s.MilkyWayBrightness, 0, 3) * Math.Pow(1 - day, 3);
        if (opacity < 0.01 || size.Width < 2 || size.Height < 2) return;
        _galaxyLabels.Clear();
        foreach (var galaxy in sky.Others)
            if (DrawGalaxy(canvas, size, galaxy, sky.Position, horizon, cam, opacity) is { } at && !(s.ShowGround && at.Local.Z < 0))
                _galaxyLabels.Add((galaxy, at.Centre, at.Radius, opacity));
        // The galaxy underfoot goes over the far ones, on the same small surface when there is one: one stretch, not two.
        if (sky.Glow is { } glow) DrawGalaxyGlow(canvas, size, glow, horizon, s, azimuthDeg, opacity);
        FinishGalaxies(canvas, size);
        LabelGalaxies(canvas, size, sky.Position, s, density);
    }

    /// <summary>During a flight that starts or ends beyond the Milky Way's disc: every galaxy the ship is outside of.</summary>
    private void DrawFlightGalaxies(SKCanvas canvas, SKSizeI size, TourFlight flight, HorizonBasis view, Camera cam, SaverSettings s, float density)
    {
        if (!s.ShowMilkyWay || (flight.From.Sky.Galaxies ?? flight.To.Sky.Galaxies) is null) return;
        var from = flight.Position;
        double opacity = Math.Clamp(s.MilkyWayBrightness, 0, 3);
        if (opacity < 0.01) return;
        _galaxyLabels.Clear();
        foreach (var galaxy in Galaxy.Known.OrderByDescending(g => (g.Centre - from).Length))
        {
            // Fades as the ship dips into the disc, where a flat picture no longer stands for it.
            double shown = opacity * SmoothStep(0, 4000, galaxy.Outside(from));
            if (shown < 0.01) continue;
            if (DrawGalaxy(canvas, size, galaxy, from, view, cam, shown, flight.Path.Heading, flight.Beta(s.FlightWarp)) is { } at)
                _galaxyLabels.Add((galaxy, at.Centre, at.Radius, shown * (1 - FlightTimeline.SurfaceOpacity(flight.Progress))));
        }
        FinishGalaxies(canvas, size);
        LabelGalaxies(canvas, size, from, s, density);
    }

    /// <returns>Where its centre is on screen and how big it looks (pixels); null when the centre is out of view.</returns>
    private (SKPoint Centre, float Radius, Vector3d Local)? DrawGalaxy(SKCanvas canvas, SKSizeI size, Galaxy galaxy, Vector3d from, HorizonBasis basis,
        Camera cam, double opacity, Vector3d heading = default, double beta = 0)
    {
        var rel = galaxy.Centre - from;
        double distance = rel.Length;
        // In units of the distance to the centre, so the matrix holds ordinary numbers.
        var centre = rel / distance;
        double reach = galaxy.EdgeParsecs / distance;
        double tilt = Math.Abs(Vector3d.Dot(centre, galaxy.Pole));
        Vector3d u = galaxy.AxisX, v = galaxy.AxisY;
        if (beta > 0)
        {
            // Aberration turns the whole picture toward the heading and shrinks it ahead of the ship.
            var (seen, doppler) = FlightSky.Aberrate(centre, heading, beta);
            (u, v) = (Turn(u, centre, seen), Turn(v, centre, seen));
            centre = seen;
            reach /= doppler;
        }
        var c = basis.ToLocal(centre);
        double angular = Math.Atan(reach);
        // Skip a galaxy wholly outside the camera's cone.
        double corner = Math.Atan(Math.Sqrt(cam.CenterX * cam.CenterX + cam.CenterY * cam.CenterY) / cam.Focal);
        double off = Math.Acos(Math.Clamp(Vector3d.Dot(c, cam.Forward), -1, 1));
        if (reach < 1 && off > corner + Math.Asin(Math.Min(1, reach))) return null;

        // A picture that fills much of the screen costs too much at full resolution, and is smooth enough to stretch.
        int longEdge = Math.Max(size.Width, size.Height);
        if (longEdge > 1.5 * LargeGalaxyPixels && reach * cam.Focal > 0.1 * longEdge && LargeGalaxyCanvas(size) is { } offscreen)
            canvas = offscreen;

        var picture = GalaxyPictures.GetOrAdd(galaxy.Name, _ => PaintGalaxy(galaxy));
        // A tilted disc shows more light per patch of sky, until its own thickness and dust set a limit.
        double strength = Math.Pow(1 / Math.Max(tilt, 0.25), 0.6) / GalaxyHeadroom;
        using (var paint = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Clamp(255 * strength * opacity, 0, 255)) })
        {
            canvas.Save();
            canvas.Concat(cam.PlaneMatrix(c, basis.ToLocal(u) * reach, basis.ToLocal(v) * reach, picture.Width));
            canvas.DrawImage(picture, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Nearest), paint);
            canvas.Restore();
        }

        if (cam.Project(c) is not SKPoint p) return null;
        double perRadian = cam.Focal / Math.Pow(Vector3d.Dot(c, cam.Forward), 1.5); // the flat screen stretches things off centre
        if (galaxy.BulgeFraction > 0)
        {
            double a = galaxy.BulgeRadiusParsecs;
            float r = (float)(3.2 * a * reach / galaxy.EdgeParsecs * perRadian);
            // Column through a Plummer sphere's middle, and at a few steps out.
            double column = galaxy.LuminositySolar * galaxy.BulgeFraction / (Math.PI * a * a);
            if (r > 0.5f)
            {
                var colors = new SKColor[7];
                var stops = new float[7];
                for (int i = 0; i < colors.Length; i++)
                {
                    stops[i] = i / 6f;
                    double x = 3.2 * stops[i];
                    double level = i == 6 ? 0 : Galaxy.Glow(column / Math.Pow(1 + x * x, 2));
                    colors[i] = GalaxyWarm.WithAlpha((byte)Math.Clamp(255 * level * opacity, 0, 235));
                }
                using var shader = SKShader.CreateRadialGradient(p, r, colors, stops, SKShaderTileMode.Clamp);
                using var paint = new SKPaint { IsAntialias = true, Shader = shader };
                canvas.DrawCircle(p, r, paint);
            }
        }
        return (p, (float)(Math.Min(angular, 1) * 0.6 * perRadian), c);
    }

    /// <summary>Rotates <paramref name="v"/> by the turn that takes unit vector <paramref name="a"/> to <paramref name="b"/>.</summary>
    private static Vector3d Turn(Vector3d v, Vector3d a, Vector3d b)
    {
        var sum = a + b;
        double k = 1 + Vector3d.Dot(a, b);
        if (k < 1e-9) return v;
        return v - sum * (Vector3d.Dot(sum, v) / k) + b * (2 * Vector3d.Dot(a, v));
    }

    private const int LargeGalaxyPixels = 640;
    private readonly List<(Galaxy Galaxy, SKPoint Centre, float Radius, double Opacity)> _galaxyLabels = [];
    private SKSurface? _largeGalaxies;
    private SKSizeI _largeGalaxiesSize;
    private bool _largeGalaxiesUsed;

    /// <summary>The small surface large galaxies share in a frame, scaled so it takes full-screen coordinates.</summary>
    private SKCanvas? LargeGalaxyCanvas(SKSizeI size)
    {
        float scale = (float)LargeGalaxyPixels / Math.Max(size.Width, size.Height);
        var small = new SKSizeI(Math.Max(2, (int)Math.Round(size.Width * scale)), Math.Max(2, (int)Math.Round(size.Height * scale)));
        if (_largeGalaxies is null || _largeGalaxiesSize != small)
        {
            _largeGalaxies?.Dispose();
            _largeGalaxies = SKSurface.Create(new SKImageInfo(small.Width, small.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            _largeGalaxiesSize = small;
            _largeGalaxiesUsed = false;
        }
        if (_largeGalaxies is null) return null;
        var canvas = _largeGalaxies.Canvas;
        if (!_largeGalaxiesUsed)
        {
            canvas.ResetMatrix();
            canvas.Clear(SKColors.Transparent);
            canvas.Scale((float)small.Width / size.Width, (float)small.Height / size.Height);
            _largeGalaxiesUsed = true;
        }
        return canvas;
    }

    private void FinishGalaxies(SKCanvas canvas, SKSizeI size)
    {
        if (!_largeGalaxiesUsed || _largeGalaxies is null) return;
        _largeGalaxiesUsed = false;
        using var image = _largeGalaxies.Snapshot();
        DrawUpscaled(canvas, size, image, opaque: false);
    }

    /// <summary>Names under the galaxies, biggest first; one that would run into another is left out.</summary>
    private void LabelGalaxies(SKCanvas canvas, SKSizeI size, Vector3d from, SaverSettings s, float density)
    {
        using var font = new SKFont(_typeface, 12 * density);
        foreach (var (galaxy, centre, radius, opacity) in _galaxyLabels.OrderByDescending(l => l.Radius))
        {
            double magnitude = Units.ApparentMagnitude(galaxy.AbsoluteV, (galaxy.Centre - from).Length);
            bool home = galaxy == Galaxy.MilkyWay;
            // The label setting is a star magnitude; a galaxy's light is spread out, so names go three magnitudes deeper.
            if (magnitude > s.LabelMagnitudeLimit + (home ? 6 : 3)) continue;
            // The Sun's ring and label sit on the Milky Way, so its name keeps clear of them when it looks small.
            float y = centre.Y + Math.Max(home ? 18 * density : 0, Math.Min(radius, size.Height * 0.2f)) + 16 * density;
            if (centre.X < 0 || centre.X > size.Width || y < 0 || y > size.Height) continue;
            float width = font.MeasureText(galaxy.Name), x = centre.X - width / 2;
            var box = new SKRect(x, y - font.Size, x + width, y + font.Size * 0.3f);
            if (_placedNames.Any(r => r.IntersectsWith(box))) continue;
            _fill.Color = new SKColor(200, 210, 230, (byte)Math.Clamp(180 * opacity, 0, 180));
            canvas.DrawText(galaxy.Name, x, y, SKTextAlign.Left, font, _fill);
            _placedNames.Add(box);
        }
    }

    private static SKImage PaintGalaxy(Galaxy galaxy)
    {
        const int n = GalaxyPictureSize;
        var pixels = new byte[n * n * 4];
        Parallel.For(0, n, row =>
        {
            for (int col = 0; col < n; col++)
            {
                double x = 2 * (col + 0.5) / n - 1, y = 1 - 2 * (row + 0.5) / n, r = Math.Sqrt(x * x + y * y);
                if (r >= 1) continue;
                var (light, warmth, _) = galaxy.Disc(x * galaxy.EdgeParsecs, y * galaxy.EdgeParsecs);
                double alpha = Math.Clamp(Galaxy.Glow(light) * GalaxyHeadroom * (1 - SmoothStep(0.8, 1, r)), 0, 1);
                var color = Lerp(GalaxyCool, GalaxyWarm, warmth);
                int o = (row * n + col) * 4;
                pixels[o] = (byte)(color.Red * alpha);
                pixels[o + 1] = (byte)(color.Green * alpha);
                pixels[o + 2] = (byte)(color.Blue * alpha);
                pixels[o + 3] = (byte)(255 * alpha);
            }
        });
        using var bitmap = new SKBitmap(new SKImageInfo(n, n, SKColorType.Rgba8888, SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bitmap.GetPixels(), pixels.Length);
        return SKImage.FromBitmap(bitmap);
    }

    private void DrawGalaxyGlow(SKCanvas canvas, SKSizeI size, GalaxyGlow glow, HorizonBasis basis, SaverSettings s, double azimuthDeg, double opacity)
    {
        double scale = Math.Min(1, (double)GalaxyGlowPixels / Math.Max(size.Width, size.Height));
        var small = new SKSizeI(Math.Max(2, (int)Math.Round(size.Width * scale)), Math.Max(2, (int)Math.Round(size.Height * scale)));
        if (_galaxyGlow is null || _galaxyGlow.Width != small.Width || _galaxyGlow.Height != small.Height)
        {
            _galaxyGlow?.Dispose();
            _galaxyGlow = new SKBitmap(new SKImageInfo(small.Width, small.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            _galaxyPixels = new int[small.Width * small.Height];
        }
        bool bgra = _galaxyGlow.ColorType == SKColorType.Bgra8888;
        var cam = new Camera(small, azimuthDeg, s.ViewAltitudeDeg, s.FieldOfViewDeg);
        for (int y = 0; y < small.Height; y++)
        for (int x = 0; x < small.Width; x++)
        {
            var local = cam.Unproject(x + 0.5f, y + 0.5f);
            if (s.ShowGround && local.Z < -0.05) { _galaxyPixels[y * small.Width + x] = 0; continue; }
            var (level, warmth) = glow.Sample(basis.East * local.X + basis.North * local.Y + basis.Zenith * local.Z);
            double alpha = Math.Clamp(level * opacity, 0, 0.85);
            var tint = Lerp(GalaxyCool, GalaxyWarm, warmth);
            uint a = (uint)(alpha * 255), r = (uint)(tint.Red * alpha), g = (uint)(tint.Green * alpha), b = (uint)(tint.Blue * alpha);
            _galaxyPixels[y * small.Width + x] = unchecked((int)(bgra ? (a << 24) | (r << 16) | (g << 8) | b : (a << 24) | (b << 16) | (g << 8) | r));
        }
        System.Runtime.InteropServices.Marshal.Copy(_galaxyPixels, 0, _galaxyGlow.GetPixels(), _galaxyPixels.Length);
        _galaxyGlow.NotifyPixelsChanged();
        using var image = SKImage.FromBitmap(_galaxyGlow);
        if (_largeGalaxiesUsed && LargeGalaxyCanvas(size) is { } shared)
            shared.DrawImage(image, new SKRect(0, 0, size.Width, size.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        else DrawUpscaled(canvas, size, image, opaque: false);
    }

    /// <summary>The overlay line saying where in the universe this is.</summary>
    private static string GalaxySummary(GalaxySky sky)
    {
        double ly = (Galaxy.MilkyWay.Centre - sky.Position).Length * Units.LightYearsPerParsec;
        string home = $"the Milky Way's centre is {ly:#,0} ly away";
        return sky.Inside is { } g
            ? $"In the {g.Name}: {home}. The {sky.Stars.Count:#,0} stars near here are made up from a model of the galaxy; its glow is the billions more"
            : $"Outside the Milky Way's disc: {home}. Hardly any star out here is bright enough to see";
    }

    private void DisposeGalaxyGlow()
    {
        _galaxyGlow?.Dispose();
        _largeGalaxies?.Dispose();
    }
}

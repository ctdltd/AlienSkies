using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;
using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// The glow of a globular cluster seen from inside: the light of the millions of its stars too faint, or too many, to
/// draw one by one (<see cref="ClusterSky"/>). It is worked out per pixel on a small offscreen bitmap (about 160 pixels
/// across, a closed-form sum along each sight line) and stretched over the screen like the Milky Way.
/// </summary>
public sealed partial class SkyRenderer
{
    private const int ClusterGlowPixels = 160;

    /// <summary>B−V of the glow: the blended light of an old cluster is a pale yellow-white.</summary>
    private const double ClusterGlowBV = 0.75;

    private SKBitmap? _clusterGlow;
    private int[] _clusterPixels = [];

    private void DrawClusterGlow(SKCanvas canvas, SKSizeI size, ClusterSky cluster, HorizonBasis horizon, SaverSettings s,
                                 double azimuthDeg, double day) =>
        DrawClusterGlow(canvas, size, cluster.Cluster, cluster.Offset, cluster.UnresolvedFraction, horizon, s,
            azimuthDeg, s.ViewAltitudeDeg, day);

    /// <summary>The glow seen from <paramref name="offset"/> (parsecs from the cluster's centre), for surface views and flights.</summary>
    /// <param name="basis">The frame the camera turns in: the planet's horizon, or the ship's orientation during a flight.</param>
    private void DrawClusterGlow(SKCanvas canvas, SKSizeI size, GlobularCluster cluster, Vector3d offset, double unresolvedFraction,
                                 HorizonBasis basis, SaverSettings s, double azimuthDeg, double altitudeDeg, double day)
    {
        double fade = System.Math.Pow(1 - day, 2);
        if (fade < 0.01 || size.Width < 2 || size.Height < 2) return;

        double scale = System.Math.Min(1, (double)ClusterGlowPixels / System.Math.Max(size.Width, size.Height));
        var small = new SKSizeI(System.Math.Max(2, (int)System.Math.Round(size.Width * scale)),
                                System.Math.Max(2, (int)System.Math.Round(size.Height * scale)));
        if (_clusterGlow is null || _clusterGlow.Width != small.Width || _clusterGlow.Height != small.Height)
        {
            _clusterGlow?.Dispose();
            _clusterGlow = new SKBitmap(new SKImageInfo(small.Width, small.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            _clusterPixels = new int[small.Width * small.Height];
        }
        bool bgra = _clusterGlow.ColorType == SKColorType.Bgra8888;
        var cam = new Camera(small, azimuthDeg, altitudeDeg, s.FieldOfViewDeg);
        double dim = -2.5 * System.Math.Log10(unresolvedFraction);
        var tint = BvToColor(ClusterGlowBV, s.ColorBoost);

        for (int y = 0; y < small.Height; y++)
        for (int x = 0; x < small.Width; x++)
        {
            var local = cam.Unproject(x + 0.5f, y + 0.5f);
            var dir = basis.East * local.X + basis.North * local.Y + basis.Zenith * local.Z;
            // Brightness against a dark sky, on a log scale: a dark sky's worth is faint, ω Cen's core a milky glow.
            double mu = cluster.SurfaceBrightness(offset, dir) + dim;
            double level = 0.2 * System.Math.Log10(1 + System.Math.Pow(10, -0.4 * (mu - GlobularCluster.DarkSky)));
            double alpha = System.Math.Clamp(level * fade, 0, 0.6);
            uint a = (uint)(alpha * 255), r = (uint)(tint.Red * alpha), g = (uint)(tint.Green * alpha), b = (uint)(tint.Blue * alpha);
            _clusterPixels[y * small.Width + x] = unchecked((int)(bgra ? (a << 24) | (r << 16) | (g << 8) | b : (a << 24) | (b << 16) | (g << 8) | r));
        }
        System.Runtime.InteropServices.Marshal.Copy(_clusterPixels, 0, _clusterGlow.GetPixels(), _clusterPixels.Length);
        _clusterGlow.NotifyPixelsChanged();
        using var image = SKImage.FromBitmap(_clusterGlow);
        DrawUpscaled(canvas, size, image, opaque: false);
    }

    /// <summary>
    /// The glow during a flight into, out of or within a globular cluster, and how much it lowers the limiting magnitude.
    /// Uses the drawn-star share of whichever end of the flight is in the cluster.
    /// </summary>
    private double DrawFlightClusterGlow(SKCanvas canvas, SKSizeI size, TourFlight flight, HorizonBasis view, SaverSettings s)
    {
        if ((flight.To.Sky.Cluster ?? flight.From.Sky.Cluster) is not { } end) return 0;
        var offset = flight.Position - end.Cluster.Centre;
        if (offset.Length > 3 * end.Cluster.TidalRadiusParsecs) return 0;
        DrawClusterGlow(canvas, size, end.Cluster, offset, end.UnresolvedFraction, view, s, 0, 0, 0);
        return end.Cluster.LeastLimitDrop(offset);
    }

    private void DisposeClusterGlow() => _clusterGlow?.Dispose();
}

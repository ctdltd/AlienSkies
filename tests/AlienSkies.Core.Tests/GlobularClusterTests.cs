using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using AlienSkies.Core.Travel;
using Xunit;

namespace AlienSkies.Core.Tests;

/// <summary>The made-up stars and glow of a planet inside ω Centauri.</summary>
public class GlobularClusterTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();
    private static readonly GlobularCluster Omega = GlobularCluster.OmegaCentauri;

    private static readonly Vector3d[] Axes =
        [Vector3d.UnitX, -Vector3d.UnitX, Vector3d.UnitY, -Vector3d.UnitY, Vector3d.UnitZ, -Vector3d.UnitZ];

    private static string ToursDir()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        return Path.Combine(dir, "tours");
    }

    private static PlanetConfig TourStop(string planet)
    {
        var list = TourList.Load(Path.Combine(ToursDir(), "star-clusters-tour.csv"), Stars);
        return list.Planets.Single(p => p.DisplayName == planet).ToConfig(Stars, 0, 0)!;
    }

    [Fact]
    public void CoreGlowsLikeAMoonlitSky_AndHidesFaintStars()
    {
        // Seen from outside, ω Cen's centre is about 16.8 mag/arcsec²; from the centre looking out, half that column.
        foreach (var dir in Axes)
            Assert.InRange(Omega.SurfaceBrightness(Vector3d.Zero, dir), 17.3, 18.3);
        Assert.InRange(GlobularCluster.NakedEyeLimit(GlobularCluster.DarkSky), 6.3, 6.7);
        Assert.InRange(GlobularCluster.NakedEyeLimit(17.8), 3.4, 4.2);
    }

    [Fact]
    public void FromOutsideTheCore_TheGlowIsBrightestTowardTheCentre()
    {
        var offset = new Vector3d(20, 0, 0);
        double toward = Omega.SurfaceBrightness(offset, -Vector3d.UnitX), away = Omega.SurfaceBrightness(offset, Vector3d.UnitX);
        Assert.True(toward < away - 3, $"toward {toward:0.0}, away {away:0.0}");
    }

    [Fact]
    public void FromTheCore_ThousandsOfStarsOutshineSirius()
    {
        var sky = ClusterSky.Build(Omega, Omega.Centre);
        Assert.InRange(sky.Stars.Count, ClusterSky.StarBudget * 0.8, ClusterSky.StarBudget * 1.1);
        Assert.InRange(sky.Stars.Count(s => s.ApparentMagnitude < -1.46), 300, 3000);
        Assert.All(sky.Stars, s => Assert.True(s.DistanceParsecs >= ClusterSky.NearestParsecs));
        Assert.All(sky.Stars, s => Assert.InRange(s.Direction.Length, 0.999, 1.001));
        // Faint first, so the bright ones are drawn on top.
        for (int i = 1; i < sky.Stars.Count; i++) Assert.True(sky.Stars[i - 1].ApparentMagnitude >= sky.Stars[i].ApparentMagnitude);
        // Most of the light at the core comes from the few thousand nearest giants; the glow carries the rest.
        Assert.InRange(sky.UnresolvedFraction, 0.1, 0.8);
        Assert.InRange(sky.LeastLimitDrop, 2, 3.5);
    }

    [Fact]
    public void SameHostSameStars()
    {
        var a = ClusterSky.Build(Omega, Omega.Centre + new Vector3d(3, -2, 1));
        var b = ClusterSky.Build(Omega, Omega.Centre + new Vector3d(3, -2, 1));
        Assert.Equal(a.Stars.Count, b.Stars.Count);
        Assert.Equal(a.Stars.Select(s => s.ApparentMagnitude), b.Stars.Select(s => s.ApparentMagnitude));
        Assert.Equal(a.Stars.Select(s => s.Direction), b.Stars.Select(s => s.Direction));
    }

    [Fact]
    public void FromTheOutskirts_TheClusterIsABallOfStars()
    {
        var offset = new Vector3d(0, 40, 0);
        var sky = ClusterSky.Build(Omega, Omega.Centre + offset);
        var toCentre = -offset.Normalized();
        int within15 = sky.Stars.Count(s => Vector3d.Dot(s.Direction, toCentre) > System.Math.Cos(15 * Units.Deg));
        int behind = sky.Stars.Count(s => Vector3d.Dot(s.Direction, toCentre) < 0);
        // A 15° circle is under 2% of the sky, yet holds a quarter of the stars or more; a smooth ball, not a flat disc.
        Assert.True(within15 > sky.Stars.Count / 4, $"{within15} of {sky.Stars.Count}");
        Assert.True(behind < sky.Stars.Count / 10, $"{behind} of {sky.Stars.Count} behind");
        // The bright ones (the glow toward the core hides faint stars there) crowd toward the centre: a smooth ball,
        // not a flat disc.
        var bright = sky.Stars.Where(s => s.ApparentMagnitude < 3).ToList();
        int Within(double deg) => bright.Count(s => Vector3d.Dot(s.Direction, toCentre) > System.Math.Cos(deg * Units.Deg));
        double innerDensity = Within(4) / (1 - System.Math.Cos(4 * Units.Deg));
        double ringDensity = (Within(14) - Within(10)) / (System.Math.Cos(10 * Units.Deg) - System.Math.Cos(14 * Units.Deg));
        Assert.True(innerDensity > 3 * ringDensity, $"inner {innerDensity:0}, ring {ringDensity:0}");
    }

    [Fact]
    public void OnlyHostsInsideTheTidalRadiusAreInTheCluster()
    {
        var c = Omega;
        ExoplanetSystem At(double extraPc) => new("x", "x", c.RaDeg, c.DecDeg, c.DistanceParsecs + extraPc, 10, 1, 1, 1, 365, 90, 0);
        Assert.Same(c, GlobularCluster.For(At(0)));
        Assert.Same(c, GlobularCluster.For(At(70)));
        Assert.Null(GlobularCluster.For(At(90)));
        Assert.Null(AlienSky.Build(At(90), Stars).Cluster);
    }

    [Theory]
    [InlineData("Omega Centauri (core)", 0, 1)]
    [InlineData("Omega Centauri (half-light radius)", 8, 11)]
    [InlineData("Omega Centauri (outskirts)", 40, 48)]
    public void TourStopsLandInsideTheCluster(string planet, double fromPc, double toPc)
    {
        var config = TourStop(planet);
        var sky = AlienSky.Build(config.Planet, Stars);
        Assert.NotNull(sky.Cluster);
        Assert.InRange(sky.Cluster!.Offset.Length, fromPc, toPc);
        Assert.True(sky.Stars.Count(s => s.Id.StartsWith("cluster:")) > 3000);
        Assert.True(sky.Stars.Count(s => s.Id.StartsWith("cluster:")) <= ClusterSky.StarBudget * 1.1);
    }

    [Fact]
    public void FlightsCarryTheClusterStars()
    {
        var core = AlienSky.Build(TourStop("Omega Centauri (core)").Planet, Stars);
        var edge = AlienSky.Build(TourStop("Omega Centauri (outskirts)").Planet, Stars);
        var flight = new FlightSky(Stars, core, edge);
        Assert.Equal(core.Cluster!.Stars.Count + edge.Cluster!.Stars.Count, flight.Stars.Count(s => s.Id.StartsWith("cluster:")));
        // At the departure end the cluster stars look as they do from the planet.
        var seen = flight.Observe(core.Planet.HostPosition, Vector3d.UnitX);
        var bright = core.Cluster.Stars[^1];
        int i = flight.Stars.ToList().FindIndex(s => s.Id.StartsWith(bright.Id + "@"));
        Assert.Equal(bright.ApparentMagnitude, seen[i].ApparentMagnitude, 6);
    }
}

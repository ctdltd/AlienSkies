using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using AlienSkies.Core.Travel;
using Xunit;

namespace AlienSkies.Core.Tests;

/// <summary>Skies beyond the Milky Way: other galaxies, and the made-up stars of the one a planet is in.</summary>
public class GalaxyTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private static IReadOnlyList<PlanetConfig> Tour()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        var list = TourList.Load(Path.Combine(dir, "tours", "nearby-galaxies-tour.csv"), Stars);
        Assert.Empty(list.Problems);
        return list.Planets.Select(p => p.ToConfig(Stars, 0, 0)!).ToList();
    }

    [Fact]
    public void AtTheSunsPlace_TheRecipeGivesAsManyNakedEyeStarsAsEarthHas()
    {
        // The full catalog has 518, 5,037 and 8,866 stars down to these magnitudes.
        Assert.InRange(GalaxyStars.Build(Galaxy.MilkyWay, Vector3d.Zero, 4).Count, 400, 650);
        Assert.InRange(GalaxyStars.Build(Galaxy.MilkyWay, Vector3d.Zero, 6).Count, 4200, 6000);
        Assert.InRange(GalaxyStars.Build(Galaxy.MilkyWay, Vector3d.Zero, 6.5).Count, 7500, 10500);
    }

    [Fact]
    public void TheSunSitsInTheMilkyWaysDisc()
    {
        var sun = Galaxy.MilkyWay.ToDisc(Vector3d.Zero);
        Assert.InRange(sun.X, 8100, 8250);
        Assert.InRange(System.Math.Abs(sun.Z), 0, 50);
        Assert.InRange(Galaxy.MilkyWay.DiscLight(sun.X), 20, 28); // 24 L☉/pc² measured
    }

    [Theory]
    [InlineData("Large Magellanic Cloud", 34.7)]
    [InlineData("Andromeda Galaxy", 77)]
    [InlineData("Triangulum Galaxy", 54)]
    public void DiscsHaveTheirMeasuredTiltSeenFromEarth(string name, double tiltDeg)
    {
        var g = Galaxy.Known.Single(x => x.Name == name);
        double cos = System.Math.Abs(Vector3d.Dot(g.Pole, g.Centre.Normalized()));
        Assert.Equal(tiltDeg, System.Math.Acos(cos) / Units.Deg, 3);
    }

    [Fact]
    public void AndromedasNorthEastEndRecedes()
    {
        // A star on the long axis toward position angle 38° moves away from us as the disc turns about its pole.
        var g = Galaxy.Andromeda;
        var (los, north, east) = Equatorial.SkyPlaneBasis(g.RaDeg, g.DecDeg);
        var end = north * System.Math.Cos(38 * Units.Deg) + east * System.Math.Sin(38 * Units.Deg);
        Assert.True(Vector3d.Dot(Vector3d.Cross(g.Pole, end), los) > 0.9);
    }

    [Fact]
    public void OrdinarySkiesAreUntouched()
    {
        Assert.Null(GalaxySky.For(Vector3d.Zero));
        Assert.Null(GalaxySky.For(GlobularCluster.OmegaCentauri.Centre));
        foreach (var p in CatalogLoader.LoadExoplanets()) Assert.Null(GalaxySky.For(p.HostPosition));
    }

    [Fact]
    public void TourStopsAreInTheGalaxiesTheyName()
    {
        string[] inside = Tour().Select(c => AlienSky.Build(c.Planet, Stars).Galaxies!.Inside?.Name ?? "none").ToArray();
        Assert.Equal(["none", "Large Magellanic Cloud", "Large Magellanic Cloud", "Small Magellanic Cloud",
            "Andromeda Galaxy", "Andromeda Galaxy", "Triangulum Galaxy"], inside);
        // Close enough to the disc's mid-plane to be among its stars.
        foreach (var c in Tour().Skip(1))
        {
            var g = GalaxySky.For(c.Planet.HostPosition)!.Inside!;
            Assert.InRange(System.Math.Abs(g.ToDisc(c.Planet.HostPosition).Z), 0, 50);
        }
    }

    [Fact]
    public void InAnotherGalaxy_TheSkyIsFullOfItsStars_AndNoneOfOurs()
    {
        var sky = AlienSky.Build(Tour()[1].Planet, Stars);
        var galaxies = sky.Galaxies!;
        Assert.InRange(galaxies.Stars.Count, 3000, GalaxyStars.StarBudget);
        Assert.Contains(Galaxy.MilkyWay, galaxies.Others);
        Assert.DoesNotContain(galaxies.Inside, galaxies.Others);
        Assert.All(sky.Stars, s => Assert.True(s.IsSol || s.Id.StartsWith(GalaxyStars.IdPrefix)));
        // The same host always gets the same stars.
        Assert.Equal(galaxies.Stars.Select(s => s.Direction), GalaxySky.For(sky.Planet.HostPosition)!.Stars.Select(s => s.Direction));
    }

    [Fact]
    public void AboveTheMilkyWay_HardlyAStarIsBrightEnoughToSee()
    {
        var sky = AlienSky.Build(Tour()[0].Planet, Stars);
        Assert.Null(sky.Galaxies!.Glow);
        Assert.InRange(sky.Stars.Count, 1, 50);
    }

    [Fact]
    public void TheOwnGalaxysGlowIsABandBrightestTowardTheCentre()
    {
        var g = Galaxy.Andromeda;
        var host = Tour()[4].Planet.HostPosition;
        var glow = GalaxySky.For(host)!.Glow!;
        double toward = glow.Sample((g.Centre - host).Normalized() * 0.98 + g.Pole * 0.2).Level;
        Assert.True(toward > 2 * glow.Sample(g.Pole).Level);
        Assert.InRange(toward, 0.1, 2);
    }

    [Fact]
    public void FlightsCarryTheMadeUpStars()
    {
        var tour = Tour();
        AlienSky a = AlienSky.Build(tour[1].Planet, Stars), b = AlienSky.Build(tour[3].Planet, Stars);
        var flight = new FlightSky(Stars, a, b);
        Assert.Equal(a.Galaxies!.Stars.Count + b.Galaxies!.Stars.Count, flight.Stars.Count(s => s.Id.StartsWith(GalaxyStars.IdPrefix)));
    }
}

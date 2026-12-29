using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Rendering;

namespace AlienSkies.Core.Tests;

/// <summary>Where the observer stands at each tour stop.</summary>
public class TourSpotTests
{
    /// <summary>The spots of the first stops of a one-planet tour: the same planet, visited again and again.</summary>
    private static List<(string Planet, double Lat, double Lon)> Visits(bool random, int seed, bool flights = false)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "star,planet\nTau Ceti,Home\n");
            var settings = new SaverSettings
            {
                TourMode = true, TourListFile = path, TourIntervalMinutes = 1e-9, TourFlights = flights, FlightSeconds = 1e-6,
                TourRandomSpot = random, LatitudeDeg = 12, LongitudeDeg = 34,
            };
            var scene = new SkyScene(settings, seed);
            var visits = new List<(string, double, double)>();
            for (int i = 0; i < 4; i++)
            {
                visits.Add((scene.Config.Planet.PlanetName, scene.Config.LatitudeDeg, scene.Config.LongitudeDeg));
                Thread.Sleep(1);
                scene.Tick();
                if (!flights) continue;
                Assert.NotNull(scene.Flight);
                Thread.Sleep(1);
                SpinWait.SpinUntil(() => { scene.Tick(); return scene.Flight is null; }, 10_000); // flights last at least a second
                Assert.Null(scene.Flight);
            }
            return visits;
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryVisitToAPlanet_IsAtADifferentSpot_IncludingTheFirst(bool flights)
    {
        var visits = Visits(random: true, seed: 1, flights);
        Assert.Single(visits.Select(v => v.Planet).Distinct());
        Assert.Equal(4, visits.Select(v => v.Lat).Distinct().Count());
        Assert.Equal(4, visits.Select(v => v.Lon).Distinct().Count());
        Assert.DoesNotContain(visits, v => v.Lat == 12 || v.Lon == 34);
        Assert.All(visits, v => { Assert.InRange(v.Lat, -90, 90); Assert.InRange(v.Lon, 0, 360); });
        Assert.NotEqual(visits[0], Visits(random: true, seed: 2)[0]); // a new start opens on a new sky
    }

    [Fact]
    public void SameSeed_GivesTheSameSpots_SoSeparateMonitorsAgree() =>
        Assert.Equal(Visits(random: true, seed: 7), Visits(random: true, seed: 7));

    [Fact]
    public void TurnedOff_StaysAtTheObserverSettings() =>
        Assert.All(Visits(random: false, seed: 1), v => Assert.Equal((12.0, 34.0), (v.Lat, v.Lon)));

    [Theory]
    [InlineData(30, 0, "latitude 30° N, longitude 0°")]
    [InlineData(-33.87, 151.21, "latitude 33.9° S, longitude 151.2° E")]
    [InlineData(0.01, 270, "latitude 0°, longitude 90° W")]
    [InlineData(-90, 180, "latitude 90° S, longitude 180°")]
    [InlineData(5, 359.99, "latitude 5° N, longitude 0°")]
    public void LocationIsSpelledOut(double lat, double lon, string expected) =>
        Assert.Equal(expected, new PlanetConfig { Planet = CatalogLoader.LoadExoplanets()[0], LatitudeDeg = lat, LongitudeDeg = lon }.LocationText);

    [Fact]
    public void WithoutATour_TheObserverSettingsAreUsed()
    {
        var scene = new SkyScene(new SaverSettings { LatitudeDeg = 12, LongitudeDeg = 34 });
        Assert.Equal((12.0, 34.0), (scene.Config.LatitudeDeg, scene.Config.LongitudeDeg));
    }
}

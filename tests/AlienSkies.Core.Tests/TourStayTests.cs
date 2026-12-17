using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Rendering;

namespace AlienSkies.Core.Tests;

/// <summary>Tour interval 0: stay until the sky has turned once.</summary>
public class TourStayTests
{
    [Fact]
    public void FullTurn_IsOneSiderealDayAtTheTimeScale()
    {
        // One Earth day at 600× is 144 s (2.4 minutes).
        Assert.Equal(144, SkyScene.FullTurnStay(1, 600).TotalSeconds, 6);
        Assert.Equal(144, SkyScene.FullTurnStay(1, -600).TotalSeconds, 6); // time running backwards turns the sky too
    }

    [Fact]
    public void FullTurn_IsCapped_AndHasAFallbackWhenTimeStops()
    {
        Assert.Equal(SkyScene.LongestFullTurnStay, SkyScene.FullTurnStay(365, 600));
        Assert.Equal(SkyScene.StoppedTimeStay, SkyScene.FullTurnStay(1, 0));
    }

    [Fact]
    public void TidallyLockedPlanet_TurnsOncePerOrbit()
    {
        var planet = new ExoplanetSystem("Test b", "Test", 10, 20, 5, null, null, null, 0.03, 6.1, null, null);
        var locked = new PlanetFrame(new PlanetConfig { Planet = planet, OrbitalPeriodDays = 6.1, SemiMajorAxisAu = 0.03, TidallyLocked = true });
        var free = new PlanetFrame(new PlanetConfig { Planet = planet, OrbitalPeriodDays = 6.1, SemiMajorAxisAu = 0.03, RotationPeriodHours = -36 });
        Assert.Equal(6.1, locked.SiderealDayDays, 9);
        Assert.Equal(1.5, free.SiderealDayDays, 9);
    }

    [Fact]
    public void IntervalZero_StaysForOneTurn_NonzeroKeepsTheInterval()
    {
        var settings = new SaverSettings { TourMode = true, TourIntervalMinutes = 0, TimeScale = 600 };
        var scene = new SkyScene(settings);
        Assert.Equal(SkyScene.FullTurnStay(scene.Frame.SiderealDayDays, 600), scene.TourStay);
        scene.Tick();
        Assert.Null(scene.Flight); // hasn't moved on straight away

        settings.TourIntervalMinutes = 7;
        Assert.Equal(TimeSpan.FromMinutes(7), scene.TourStay);
    }
}

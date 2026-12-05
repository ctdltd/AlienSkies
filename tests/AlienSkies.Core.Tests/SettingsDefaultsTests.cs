using AlienSkies.Core.Astronomy;
using AlienSkies.Rendering;

namespace AlienSkies.Core.Tests;

public class SettingsDefaultsTests
{
    [Fact]
    public void ResetPutsSettingsBackButKeepsImaginaryPlanets()
    {
        var mine = new ImaginaryPlanet { HostStar = "Vega", Name = "Zorg" };
        var s = new SaverSettings
        {
            PlanetName = "TRAPPIST-1 e", StarsInDaylight = 0.1, ShowGround = false, TourMode = true,
            MilkyWayStyle = MilkyWayStyle.Detailed, DaylightBrightness = 1,
        };
        s.ImaginaryPlanets.Add(mine);

        s.ResetToDefaults();

        var d = new SaverSettings();
        Assert.Equal(d.PlanetName, s.PlanetName);
        Assert.Equal(d.StarsInDaylight, s.StarsInDaylight);
        Assert.Equal(d.ShowGround, s.ShowGround);
        Assert.Equal(d.TourMode, s.TourMode);
        Assert.Equal(d.MilkyWayStyle, s.MilkyWayStyle);
        Assert.Equal(d.DaylightBrightness, s.DaylightBrightness);
        Assert.Same(mine, Assert.Single(s.ImaginaryPlanets));
    }

    [Theory]
    [InlineData("12:00", 0.7)]   // daytime: just Daylight brightness
    [InlineData("19:59", 0.7)]
    [InlineData("20:30", 0.7 * (1 - 0.5 * 0.65))] // fading down
    [InlineData("23:00", 0.7 * 0.35)]  // night
    [InlineData("03:00", 0.7 * 0.35)]
    [InlineData("06:30", 0.7 * (1 - 0.5 * 0.65))] // fading back up
    [InlineData("07:00", 0.7)]
    public void DaylightIsDimmerDuringTheViewersNight(string clock, double expected)
    {
        var s = new SaverSettings();
        Assert.Equal(expected, s.DaylightScale(TimeSpan.Parse(clock)), 6);
    }

    [Fact]
    public void NightDimmingCanBeTurnedOff()
    {
        var s = new SaverSettings { DimDaylightAtNight = false, DaylightBrightness = 1 };
        Assert.Equal(1, s.DaylightScale(TimeSpan.FromHours(23)));
    }
}

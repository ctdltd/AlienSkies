using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using Xunit;

namespace AlienSkies.Core.Tests;

/// <summary>Variable stars: eclipses, pulses, flares, dips and soot fades, as suns and in the night sky.</summary>
public class VariableStarTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private static VariableStar Known(string name) => VariableStars.Known.Single(v => v.Name == name);

    private static PlanetConfig Imaginary(string host) =>
        new ImaginaryPlanet { HostStar = host }.ToConfig(Stars, 0, 0)!;

    [Fact]
    public void Algol_FromEarth_DimsAThirdOfTheWayEveryTwoPointEightSevenDays()
    {
        var algol = Known("Algol");
        double minimum = algol.EpochDays;
        Assert.Equal(1.27, algol.Light(minimum).DeltaMagnitude, 2);
        Assert.Equal(1.27, algol.Light(minimum + 100 * algol.PeriodDays).DeltaMagnitude, 2);
        Assert.Equal(0, algol.Light(minimum + 0.25 * algol.PeriodDays).DeltaMagnitude, 3); // between eclipses
        Assert.InRange(algol.Light(minimum + 0.5 * algol.PeriodDays).DeltaMagnitude, 0.05, 0.07); // the faint secondary eclipse
        Assert.Equal(0, algol.Light(minimum + 0.25 * algol.PeriodDays + 0.2).DeltaMagnitude, 3);
        // About ten hours from first to last contact.
        Assert.True(algol.Light(minimum + 0.18).DeltaMagnitude > 0.1);
        Assert.Equal(0, algol.Light(minimum + 0.21).DeltaMagnitude, 3);
    }

    [Fact]
    public void Eclipses_OnlyShowNearEarthsLineOfSight()
    {
        var algol = Known("Algol");
        var star = Stars.Single(s => s.Id == "14576").Position;
        var fromEarth = VariableStars.View(algol, star, Vector3d.Zero);
        Assert.Equal(1, fromEarth.EclipseScale, 6);
        Assert.Equal(0, fromEarth.DelayDays, 6);

        // A viewer well off to the side of the pair looks at it across its orbit plane at a different angle: no eclipses.
        var side = Vector3d.Cross(star, Vector3d.UnitZ).Normalized() * star.Length;
        var fromSide = VariableStars.View(algol, star, side);
        Assert.Equal(0, fromSide.EclipseScale, 6);
        Assert.Equal(0, fromSide.At(algol.EpochDays + fromSide.DelayDays).DeltaMagnitude, 6);

        // Pulsations and flares look the same from anywhere.
        Assert.Equal(1, VariableStars.View(Known("Mira"), star, side).EclipseScale);
    }

    [Fact]
    public void LightTime_ShiftsTheClockByTheDifferenceInDistance()
    {
        var star = new Vector3d(100, 0, 0);
        var view = VariableStars.View(Known("Mira"), star, new Vector3d(10, 0, 0));
        // 10 pc nearer: the viewer sees each maximum about 32.6 years before Earth does.
        Assert.Equal(-10 * VariableStars.DaysPerParsec, view.DelayDays, 6);
        Assert.Equal(Known("Mira").Light(1000).DeltaMagnitude, view.At(1000 + view.DelayDays).DeltaMagnitude, 9);
    }

    [Fact]
    public void Mira_SwingsSixMagnitudesAndReddensAsItFades()
    {
        var mira = Known("Mira");
        var max = mira.Light(mira.EpochDays);
        var min = mira.Light(mira.EpochDays + (1 - mira.RiseFraction) * mira.PeriodDays);
        Assert.Equal(3.4 - 6.47, max.DeltaMagnitude, 6);
        Assert.Equal(0, max.BelowBrightest, 6);
        Assert.Equal(9.3 - 6.47, min.DeltaMagnitude, 6);
        Assert.True(min.DeltaBV > max.DeltaBV + 0.4);
        Assert.InRange(max.FluxRatio / min.FluxRatio, 200, 250);
        Assert.Equal("Mira pulsates every 331.96 days: at its brightest", mira.Describe(max));
        Assert.StartsWith("Mira pulsates every 331.96 days: now 0.4", mira.Describe(min));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.75, 1)]
    [InlineData(0.375, 0.5)]
    [InlineData(0.875, 0.5)]
    public void Cepheids_FadeSlowlyAndRiseFast(double phase, double expected)
    {
        Assert.Equal(expected, VariableStar.PulseShape(phase, 0.25), 6);
    }

    [Fact]
    public void Flares_AreRepeatableRareWhenStrongAndBlue()
    {
        var proxima = Known("Proxima Centauri");
        int samples = 0, flaring = 0, strong = 0;
        double peak = 0;
        bool wasStrong = false;
        for (double t = 0; t < 60; t += 1.0 / 1440) // every minute for two months
        {
            var light = proxima.Light(t);
            Assert.Equal(light, proxima.Light(t)); // the same flare whenever and wherever it is asked for
            samples++;
            if (light.FlareFlux > 0.05) flaring++;
            bool isStrong = light.DeltaMagnitude < -1;
            if (isStrong && !wasStrong) strong++;
            wasStrong = isStrong;
            peak = System.Math.Min(peak, light.DeltaMagnitude);
            if (light.FlareFlux > 0) Assert.True(light.DeltaBV < 0);
        }
        // Proxima flares several times a day, but is quiet most of the time; strong flares come every few days.
        Assert.InRange(flaring / (double)samples, 0.02, 0.4);
        Assert.InRange(strong, 5, 40);
        Assert.InRange(peak, -4.1, -1.5);
    }

    [Fact]
    public void RedDwarfs_Flare_GiantsDoNot()
    {
        Assert.True(VariableStars.IsRedDwarf(15.6, 1.9));  // Proxima
        Assert.False(VariableStars.IsRedDwarf(-5.5, 1.85)); // Betelgeuse
        Assert.False(VariableStars.IsRedDwarf(4.8, 0.65));  // the Sun
        var trappist = new ImaginaryPlanet { HostStar = "TRAPPIST-1" };
        var sky = AlienSky.Build(CatalogLoader.LoadExoplanets().First(p => p.HostName == "TRAPPIST-1"), Stars);
        Assert.Equal(VariableKind.Flare, sky.HostVariable?.Star.Kind);
        Assert.Null(AlienSky.Build(CatalogLoader.LoadExoplanets().First(p => p.HostName == "eps Eridani"), Stars).HostVariable);
    }

    [Fact]
    public void ProximaFlares_LightUpItsPlanetsSun()
    {
        var config = Imaginary("Proxima Centauri");
        var sky = AlienSky.Build(config.Planet, Stars);
        var at = new PlanetFrame(config).PlanetOffsetAu(0);
        var view = sky.HostVariable!;
        Assert.Equal("Proxima Centauri", view.Star.Name);
        // Find a strong flare as the planet sees it.
        double t = Enumerable.Range(0, 30 * 1440).Select(i => i / 1440.0).First(x => view.At(x).DeltaMagnitude < -1);
        var quiet = sky.SunsFromPlanet(at, t, variability: false)[0];
        var flaring = sky.SunsFromPlanet(at, t)[0];
        Assert.True(flaring.ApparentMagnitude < quiet.ApparentMagnitude - 1);
        Assert.True(flaring.Variation > 2.5);
        Assert.True(flaring.ColorBV < quiet.ColorBV);
        Assert.StartsWith("Proxima Centauri is flaring: ", view.Star.Describe(view.At(t)));
    }

    [Fact]
    public void MiraAsASun_WaxesAndWanes()
    {
        var config = Imaginary("Mira");
        var sky = AlienSky.Build(config.Planet, Stars);
        var at = new PlanetFrame(config).PlanetOffsetAu(0);
        var view = sky.HostVariable!;
        Assert.Equal(VariableKind.Pulsating, view.Star.Kind);
        var mira = view.Star;
        var mags = Enumerable.Range(0, 34).Select(i => sky.SunsFromPlanet(at, i * 10.0)[0].ApparentMagnitude).ToList();
        Assert.InRange(mags.Max() - mags.Min(), 5.5, 5.9);
        Assert.Equal(331.96, mira.PeriodDays);
    }

    [Fact]
    public void Algol_IsAPairWhosePlanetSeesItsOwnEclipses()
    {
        var pair = KnownBinaries.CircumbinaryFor("Algol")!;
        Assert.True(pair.IsCalled("HIP 14576"));
        // At primary minimum as seen from Earth, the dim subgiant is on Earth's side of the bright star.
        var (_, _, away) = pair.Orbit.SkyOffsetAu(Known("Algol").EpochDays);
        Assert.True(away < -0.06);
        var sky = AlienSky.Build(Imaginary("Algol").Planet, Stars);
        Assert.NotNull(sky.Circumbinary);
        Assert.Null(sky.HostVariable); // the eclipses come from the two suns themselves
    }

    [Fact]
    public void NightSky_CarriesVariablesWithTheirViewpoint()
    {
        // From Proxima b, Mira is still a Mira, and Algol 90 light-years off is seen nearly along Earth's line of sight.
        var sky = AlienSky.Build(Imaginary("Proxima Centauri").Planet, Stars);
        var mira = sky.Stars.Single(s => s.Name == "Mira");
        Assert.Equal(VariableKind.Pulsating, mira.Variable!.Star.Kind);
        var algol = sky.Stars.Single(s => s.Name == "Algol");
        Assert.InRange(algol.Variable!.EclipseScale, 0.7, 1);
        Assert.Null(sky.Stars.Single(s => s.Name == "Sirius").Variable);
    }

    [Fact]
    public void TabbysStar_DipsByUpToAFifth()
    {
        var tabby = Known("Tabby's Star");
        var light = Enumerable.Range(0, 4000).Select(i => tabby.Light(i * 0.5)).ToList();
        double deepest = light.Max(l => l.DeltaMagnitude);
        Assert.InRange(deepest, 0.03, 0.4);
        Assert.All(light, l => Assert.True(l.DeltaMagnitude >= 0));
        Assert.InRange(light.Count(l => l.DeltaMagnitude > 0.005) / (double)light.Count, 0.02, 0.5); // mostly steady
    }

    [Fact]
    public void RCoronaeBorealis_FadesDeeplyNowAndThen()
    {
        var rcrb = Known("R Coronae Borealis");
        var light = Enumerable.Range(0, 20000).Select(i => rcrb.Light(i)).ToList();
        Assert.InRange(light.Max(l => l.DeltaMagnitude), 4, 7);
        Assert.InRange(light.Count(l => l.DeltaMagnitude > 1) / (double)light.Count, 0.05, 0.6);
    }

    [Fact]
    public void FlareTour_EveryHostFlares()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        var tour = TourList.Load(Path.Combine(dir, "tours", "flare-stars-tour.csv"), Stars);
        Assert.True(tour.Planets.Count >= 6); // the rest name catalog stars the small test catalog lacks
        foreach (var planet in tour.Planets)
        {
            var sky = AlienSky.Build(planet.ToConfig(Stars, 0, 0)!.Planet, Stars);
            Assert.Equal(VariableKind.Flare, sky.HostVariable?.Star.Kind);
        }
    }

    [Fact]
    public void KnownStars_MatchTheirCatalogEntries()
    {
        foreach (var v in VariableStars.Known.Where(v => v.CatalogId is not null))
        {
            var star = Stars.FirstOrDefault(s => s.Id == v.CatalogId);
            if (star is null) continue; // the built-in sample catalog holds only the brightest stars
            if (v.Kind is VariableKind.Pulsating or VariableKind.Eclipsing)
                Assert.InRange(Units.ApparentMagnitude(star.AbsoluteMagnitude, star.Position.Length) - v.CatalogV, -0.3, 0.3);
        }
        Assert.All(VariableStars.Known, v => Assert.True(v.MaxBrightening <= VariableStars.LargestBrightening));
    }
}

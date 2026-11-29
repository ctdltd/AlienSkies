using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;

namespace AlienSkies.Core.Tests;

public class PlanetLabelTests
{
    private static ExoplanetSystem Planet(string name) =>
        CatalogLoader.LoadExoplanets().Single(p => p.PlanetName == name);

    [Fact]
    public void Kepler16b_IsCircumbinaryGiant()
    {
        var labels = PlanetLabels.For(Planet("Kepler-16 b"));
        Assert.Contains("circumbinary", labels);
        Assert.Contains("gas giant", labels);
        Assert.DoesNotContain("tidally locked", labels);
        Assert.DoesNotContain("binary star", labels);
    }

    [Theory]
    [InlineData("Proxima Cen b")]
    [InlineData("TRAPPIST-1 e")]
    public void CloseInRedDwarfPlanets_AreLockedAndInTheHabitableZone(string name)
    {
        var labels = PlanetLabels.For(Planet(name));
        Assert.Contains("tidally locked", labels);
        Assert.Contains("habitable zone", labels);
        Assert.Contains("Earth-sized", labels);
    }

    [Fact]
    public void ComponentHostNames_AreBinaryStars()
    {
        var labels = PlanetLabels.For(Planet("alf Cen A (hypothetical Earth)"));
        Assert.Contains("binary star", labels);
        Assert.Contains("habitable zone", labels);
    }

    [Fact]
    public void Decorate_AppendsOrMergesBrackets()
    {
        Assert.Equal("Kepler-16 b", PlanetLabels.Decorate("Kepler-16 b", []));
        Assert.Equal("Kepler-16 b (circumbinary, gas giant)", PlanetLabels.Decorate("Kepler-16 b", ["circumbinary", "gas giant"]));
        Assert.Equal("alf Cen A (hypothetical Earth, binary star)",
            PlanetLabels.Decorate("alf Cen A (hypothetical Earth)", ["binary star"]));
    }

    [Fact]
    public void ImaginaryPlanets_SayImaginaryOnce()
    {
        Assert.Equal(["habitable zone"], PlanetLabels.For(new ImaginaryPlanet())); // "Tau Ceti (imaginary)"
        var named = new ImaginaryPlanet { Name = "Hothouse", OrbitalRadiusAu = 0.05 };
        Assert.Equal(["imaginary", "tidally locked"], PlanetLabels.For(named));
    }
}

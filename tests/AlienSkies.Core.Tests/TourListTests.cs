using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Rendering;

namespace AlienSkies.Core.Tests;

public class TourListTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private static TourList.Result Parse(string text) => TourList.Parse(new StringReader(text), Stars);

    [Fact]
    public void StarAndPlanet_AreEnough()
    {
        var r = Parse("star,planet\nTau Ceti,Tau Ceti f\nVega,\n");
        Assert.Empty(r.Problems);
        Assert.Equal(["Tau Ceti f", "Vega (imaginary)"], r.Planets.Select(p => p.DisplayName));
        Assert.NotNull(r.Planets[0].ToConfig(Stars, 0, 0));
        Assert.Null(r.Planets[0].InventedStar);
    }

    [Fact]
    public void OptionalColumns_OverrideDefaults_InAnyOrder()
    {
        var p = Parse("planet,star,tilt,day_hours,locked,orbit_au,eccentricity,inclination\n" +
                      "Ceti Prime,HIP 8102,12,30,no,0.9,0.05,60").Planets.Single();
        Assert.Equal("Tau Ceti", Star.Find(Stars, "HIP 8102")!.Name);
        var c = p.ToConfig(Stars, 0, 0)!;
        Assert.Equal(0.9, c.SemiMajorAxisAu);
        Assert.Equal(0.05, c.Eccentricity);
        Assert.Equal(60, c.InclinationDeg);
        Assert.Equal(30, c.RotationPeriodHours);
        Assert.Equal(12, c.ObliquityDeg);
        Assert.False(c.TidallyLocked);
    }

    [Fact]
    public void BlankCells_GiveTheSettingsDefaults()
    {
        var fromList = Parse("star,planet,orbit_au,day_hours,tilt,locked\nTau Ceti,X,,,,").Planets.Single().ToConfig(Stars, 0, 0)!;
        var fromSettings = new ImaginaryPlanet { HostStar = "Tau Ceti", Name = "X" }.ToConfig(Stars, 0, 0)!;
        Assert.Equal(fromSettings.SemiMajorAxisAu, fromList.SemiMajorAxisAu);
        Assert.Equal(fromSettings.OrbitalPeriodDays, fromList.OrbitalPeriodDays);
        Assert.Equal(fromSettings.InclinationDeg, fromList.InclinationDeg);
        Assert.Equal(fromSettings.RotationPeriodHours, fromList.RotationPeriodHours);
        Assert.Equal(fromSettings.ObliquityDeg, fromList.ObliquityDeg);
    }

    [Fact]
    public void UnknownStar_IsInventedFromPositionAndSpectralType()
    {
        var p = Parse("star,planet,ra,dec,distance_ly,spectral_type\nNova Kessa,Kessa II,123.4,-45.6,85,G2V").Planets.Single();
        Assert.NotNull(p.InventedStar);
        var c = p.ToConfig(Stars, 0, 0)!;
        Assert.Equal("Nova Kessa", c.Planet.HostName);
        Assert.Equal(123.4, c.Planet.RaDeg, 6);
        Assert.Equal(-45.6, c.Planet.DecDeg, 6);
        Assert.Equal(85, c.Planet.DistanceParsecs * Units.LightYearsPerParsec, 6);
        // A G2V star is Sun-like, so the Earth-like orbit lands near 1 AU and a year.
        Assert.InRange(c.SemiMajorAxisAu, 0.85, 1.15);
        Assert.InRange(c.OrbitalPeriodDays, 300, 430);
    }

    [Fact]
    public void BadRows_AreSkippedWithAReason_AndTheRestLoad()
    {
        var r = Parse("""
            # my tour
            star,planet,orbit_au,locked,colour

            Nowhere Star,Lost
            Tau Ceti,Bad orbit,fast
            Tau Ceti,Bad lock,,maybe
            "Tau Ceti","Quoted, with comma"
            """);
        Assert.Equal(["Quoted, with comma"], r.Planets.Select(p => p.DisplayName));
        Assert.Equal(4, r.Problems.Count);
        Assert.Contains(r.Problems, s => s.Contains("colour"));
        Assert.Contains(r.Problems, s => s.Contains("Nowhere Star") && s.Contains("spectral_type"));
        Assert.Contains(r.Problems, s => s.Contains("orbit_au"));
        Assert.Contains(r.Problems, s => s.Contains("maybe"));
    }

    [Fact]
    public void LinesWrappedInQuotes_ByASpreadsheet_AreUnwrapped()
    {
        var r = Parse("""
            "# a comment, with a comma"
            "star,planet,ra,dec,distance_ly,spectral_type"
            "Tau Ceti,Tau Ceti f"
            "Nova,""Kessa, II"",1,2,3,B8 Ia,1329.8,The Original Series"
            "Vega"
            """);
        Assert.Empty(r.Problems);
        Assert.Equal(["Tau Ceti f", "Kessa, II", "Vega (imaginary)"], r.Planets.Select(p => p.DisplayName));
    }

    [Fact]
    public void MissingStarColumn_LoadsNothing()
    {
        var r = Parse("planet\nFoo");
        Assert.Empty(r.Planets);
        Assert.Single(r.Problems);
    }

    [Theory]
    [InlineData("G2V", 4.79, 0.65)]
    [InlineData("M0V", 8.91, 1.42)]
    [InlineData("g2", 4.79, 0.65)]
    [InlineData("K0III", 0.7, 1.00)]
    public void SpectralTypes_GiveTypicalMagnitudesAndColours(string type, double mv, double bv)
    {
        Assert.True(SpectralType.TryEstimate(type, out var v, out var c));
        Assert.Equal(mv, v, 2);
        Assert.Equal(bv, c, 2);
    }

    [Fact]
    public void SpectralTypes_RedDwarfsAreFaint_AndOddTypesAreRefused()
    {
        Assert.True(SpectralType.TryEstimate("M5.5V", out var proxima, out _));
        Assert.InRange(proxima, 14.5, 16.5); // Proxima Centauri is M 15.5
        Assert.False(SpectralType.TryEstimate("DA2", out _, out _));
        Assert.False(SpectralType.TryEstimate("T5", out _, out _));
    }

    [Fact]
    public void InventedStar_IsNotSavedWithSettings()
    {
        var s = new SaverSettings();
        s.ImaginaryPlanets.Add(Parse("star,ra,dec,distance_ly,spectral_type\nNova,1,2,3,K5V").Planets.Single());
        var copy = s.Clone();
        Assert.Null(copy.ImaginaryPlanets.Single().InventedStar);
    }

    [Fact]
    public void Tour_VisitsTheListInOrder_AndLoops()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "star,planet\nTau Ceti,First\nVega,Second\nNova,Third\n");
            var settings = new SaverSettings { TourMode = true, TourListFile = path, TourIntervalMinutes = 1e-9, TourFlights = false };
            var scene = new SkyScene(settings);
            Assert.Single(scene.TourListProblems); // Nova has no position or type
            var visited = new List<string> { scene.Sky.Planet.PlanetName };
            for (int i = 0; i < 4; i++)
            {
                Thread.Sleep(2);
                scene.Tick();
                visited.Add(scene.Sky.Planet.PlanetName);
            }
            Assert.Equal(["First", "Second", "First", "Second", "First"], visited);
        }
        finally { File.Delete(path); }
    }
}

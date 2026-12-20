using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using Xunit;

namespace AlienSkies.Core.Tests;

public class BrownDwarfTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private const string Header = "star,planet,orbit_au,period_days,ra,dec,distance_ly,spectral_type\n";

    private static TourList.Result Parse(string text, IReadOnlyList<Star>? stars = null) =>
        TourList.Parse(new StringReader(text), stars ?? Stars);

    private static ImaginaryPlanet Row(string row, IReadOnlyList<Star>? stars = null) =>
        Parse(Header + row, stars) is { Problems.Count: 0 } r
            ? r.Planets.Single()
            : throw new Xunit.Sdk.XunitException(string.Join("; ", Parse(Header + row, stars).Problems));

    private static string ToursDir()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        return Path.Combine(dir, "tours");
    }

    [Theory]
    [InlineData("L0", true)]
    [InlineData("T6.5", true)]
    [InlineData("Y1", true)]
    [InlineData("l7.5", true)]
    [InlineData("M5.5V", false)]
    [InlineData("G2V", false)]
    [InlineData("pulsar", false)]
    public void BrownDwarfTypes_AreLTY(string type, bool expected) => Assert.Equal(expected, BrownDwarfs.IsBrownDwarfType(type));

    [Fact]
    public void Sequence_CoolsAndDimsFromLToY()
    {
        string[] types = ["L0", "L5", "T0", "T5", "T8", "Y0", "Y4"];
        var seq = types.Select(t => BrownDwarfs.Typical(t, 0, 0, t)!).ToArray();
        for (int i = 1; i < seq.Length; i++)
        {
            Assert.True(seq[i].TemperatureK < seq[i - 1].TemperatureK, types[i]);
            Assert.True(seq[i].AbsoluteV > seq[i - 1].AbsoluteV, types[i]);
            Assert.True(seq[i].MassSolar < BrownDwarfs.MaxMassSolar, types[i]);
            Assert.InRange(seq[i].RadiusSolar, 0.085, 0.11); // about Jupiter's size, whatever the type
        }
        // Pecaut & Mamajek: L0 2270 K, M_V 20.0; L4 M_V 22.3.
        Assert.Equal(2270, seq[0].TemperatureK, 0);
        Assert.Equal(20.0, seq[0].AbsoluteV, 1);
        Assert.Null(BrownDwarfs.Typical("x", 0, 0, "G2V"));
    }

    [Theory]
    [InlineData(5772)]
    [InlineData(4000)]
    [InlineData(3200)]
    public void BVFromTemperature_InvertsTheColourTemperature(double kelvin) =>
        Assert.Equal(kelvin, StellarEstimates.TemperatureFromBV(StellarEstimates.BVFromTemperature(kelvin)), 0);

    [Fact]
    public void Colours_RunFromOrangeToPureRed()
    {
        // The ordinary range is unchanged; brown dwarfs carry on into deeper reds.
        var atTwo = StarColor.FromBV(2.0);
        Assert.Equal(0.7462, atTwo.G, 4);
        double lastG = atTwo.G;
        foreach (double k in new[] { 2270.0, 1710, 1255, 1000 })
        {
            var (r, g, b) = StarColor.FromBV(StellarEstimates.BVFromTemperature(k));
            Assert.Equal(1, r, 6);
            Assert.True(g < lastG, $"{k} K");
            Assert.True(b < 0.25, $"{k} K");
            lastG = g;
        }
        Assert.Equal((1.0, 0.0, 0.0), StarColor.FromBV(StellarEstimates.BVFromTemperature(400)));
    }

    [Fact]
    public void CatalogHostUnderTheHydrogenLimit_IsABrownDwarf_NotTheSun()
    {
        // A microlensing host: a mass, no V magnitude. It used to fall back to the Sun's brightness and colour.
        var planet = new ExoplanetSystem("KMT-2016-BLG-1820L b", "KMT-2016-BLG-1820L", 268, -29, 1920, null, null, 0.039, 1.08, null, null, null);
        var bd = BrownDwarfs.HostFor(planet)!;
        Assert.InRange(bd.TemperatureK, 600, 900); // a T dwarf after billions of years
        Assert.True(planet.HostAbsoluteV > 25);
        Assert.True(planet.HostColorBVOrEstimate > 8);
        var sky = AlienSky.Build(planet, []);
        Assert.Equal(bd.Name, sky.BrownDwarf?.Name);
        Assert.Equal(bd.RadiusSolar, sky.HostRadiusSolar);
        Assert.True(sky.SunsFromPlanet(new Vector3d(1.08, 0, 0), 0)[0].ApparentMagnitude > -5);

        // A low-mass star stays a star, and so does a catalog host with a measured V magnitude.
        Assert.Null(BrownDwarfs.HostFor(planet with { HostMassSolar = 0.09 }));
        Assert.Null(BrownDwarfs.HostFor(planet with { HostApparentV = 17.7 }));
    }

    [Fact]
    public void ListedCatalogHosts_AreFoundByArchiveName()
    {
        var young = new ExoplanetSystem("2MASS J04414489+2301513 b", "2MASS J04414489+2301513", 70.4371079, 23.0308544, 120.4,
            null, 0.231916, 0.019, 15, null, null, null);
        var bd = BrownDwarfs.HostFor(young)!;
        Assert.StartsWith("M8.5", bd.SpectralType);
        // Young and still swollen, so brighter than an old M8.5.
        Assert.True(bd.AbsoluteV < BrownDwarfs.Typical("x", 0, 0, "M8.5")!.AbsoluteV);
        Assert.Contains("habitable zone", PlanetLabels.For(young with { SemiMajorAxisAu = System.Math.Sqrt(bd.LuminositySolar) }));
    }

    [Fact]
    public void PositionMatch_IsTightEnoughToMissTheStarNextDoor()
    {
        // Gliese 229 B sits 7.8″ from Gliese 229 A (HIP 29295); A must stay an ordinary star.
        Assert.Null(BrownDwarfs.For("HIP 29295", 92.644590, -21.862908));
        Assert.Equal("Gliese 229 B", BrownDwarfs.For("anything", 92.6453, -21.8650)?.Name);
        // The halves of a pair are told apart by name, though they are within the position tolerance.
        Assert.Equal("Luhman 16 B", BrownDwarfs.For("Luhman 16 B", 162.3282, -53.3195)?.Name);
    }

    [Fact]
    public void InventedTypicalBrownDwarf_GetsAWarmCloseOrbit()
    {
        var p = Row("Nova Ember,Ember,,,40,10,30,T6");
        Assert.StartsWith(BrownDwarfs.IdPrefix, p.InventedStar!.Id);
        var config = p.ToConfig(Stars, 0, 0)!;
        Assert.True(config.Planet.HostIsBrownDwarf);
        Assert.True(config.TidallyLocked);
        var sky = AlienSky.Build(config.Planet, Stars);
        var bd = sky.BrownDwarf!;
        Assert.Equal("T6", bd.SpectralType);
        Assert.True(config.SemiMajorAxisAu > bd.RocheLimitAu);
        Assert.InRange(config.SemiMajorAxisAu, 0.001, 0.01);
        Assert.InRange(config.OrbitalPeriodDays, 0.1, 2);
        var sun = sky.SunsFromPlanet(new Vector3d(config.SemiMajorAxisAu, 0, 0), 0)[0];
        Assert.InRange(sun.ApparentMagnitude, -20, -12); // twilight, not daylight
        Assert.InRange(sun.AngularRadius / Units.Deg, 3, 20); // a big disc
    }

    [Fact]
    public void CoolestYDwarf_PlanetStaysOutsideTheRocheLimit()
    {
        var config = Row("Cold One,,,,40,10,30,Y4").ToConfig(Stars, 0, 0)!;
        var bd = AlienSky.Build(config.Planet, Stars).BrownDwarf!;
        Assert.True(StellarEstimates.EarthEquivalentDistanceAu(bd.LuminositySolar) < bd.RocheLimitAu);
        Assert.Equal(1.1 * bd.RocheLimitAu, config.SemiMajorAxisAu, 6);
    }

    [Fact]
    public void TypesPastY4_AreReported()
    {
        var r = Parse(Header + "Too Cold,,,,40,10,30,Y9\n");
        Assert.Empty(r.Planets);
        Assert.Contains("Y4", r.Problems.Single());
    }

    [Fact]
    public void Luhman16A_SeesLuhman16BAsASecondSun()
    {
        var config = Row("Luhman 16 A,,,,162.3282,-53.3195,6.5,L7.5").ToConfig(Stars, 0, 0)!;
        var sky = AlienSky.Build(config.Planet, Stars);
        Assert.Equal("Luhman 16 A", sky.BrownDwarf?.Name);
        var suns = sky.SunsFromPlanet(new Vector3d(config.SemiMajorAxisAu, 0, 0), 0);
        Assert.Equal(2, suns.Count);
        Assert.Equal("Luhman 16 B", suns[1].Name);
        Assert.InRange(suns[1].DistanceAu, 2, 5);
        Assert.InRange(suns[1].ApparentMagnitude, -6, -2);
    }

    [Fact]
    public void EpsilonIndiBa_SeesItsOrangeSunFarOff()
    {
        // The built-in sample catalog lacks ε Indi A, so add it as the full catalog has it.
        var epsIndA = new Star("108870", "Epsilon Indi", Equatorial.ToCartesian(330.822665, -56.779806, 1000 / 276.06), 6.89, 1.056);
        var stars = Stars.Append(epsIndA).ToList();
        var config = Row("Epsilon Indi Ba,,,,331.0263,-56.7765,11.82,T1", stars).ToConfig(stars, 0, 0)!;
        var sky = AlienSky.Build(config.Planet, stars);
        var suns = sky.SunsFromPlanet(new Vector3d(config.SemiMajorAxisAu, 0, 0), 0);
        var a = suns.Single(s => s.Name == "Epsilon Indi A");
        Assert.InRange(a.DistanceAu, 1300, 1600);
        Assert.InRange(a.ApparentMagnitude, -10, -8);
        Assert.Contains(suns, s => s.Name == "Epsilon Indi Bb");
        Assert.DoesNotContain(sky.Stars, s => s.Id == "108870"); // drawn once, as a sun
    }

    [Fact]
    public void BrownDwarfsTour_LoadsCleanly_AndEveryHostIsABrownDwarf()
    {
        var r = TourList.Load(Path.Combine(ToursDir(), "brown-dwarfs-tour.csv"), Stars);
        Assert.Empty(r.Problems);
        Assert.Equal(15, r.Planets.Count);
        foreach (var p in r.Planets)
        {
            var config = p.ToConfig(Stars, 0, 0)!;
            var sky = AlienSky.Build(config.Planet, Stars);
            Assert.True(sky.BrownDwarf is not null, p.DisplayName);
            Assert.True(config.SemiMajorAxisAu > sky.BrownDwarf!.RocheLimitAu, p.DisplayName);
            Assert.InRange(sky.SunsFromPlanet(new Vector3d(config.SemiMajorAxisAu, 0, 0), 0)[0].ApparentMagnitude, -24, -8);
        }
    }
}

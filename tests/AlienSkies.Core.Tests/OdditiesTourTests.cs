using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using Xunit;

namespace AlienSkies.Core.Tests;

/// <summary>Magnetars and the long-eclipse binaries added for the "oddities" sample tours.</summary>
public class OdditiesTourTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private const string Header = "star,planet,orbit_au,period_days,eccentricity,inclination,day_hours,tilt,locked,ra,dec,distance_ly,spectral_type\n";

    private static ImaginaryPlanet Row(string row)
    {
        var r = TourList.Parse(new StringReader(Header + row), Stars);
        Assert.Empty(r.Problems);
        return r.Planets.Single();
    }

    private static string ToursDir()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        return Path.Combine(dir, "tours");
    }

    [Fact]
    public void Magnetars_AreSlowYoungNeutronStars()
    {
        var magnetars = NeutronStars.Known.Where(n => n.Magnetar).ToList();
        Assert.True(magnetars.Count >= 10);
        foreach (var m in magnetars)
        {
            Assert.Equal("magnetar", m.Kind);
            Assert.False(m.IsBinary, m.Name);
            Assert.InRange(m.SpinPeriodSeconds!.Value, 1, 12);
            Assert.InRange(m.AbsoluteV, 5, 20);
        }
        Assert.Equal("pulsar", NeutronStars.Known.Single(n => n.Name == "Crab Pulsar").Kind);
        Assert.Equal("neutron star", NeutronStars.Known.Single(n => n.Name == "RX J1856.5-3754").Kind);
    }

    [Fact]
    public void MagnetarsTour_LoadsCleanly_AndEveryHostIsAListedMagnetar()
    {
        var r = TourList.Load(Path.Combine(ToursDir(), "magnetars-tour.csv"), Stars);
        Assert.Empty(r.Problems);
        Assert.Equal(12, r.Planets.Count);
        foreach (var p in r.Planets)
        {
            var config = p.ToConfig(Stars, 0, 0)!;
            var ns = AlienSky.Build(config.Planet, Stars).NeutronStar;
            Assert.True(ns is { Magnetar: true }, p.DisplayName);
        }
    }

    [Fact]
    public void MagnetarType_MakesANeutronStarHost()
    {
        var config = Row("Nowhere,,,,,,,,,10,20,5000,magnetar").ToConfig(Stars, 0, 0)!;
        Assert.True(config.Planet.HostIsNeutronStar);
    }

    [Theory]
    [InlineData("HIP 23416", "Epsilon Aurigae")]
    [InlineData("Saclateni", "Zeta Aurigae")]
    [InlineData("VV Cephei", "VV Cephei")]
    [InlineData("hip 14328", "Gamma Persei")]
    public void LongEclipsePairs_AreFoundByCatalogName(string name, string pair) =>
        Assert.Equal(pair, KnownBinaries.CircumbinaryFor(name)?.HostName);

    [Fact]
    public void LongEclipsePairs_AreSensible()
    {
        foreach (var name in new[] { "Epsilon Aurigae", "VV Cephei", "31 Cygni", "Zeta Aurigae", "Gamma Persei" })
        {
            var cb = KnownBinaries.CircumbinaryFor(name)!;
            // The stars must fit inside the orbit at periastron.
            double radiiAu = (cb.Primary.RadiusSolar + cb.Secondary.RadiusSolar) * Units.SolarRadiusAu;
            Assert.True(radiiAu < cb.Orbit.PeriastronAu, name);
            // Kepler's third law holds for the published period, separation and masses (within 5%).
            Assert.Equal(cb.Orbit.PeriodDays, PlanetConfig.KeplerPeriodDays(cb.Orbit.SemiMajorAxisAu, cb.TotalMassSolar), cb.Orbit.PeriodDays * 0.05);
            Assert.Equal(1.0, cb.Primary.LightFractionV + cb.Secondary.LightFractionV, 6);
        }
    }

    [Theory]
    // Epsilon Aurigae: the F star half hidden by the disk, mid 2010. The others: the blue star behind the giant.
    [InlineData("Epsilon Aurigae", 2010.55, true)]
    [InlineData("VV Cephei", 2018.3, false)]
    [InlineData("31 Cygni", 2014.2, false)]
    [InlineData("Zeta Aurigae", 2019.85, false)]
    [InlineData("Gamma Persei", 2019.85, false)]
    public void LongEclipsePairs_EclipseAsSeenFromEarth(string name, double year, bool primaryHidden)
    {
        var o = KnownBinaries.CircumbinaryFor(name)!;
        var (north, east, away) = o.Orbit.SkyOffsetAu(BinaryOrbit.DaysSinceJ2000(year));
        // Secondary in front (away < 0) hides the primary; behind (away > 0), the primary hides it.
        Assert.Equal(primaryHidden, away < 0);
        double sep = System.Math.Sqrt(north * north + east * east);
        Assert.True(sep < (o.Primary.RadiusSolar + o.Secondary.RadiusSolar) * Units.SolarRadiusAu, $"{name}: {sep:0.###} AU apart on the sky");
    }

    [Fact]
    public void EpsilonAurigae_PlanetCirclesBoth_AndSeesTheDiskCrossTheStar()
    {
        var config = Row("Epsilon Aurigae,,,,,89,,,,75.4922,43.8233,2132,F0Ia").ToConfig(Stars, 0, 0)!;
        var cb = KnownBinaries.CircumbinaryFor("Epsilon Aurigae")!;
        Assert.True(config.SemiMajorAxisAu >= cb.StableOrbitAu);
        Assert.Equal(PlanetConfig.KeplerPeriodDays(config.SemiMajorAxisAu, cb.TotalMassSolar), config.OrbitalPeriodDays, 3);

        var sky = AlienSky.Build(config.Planet, Stars);
        Assert.Same(cb, sky.Circumbinary);
        var frame = new PlanetFrame(config);
        // Within one turn of the pair, the dark disk passes in front of the F star as seen from the planet.
        double darkest = 1;
        for (double t = 0; t < cb.Orbit.PeriodDays; t += 2)
            darkest = System.Math.Min(darkest, sky.SunsFromPlanet(frame.PlanetOffsetAu(t), t)[0].VisibleFraction);
        Assert.InRange(darkest, 0.2, 0.7);
    }

    [Theory]
    [InlineData("strange-stars-tour.csv")]
    [InlineData("supernova-candidates-tour.csv")]
    [InlineData("runaway-stars-tour.csv")]
    [InlineData("oldest-stars-tour.csv")]
    [InlineData("weird-exoplanets-tour.csv")]
    [InlineData("star-clusters-tour.csv")]
    [InlineData("long-eclipses-tour.csv")]
    [InlineData("flare-stars-tour.csv")]
    [InlineData("local-neighbors-tour.csv")]
    [InlineData("niven-tour.csv")]
    public void CatalogTours_ParseWithoutFormatErrors(string file)
    {
        // These name catalog stars, which the small test catalog doesn't have, so only the format is checked here;
        // the Preview tool loads them against the full catalog (--tour-list) with no skipped rows.
        var r = TourList.Load(Path.Combine(ToursDir(), file), []);
        Assert.All(r.Problems, p => Assert.Contains("isn't in the star catalog", p));
        Assert.True(r.Planets.Count + r.Problems.Count >= 5);
    }
}

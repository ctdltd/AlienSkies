using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using Xunit;

namespace AlienSkies.Core.Tests;

public class NeutronStarTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();

    private static TourList.Result Parse(string text) => TourList.Parse(new StringReader(text), Stars);

    private static ImaginaryPlanet Row(string row) =>
        Parse("star,planet,orbit_au,period_days,ra,dec,distance_ly,spectral_type\n" + row) is { Problems.Count: 0 } r
            ? r.Planets.Single()
            : throw new Xunit.Sdk.XunitException(string.Join("; ", Parse("star,planet,orbit_au,period_days,ra,dec,distance_ly,spectral_type\n" + row).Problems));

    /// <summary>An archive pulsar planet, as the planet catalog has it (no V magnitude for the host).</summary>
    private static ExoplanetSystem Lich(double? vmag = null) =>
        new("PSR B1257+12 c", "PSR B1257+12", 195.0149029, 12.6823534, 600, vmag, null, 1.4, 0.36, 66.5419, 53, 0.0186);

    [Fact]
    public void ThermalGlow_MatchesTheSunAndRxJ1856()
    {
        Assert.Equal(Units.SunAbsoluteV, NeutronStar.ThermalAbsoluteV(NeutronStar.SolarRadiusKm, 5772), 6);
        // RX J1856.5−3754: V 25.7 at 123 pc, a 600 000 K surface.
        Assert.InRange(NeutronStar.ThermalAbsoluteV(12, 6e5), 19.8, 20.8);
    }

    [Fact]
    public void PulsarHost_IsATinyFaintPoint_NotTheSun()
    {
        var system = Lich();
        Assert.Equal("PSR B1257+12", NeutronStars.HostFor(system)?.Name);
        Assert.InRange(system.HostAbsoluteV, 21, 23.5);
        // The archive's V magnitude for a pulsar host belongs to some other star: ignored.
        Assert.Equal(system.HostAbsoluteV, Lich(vmag: 20.9).HostAbsoluteV);

        var sky = AlienSky.Build(system, []);
        Assert.True(sky.HostIsNeutronStar);
        Assert.Null(sky.Circumbinary);
        Assert.True(sky.HostRadiusSolar < 1e-4);
        Assert.Equal(NeutronStar.HotColorBV, sky.HostColorBV);
        var sun = sky.SunsFromPlanet(new Vector3d(0.36, 0, 0), 0).Single();
        // About as bright as the full Moon: no daylight.
        Assert.InRange(sun.ApparentMagnitude, -13, -10);
        Assert.Equal(sun.Direction, sky.NeutronStarFromPlanet(new Vector3d(0.36, 0, 0), 0)!.Value.Direction);
    }

    [Fact]
    public void UnlistedPulsar_IsATypicalNeutronStar()
    {
        var named = Lich() with { HostName = "PSR J9999+9999", RaDeg = 10, DecDeg = 10 };
        var ns = NeutronStars.HostFor(named)!;
        Assert.Equal(1.4, ns.MassSolar);
        Assert.False(ns.IsPulsar); // no known spin, so no beams
        var invented = Row("Nova Pulsar,Nova Pulsar b,,,20,20,500,neutron star");
        var config = invented.ToConfig(Stars, 0, 0)!;
        Assert.True(config.Planet.HostIsNeutronStar);
        Assert.Equal(1.0, config.SemiMajorAxisAu, 6);
        Assert.Equal(PlanetConfig.KeplerPeriodDays(1, 1.4), config.OrbitalPeriodDays, 6);
        Assert.True(AlienSky.Build(config.Planet, []).HostIsNeutronStar);
    }

    [Fact]
    public void TourRow_UsesTheListedPulsar_AndItsOrbit()
    {
        var p = Row("Crab Pulsar,,,,83.6331,22.0145,6197,pulsar");
        Assert.StartsWith(ExoplanetSystem.NeutronStarIdPrefix, p.InventedStar!.Id);
        var config = p.ToConfig(Stars, 0, 0)!;
        var sky = AlienSky.Build(config.Planet, []);
        Assert.Equal("Crab Pulsar", sky.NeutronStar?.Name);
        Assert.True(sky.NeutronStar!.IsPulsar);
        // The Crab shines in visible light from its magnetosphere: from 1 AU, as bright as our Sun.
        Assert.InRange(sky.SunsFromPlanet(new Vector3d(1, 0, 0), 0)[0].ApparentMagnitude, -29, -26.5);

        var real = Row("PSR B1257+12,PSR B1257+12 d,0.46,98.2114,195.0149,12.6824,1956.9,pulsar").ToConfig(Stars, 0, 0)!;
        Assert.Equal(0.46, real.SemiMajorAxisAu);
        Assert.Equal(98.2114, real.OrbitalPeriodDays);
    }

    [Fact]
    public void TourRow_RejectsPulsarTypeForTheStarOfABinary()
    {
        var r = Parse("star,ra,dec,distance_ly,spectral_type\nVela X-1,135.5286,-40.5547,3469.8,pulsar");
        Assert.Empty(r.Planets);
        Assert.Contains(r.Problems, x => x.Contains("ordinary star", StringComparison.Ordinal));
    }

    [Fact]
    public void XRayBinary_PlanetCirclesBoth_AndTheNeutronStarIsATinyCompanion()
    {
        var config = Row("Vela X-1,,,,135.5286,-40.5547,3469.8,B0.5Ia").ToConfig(Stars, 0, 0)!;
        var ns = NeutronStars.BinaryFor(config.Planet)!;
        Assert.Equal("Vela X-1", ns.Name);
        Assert.Equal(ns.TotalMassSolar, config.Planet.CentralMassSolar, 6);
        Assert.True(config.SemiMajorAxisAu >= ns.StableOrbitAu);

        var sky = AlienSky.Build(config.Planet, []);
        Assert.Same(ns, sky.NeutronStar);
        Assert.False(sky.HostIsNeutronStar);
        var companion = Assert.Single(sky.Companions);
        Assert.True(companion.RadiusSolar < 1e-4);
        double t = 1234;
        var star = sky.HostOffsetAu(t);
        var seen = sky.NeutronStarFromPlanet(Vector3d.Zero, t)!.Value;
        var at = seen.Direction * seen.DistanceAu;
        // The barycentre stays put, and the two are the orbit's separation apart.
        Assert.True((star * ns.Star!.MassSolar + at * ns.MassSolar).Length < 1e-9);
        Assert.InRange((at - star).Length, ns.Orbit!.PeriastronAu - 1e-9, ns.Orbit.ApastronAu + 1e-9);
        Assert.Equal(2, sky.SunsFromPlanet(new Vector3d(config.SemiMajorAxisAu, 0, 0), t).Count);
    }

    [Fact]
    public void BrightDisk_PushesThePlanetOut()
    {
        // Sco X-1's disk outshines its small star many times over; the planet sits where the two together give Earth's light.
        var withDisk = Row("Scorpius X-1,,,,244.9795,-15.6402,9132.4,K4IV").ToConfig(Stars, 0, 0)!;
        var alone = Row("Not Sco X-1,,,,10,10,9132.4,K4IV").ToConfig(Stars, 0, 0)!;
        Assert.True(withDisk.SemiMajorAxisAu > 3 * alone.SemiMajorAxisAu, $"{withDisk.SemiMajorAxisAu} vs {alone.SemiMajorAxisAu}");
    }

    [Fact]
    public void LonePulsar_IsNotMatchedByAStarNearby()
    {
        var crab = NeutronStars.Known.Single(n => n.Name == "Crab Pulsar");
        Assert.True(crab.Matches("Somebody", crab.RaDeg, crab.DecDeg + 0.01));
        Assert.False(crab.Matches("Somebody", crab.RaDeg, crab.DecDeg + 0.05));
    }

    [Fact]
    public void Table_IsSensible()
    {
        foreach (var n in NeutronStars.Known)
        {
            Assert.InRange(n.MassSolar, 1.0, 2.2);
            if (n.Orbit is not { } o) continue;
            Assert.True(n.StableOrbitAu > o.ApastronAu, n.Name);
            Assert.True(n.DiskRadiusAu < o.PeriastronAu, n.Name);
            Assert.Equal(n.DiskGlow > 0, n.DiskRadiusAu > 0);
        }
    }

    [Theory]
    [InlineData("pulsars-tour.csv", 10)]
    [InlineData("neutron-stars-tour.csv", 10)]
    public void SampleTours_LoadCleanly(string file, int rows)
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "tours"))) dir = Path.GetDirectoryName(dir)!;
        var r = TourList.Load(Path.Combine(dir, "tours", file), Stars);
        Assert.Empty(r.Problems);
        Assert.Equal(rows, r.Planets.Count);
        foreach (var p in r.Planets)
        {
            var config = p.ToConfig(Stars, 0, 0)!;
            Assert.NotNull(AlienSky.Build(config.Planet, Stars).NeutronStar);
        }
    }
}

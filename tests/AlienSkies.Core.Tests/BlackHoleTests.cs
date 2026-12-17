using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;
using Xunit;

namespace AlienSkies.Core.Tests;

public class BlackHoleTests
{
    private static ImaginaryPlanet Invented(string name, double ra, double dec, double ly, string type)
    {
        Assert.True(SpectralType.TryEstimate(type, out double absV, out double bv));
        var star = new Star("invented:" + name, name, Equatorial.ToCartesian(ra, dec, ly / Units.LightYearsPerParsec), absV, bv);
        return new ImaginaryPlanet { HostStar = name }.WithInventedStar(star);
    }

    [Fact]
    public void InventedStar_IsRecognisedByNameOrPosition()
    {
        var byName = Invented("V616 Monocerotis", 95.6855, -0.3458, 3457, "K4V").ToSystem([])!;
        Assert.Equal("V616 Mon", BlackHoles.For(byName)?.Name);
        var byPosition = Invented("Nameless", 262.1711, -0.5809, 1565, "G2V").ToSystem([])!;
        Assert.Equal("Gaia BH1", BlackHoles.For(byPosition)?.Name);
        var elsewhere = Invented("Elsewhere", 10, 10, 100, "G2V").ToSystem([])!;
        Assert.Null(BlackHoles.For(elsewhere));
    }

    [Fact]
    public void Planet_OrbitsStarAndHoleTogether_OutsideThePair()
    {
        var config = Invented("Gaia BH1", 262.1711, -0.5809, 1565, "G2V").ToConfig([], 30, 0)!;
        var bh = BlackHoles.For(config.Planet)!;
        // Holman & Wiegert: about 3.6 binary separations for e = 0.45, plus the margin.
        Assert.InRange(config.SemiMajorAxisAu, 5.5, 7);
        Assert.Equal(PlanetConfig.KeplerPeriodDays(config.SemiMajorAxisAu, bh.TotalMassSolar), config.OrbitalPeriodDays, 6);
    }

    [Fact]
    public void Sky_HasOneSun_AndTheHoleOppositeTheStar()
    {
        var config = Invented("Gaia BH1", 262.1711, -0.5809, 1565, "G2V").ToConfig([], 30, 0)!;
        var sky = AlienSky.Build(config.Planet, []);
        Assert.NotNull(sky.BlackHole);
        Assert.Empty(sky.Companions);
        double t = 1234;
        var star = sky.HostOffsetAu(t);
        var hole = sky.BlackHoleFromPlanet(Vector3d.Zero, t)!.Value;
        var holeOffset = hole.Direction * hole.DistanceAu;
        // The barycentre stays put: M_star r_star + M_bh r_bh = 0, and the two are the orbit's separation apart.
        var bh = sky.BlackHole!;
        Assert.True((star * bh.Star.MassSolar + holeOffset * bh.MassSolar).Length < 1e-9);
        double sep = (holeOffset - star).Length;
        Assert.InRange(sep, bh.Orbit.PeriastronAu - 1e-9, bh.Orbit.ApastronAu + 1e-9);
        Assert.Single(sky.SunsFromPlanet(new Vector3d(6, 0, 0), t));
    }

    [Fact]
    public void Sizes_AreSensible()
    {
        var cyg = BlackHoles.Known.Single(b => b.Name == "Cygnus X-1");
        Assert.InRange(cyg.SchwarzschildRadiusAu * 149_597_870.7, 60, 65); // 2GM/c² ≈ 62.6 km for 21.2 M☉
        Assert.True(cyg.DiskRadiusAu > 0 && cyg.DiskRadiusAu < cyg.Orbit.SemiMajorAxisAu);
        Assert.Equal(0, BlackHoles.Known.Single(b => b.Name == "Gaia BH3").DiskRadiusAu);
        foreach (var b in BlackHoles.Known)
            Assert.True(b.StableOrbitAu > b.Orbit.ApastronAu, b.Name);
    }
}

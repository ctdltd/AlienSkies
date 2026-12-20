using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Tests;

public class SolGuideTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();
    private static readonly IReadOnlyList<(string Constellation, string FromId, string ToId)> Lines =
        CatalogLoader.LoadConstellationLines();

    private static AlienSky SkyFrom(string planet) =>
        AlienSky.Build(CatalogLoader.LoadExoplanets().Single(p => p.PlanetName == planet), Stars);

    [Fact]
    public void FromAlphaCentauri_TheSunIsABrightStarInCassiopeia()
    {
        // The textbook fact: seen from α Cen, our Sun is a 0.5 mag star in Cassiopeia, near ε Cas.
        var sky = SkyFrom("Proxima Cen b");
        var byId = sky.Stars.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        var sol = byId[AlienSky.SolId];
        Assert.Equal("Cassiopeia", SolGuide.NearestFigure(sol.Direction, Lines, byId));
        Assert.InRange(sol.ApparentMagnitude, 0.2, 0.8);
        Assert.InRange(SolGuide.BrightnessRank(sky.Stars, sol), 2, 20);
    }

    [Fact]
    public void FarAway_TheSunIsTooFaintToSee()
    {
        var sky = SkyFrom("TRAPPIST-1 e"); // 12 pc: Sun about mag 5.2, still just visible
        var sol = sky.Stars.Single(s => s.IsSol);
        Assert.InRange(sol.ApparentMagnitude, 4.5, 6);
        Assert.True(SolGuide.BrightnessRank(sky.Stars, sol) > 100);
    }

    [Fact]
    public void ArcDistance_MeasuresToTheSegmentNotTheWholeGreatCircle()
    {
        var a = Vector3d.UnitX;
        var b = new Vector3d(0, 1, 0);
        // Over the middle of the arc, 10° up: 10°.
        var mid = new Vector3d(System.Math.Cos(10 * Units.Deg) * System.Math.Sqrt(0.5), System.Math.Cos(10 * Units.Deg) * System.Math.Sqrt(0.5), System.Math.Sin(10 * Units.Deg));
        Assert.Equal(10, SolGuide.ArcDistance(mid, a, b) / Units.Deg, 6);
        // Beyond the end of the arc, on its great circle: the distance to the end point, not 0.
        var past = new Vector3d(System.Math.Cos(-20 * Units.Deg), System.Math.Sin(-20 * Units.Deg), 0);
        Assert.Equal(20, SolGuide.ArcDistance(past, a, b) / Units.Deg, 6);
    }

    [Theory]
    [InlineData(1, "1st")] [InlineData(2, "2nd")] [InlineData(3, "3rd")] [InlineData(4, "4th")]
    [InlineData(11, "11th")] [InlineData(12, "12th")] [InlineData(13, "13th")] [InlineData(21, "21st")]
    [InlineData(112, "112th")] [InlineData(1001, "1,001st")]
    public void Ordinal_UsesEnglishSuffixes(int n, string expected) => Assert.Equal(expected, SolGuide.Ordinal(n));
}

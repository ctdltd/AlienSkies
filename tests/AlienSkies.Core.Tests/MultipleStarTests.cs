using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Tests;

public class MultipleStarTests
{
    // Hipparcos positions and distances, enough to stand the systems up without the full catalog.
    private static Star At(string id, string? name, double ra, double dec, double plxMas, double absV, double bv) =>
        new(id, name, Equatorial.ToCartesian(ra, dec, 1000 / plxMas), absV, bv);

    private static readonly Star Eri40A = At("19849", null, 63.823492, -7.644558, 200.62, 5.94, 0.82);
    private static readonly Star Oph36AB = At("84405", null, 258.838697, -26.600049, 168.54, 5.46, 0.855);
    private static readonly Star Oph36C = At("84478", null, 259.056981, -26.543416, 167.49, 7.45, 1.144);
    private static readonly Star Gj667AB = At("84709", null, 259.7451, -34.9968, 146.29, 6.74, 1.082);
    private static readonly Star Sirius = At("32349", "Sirius", 101.288541, -16.713143, 379.21, 1.45, 0.009);

    private static readonly Star[] Catalog = [Eri40A, Oph36AB, Oph36C, Gj667AB, Sirius];

    private static AlienSky Sky(Star host) => AlienSky.Build(ExoplanetSystem.Imaginary(host), Catalog);

    [Fact]
    public void FortyEridaniA_HasTheWhiteDwarfAndRedDwarfAsSuns()
    {
        var sky = Sky(Eri40A);
        Assert.Equal(["40 Eridani B", "40 Eridani C"], sky.Companions.Select(c => c.Name));
        var b = sky.Companions[0];
        Assert.InRange(b.SeparationAu(0), 400, 430);       // 83.4″ at 4.98 pc
        Assert.Equal(0.014, b.RadiusSolar);                  // a white dwarf, not a main-sequence star
        Assert.InRange(b.ApparentMagnitude(b.SeparationAu(0)), -8, -7);
        Assert.InRange((sky.Companions[0].OffsetAu(0) - sky.Companions[1].OffsetAu(0)).Length, 20, 50); // B and C ~35 AU apart

        var suns = sky.SunsFromPlanet(new Vector3d(1, 0, 0), 0);
        Assert.Equal(3, suns.Count);
        Assert.Contains(sky.Stars, s => s.Name == "Sirius");
    }

    [Fact]
    public void ThirtySixOphiuchiA_SplitsTheBlendedPair_AndLinksTheFarThirdStar()
    {
        var sky = Sky(Oph36AB);
        Assert.Equal(6.21, sky.Planet.HostAbsoluteV, 2);   // A alone, not the catalog's A+B light
        Assert.Equal(["36 Ophiuchi B", "36 Ophiuchi C"], sky.Companions.Select(c => c.Name));
        Assert.InRange(sky.Companions[0].SeparationAu(0), 25, 35);
        Assert.InRange(sky.Companions[1].SeparationAu(0), 3500, 5000); // C, where the catalog puts it on the sky
        Assert.DoesNotContain(sky.Stars, s => s.Id == "84478");        // drawn once, as a sun
        Assert.Contains("84478", sky.HiddenCatalogIds);
    }

    [Fact]
    public void ThirtySixOphiuchiC_SeesBothOfThePair()
    {
        var sky = Sky(Oph36C);
        Assert.Equal(["36 Ophiuchi A", "36 Ophiuchi B"], sky.Companions.Select(c => c.Name));
        double a = sky.Companions[0].SeparationAu(AlienSky.CatalogEpochDays), b = sky.Companions[1].SeparationAu(AlienSky.CatalogEpochDays);
        Assert.InRange(System.Math.Abs(a - b), 0, 35);
        Assert.DoesNotContain(sky.Stars, s => s.Id == "84405");
    }

    [Fact]
    public void InventedGj667C_GetsItsTwoOrangeSuns_AndHidesTheBlendedCatalogEntry()
    {
        var c = new Star("invented:GJ 667 C", "GJ 667 C", Equatorial.ToCartesian(259.7511, -34.9978, 7.24), 11.05, 1.57);
        var sky = AlienSky.Build(ExoplanetSystem.Imaginary(c), Catalog);
        Assert.Equal(["GJ 667 A", "GJ 667 B"], sky.Companions.Select(s => s.Name));
        Assert.InRange(sky.Companions[0].SeparationAu(0), 200, 260);
        Assert.DoesNotContain(sky.Stars, s => s.Id == "84709");
        Assert.All(sky.Companions, s => Assert.InRange(s.ApparentMagnitude(s.SeparationAu(0)), -14, -11));
    }

    [Fact]
    public void StarsWithoutAnEntry_AreUnchanged()
    {
        var sky = Sky(Sirius);
        Assert.Empty(sky.Companions);
        Assert.Empty(sky.HiddenCatalogIds);
    }
}

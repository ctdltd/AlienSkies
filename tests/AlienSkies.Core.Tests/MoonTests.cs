using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Tests;

public class MoonTests
{
    private static readonly IReadOnlyList<Star> Stars = CatalogLoader.LoadStars();
    private static readonly IReadOnlyList<ExoplanetSystem> Planets = CatalogLoader.LoadExoplanets();

    private static PlanetConfig? Find(string name) =>
        Planets.FirstOrDefault(p => p.PlanetName.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } p
            ? PlanetConfig.FromCatalog(p) : null;

    private static PlanetConfig MoonOf(string planet, double lat = 0, double lon = 0, double distance = 0, double tilt = 0) =>
        new ImaginaryPlanet { MoonOf = planet, Name = "Pandora", MoonDistancePlanetRadii = distance, MoonInclinationDeg = tilt }
            .ToConfig(Stars, lat, lon, Find) ?? throw new Xunit.Sdk.XunitException($"no moon config for {planet}");

    [Theory]
    [InlineData(1.0, 0.8, 1.2)]       // Earth
    [InlineData(3.88, 13, 22)]        // Neptune, 17 M⊕
    [InlineData(11.2, 300, 330)]      // Jupiter
    public void MassFromRadius_MatchesSolarSystem(double radiusEarth, double min, double max) =>
        Assert.InRange(MoonDefinition.EstimateMassEarth(radiusEarth), min, max);

    [Fact]
    public void MassFromRadius_RisesSteadily()
    {
        double previous = 0;
        for (double r = 0.3; r < 15; r += 0.1)
        {
            double m = MoonDefinition.EstimateMassEarth(r);
            Assert.True(m >= previous, $"mass fell at {r:0.0} R⊕");
            previous = m;
        }
    }

    [Fact]
    public void MoonPeriod_OfOurMoonAroundEarth()
    {
        // 384,400 km round one Earth mass: 27.3 days.
        Assert.InRange(MoonDefinition.PeriodFor(384_400 / MoonDefinition.KmPerAu, 1.0), 27.0, 27.8);
    }

    [Fact]
    public void CandidateExomoons_MatchTheirPapers()
    {
        var k1708 = Assert.Single(KnownMoons.Of("Kepler-1708 b"));
        Assert.True(k1708.Candidate);
        Assert.InRange(k1708.DistanceParentRadii, 11.6, 11.8);
        Assert.InRange(k1708.PeriodDays, 2.8, 7.7); // 4.6 (+3.1/−1.8) d in Kipping et al. 2022
        var k1625 = Assert.Single(KnownMoons.Of("kepler-1625 b"));
        Assert.InRange(k1625.RadiusEarth, 3.5, 4.5); // about Neptune's size
        Assert.Same(k1625, KnownMoons.Named("Kepler-1625 b I"));
        Assert.Empty(KnownMoons.Of("eps Eri b"));
    }

    [Fact]
    public void ImaginaryMoon_NeedsItsPlanet()
    {
        var moon = new ImaginaryPlanet { MoonOf = "eps Eri b" };
        Assert.True(moon.IsMoon);
        Assert.Equal("eps Eri b moon (imaginary)", moon.DisplayName);
        Assert.Null(moon.ToConfig(Stars, 0, 0));                                  // nothing to look the planet up with
        Assert.Null(new ImaginaryPlanet { MoonOf = "No Such b" }.ToConfig(Stars, 0, 0, Find));
        Assert.Contains("moon of eps Eri b", PlanetLabels.For(moon));
    }

    [Fact]
    public void ImaginaryMoon_DefaultsToGanymedesDistance()
    {
        var c = MoonOf("eps Eri b");
        var moon = c.MoonOf!;
        Assert.Equal("eps Eri b", moon.ParentName);
        Assert.Equal(15, moon.DistanceParentRadii, 6);
        Assert.True(c.TidallyLocked);
        Assert.Equal(0, c.ObliquityDeg);
        Assert.Equal(Find("eps Eri b")!.SemiMajorAxisAu, c.SemiMajorAxisAu); // the planet's orbit round the star
    }

    [Fact]
    public void HotJupitersMoon_IsPulledIn_ButNotInsideTheRocheLimit()
    {
        // A hot Jupiter's Hill sphere is tiny, so the default moon sits much closer than 15 radii, and no closer than 3.
        var epsEri = Find("eps Eri b")!;
        var hot = new PlanetConfig { Planet = epsEri.Planet, SemiMajorAxisAu = 0.03, OrbitalPeriodDays = 2.5 };
        var c = new ImaginaryPlanet { MoonOf = "eps Eri b" }.ToConfig(Stars, 0, 0, _ => hot)!;
        Assert.Equal(3, c.MoonOf!.DistanceParentRadii, 6);
    }

    [Fact]
    public void Viewer_CirclesThePlanet()
    {
        var c = MoonOf("eps Eri b");
        var frame = new PlanetFrame(c);
        foreach (double t in new[] { 0.0, 1.3, 5.7 })
        {
            double fromParent = (frame.PlanetOffsetAu(t) - frame.ParentOffsetAu(t)).Length;
            Assert.Equal(c.MoonOf!.DistanceAu, fromParent, 12);
        }
    }

    [Fact]
    public void LockedMoon_KeepsItsPlanetStillInTheSky()
    {
        // Longitude 0 on a locked moon faces the planet: it stays overhead all orbit long.
        var c = MoonOf("eps Eri b", lat: 0, lon: 0);
        var frame = new PlanetFrame(c);
        for (double t = 0; t < 2 * c.MoonOf!.PeriodDays; t += 0.7)
        {
            var toParent = (frame.ParentOffsetAu(t) - frame.PlanetOffsetAu(t)).Normalized();
            var (alt, _) = frame.Horizon(t).ToHorizontal(toParent);
            Assert.InRange(alt / Units.Deg, 89.9, 90.0);
        }
    }

    [Fact]
    public void LockedMoon_StillHasDayAndNight()
    {
        var c = MoonOf("eps Eri b", lat: 0, lon: 90);
        var frame = new PlanetFrame(c);
        double highest = -90, lowest = 90;
        for (double t = 0; t < c.MoonOf!.PeriodDays; t += c.MoonOf.PeriodDays / 50)
        {
            var (alt, _) = frame.Horizon(t).ToHorizontal(frame.HostStarFromPlanet(t).Direction);
            highest = System.Math.Max(highest, alt / Units.Deg);
            lowest = System.Math.Min(lowest, alt / Units.Deg);
        }
        Assert.True(highest > 80 && lowest < -80, $"sun ranged {lowest:0} to {highest:0}°");
    }

    [Fact]
    public void TiltedMoon_OrbitsAtThatAngleToThePlanetsOrbit()
    {
        var c = MoonOf("eps Eri b", tilt: 30);
        var frame = new PlanetFrame(c);
        var (_, _, normal) = c.MoonOf!.Basis(frame);
        Assert.Equal(30, System.Math.Acos(Vector3d.Dot(normal, frame.OrbitNormal)) / Units.Deg, 6);
    }

    [Fact]
    public void CoplanarMoon_SeesItsPlanetEclipseTheSun()
    {
        // In the planet's orbit plane, the planet hides the sun once every moon orbit.
        var c = MoonOf("eps Eri b");
        var frame = new PlanetFrame(c);
        var moon = c.MoonOf!;
        double parentRadiusAu = moon.ParentRadiusEarth * SiblingPlanet.EarthRadiusAu;
        bool eclipsed = false;
        for (double t = 0; t < moon.PeriodDays; t += moon.PeriodDays / 2000)
        {
            var viewer = frame.PlanetOffsetAu(t);
            var toSun = (-viewer).Normalized();
            var toParent = frame.ParentOffsetAu(t) - viewer;
            double sep = System.Math.Acos(System.Math.Clamp(Vector3d.Dot(toSun, toParent.Normalized()), -1, 1));
            if (sep < System.Math.Asin(parentRadiusAu / toParent.Length)) eclipsed = true;
        }
        Assert.True(eclipsed);
    }

    [Fact]
    public void MoonsPlanet_IsNotASibling()
    {
        var c = MoonOf("Kepler-16 b");
        var candidates = Planets.Select(p => PlanetConfig.FromCatalog(p)).Append(c);
        Assert.DoesNotContain(SiblingPlanet.FindSiblings(c, candidates), s => s.Name == "Kepler-16 b");
        // And a moon isn't a sibling of the planets round the star either.
        Assert.DoesNotContain(SiblingPlanet.FindSiblings(Find("Kepler-16 b")!, candidates), s => s.Name == "Pandora");
    }

    [Fact]
    public void ObserveBody_GivesTheParentsSize()
    {
        var c = MoonOf("eps Eri b");
        var frame = new PlanetFrame(c);
        var moon = c.MoonOf!;
        var view = SiblingPlanet.ObserveBody(frame.ParentOffsetAu(0), frame.PlanetOffsetAu(0),
            moon.ParentRadiusEarth * SiblingPlanet.EarthRadiusAu, moon.ParentAlbedo, -20);
        // 15 radii out the planet is asin(1/15) = 3.8° in radius.
        Assert.InRange(view.AngularRadius / Units.Deg, 3.7, 3.9);
    }

    [Fact]
    public void TourList_ReadsMoonRows_WithoutAStar()
    {
        var r = TourList.Parse(new StringReader("star,planet,moon_of,moon_distance,moon_tilt,radius\n,Pandora,eps Eri b,20,5,0.8\n"), Stars);
        Assert.Empty(r.Problems);
        var p = Assert.Single(r.Planets);
        Assert.Equal(("eps Eri b", 20.0, 5.0, 0.8), (p.MoonOf, p.MoonDistancePlanetRadii, p.MoonInclinationDeg, p.RadiusEarth));
        var c = p.ToConfig(Stars, 0, 0, Find)!;
        Assert.Equal(20, c.MoonOf!.DistanceParentRadii, 6);
        Assert.Equal(0.8, c.Planet.PlanetRadiusEarth);
    }
}

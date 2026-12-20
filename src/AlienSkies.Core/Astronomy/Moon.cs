using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A moon circling a planet: a candidate exomoon (<see cref="KnownMoons"/>) or one of the user's imaginary moons.
/// Its orbit is a circle tilted <see cref="InclinationDeg"/> from the planet's own orbital plane, about the planet's
/// ascending node, and it goes round the same way the planet goes round its star, as almost every big moon does.
/// </summary>
/// <param name="Name">The moon's name, e.g. "Kepler-1708 b I".</param>
/// <param name="ParentName">The planet it circles.</param>
/// <param name="ParentRadiusEarth">The planet's radius, which sets how big it looks from the moon.</param>
/// <param name="RadiusEarth">The moon's own radius.</param>
/// <param name="DistanceAu">Orbital radius around the planet.</param>
/// <param name="PeriodDays">Orbital period around the planet.</param>
/// <param name="Candidate">A suspected moon that hasn't been confirmed (all real exomoons so far).</param>
public sealed record MoonDefinition(
    string Name, string ParentName, double ParentRadiusEarth, double RadiusEarth,
    double DistanceAu, double PeriodDays, double InclinationDeg = 0, bool Candidate = false)
{
    public const double EarthRadiusKm = 6_371.0;
    public const double KmPerAu = 149_597_870.7;
    public const double JupiterMassEarth = 317.83;

    /// <summary>Geometric albedo: 0.3 for rocky moons, 0.5 for big icy or gassy ones.</summary>
    public double GeometricAlbedo => RadiusEarth > 3 ? 0.5 : 0.3;

    public double ParentAlbedo => ParentRadiusEarth > 3 ? 0.5 : 0.3;

    /// <summary>Distance from the planet's centre in planet radii.</summary>
    public double DistanceParentRadii => DistanceAu * KmPerAu / (ParentRadiusEarth * EarthRadiusKm);

    /// <summary>Like sibling planets, each moon starts at a fixed, name-derived point of its orbit.</summary>
    public double PhaseOffsetDays => SiblingPlanet.StablePhase(Name) * PeriodDays;

    /// <summary>The moon's angle round its orbit at <paramref name="tDays"/>, radians from the ascending node.</summary>
    public double OrbitAngle(double tDays) => 2 * System.Math.PI * (tDays + PhaseOffsetDays) / PeriodDays;

    /// <summary>The moon's orbit basis: its node line, the in-plane axis 90° ahead, and its orbit normal.</summary>
    public (Vector3d Node, Vector3d InPlane, Vector3d Normal) Basis(PlanetFrame parentFrame)
    {
        double i = InclinationDeg * Units.Deg;
        var node = parentFrame.OrbitNode;
        var inPlane = parentFrame.OrbitInPlane * System.Math.Cos(i) + parentFrame.OrbitNormal * System.Math.Sin(i);
        var normal = parentFrame.OrbitNormal * System.Math.Cos(i) - parentFrame.OrbitInPlane * System.Math.Sin(i);
        return (node, inPlane, normal);
    }

    /// <summary>Position relative to the planet's centre, AU, in the same ICRS-aligned axes as everything else.</summary>
    public Vector3d OffsetAu(double tDays, PlanetFrame parentFrame)
    {
        var (node, inPlane, _) = Basis(parentFrame);
        double theta = OrbitAngle(tDays);
        return (node * System.Math.Cos(theta) + inPlane * System.Math.Sin(theta)) * DistanceAu;
    }

    /// <summary>Orbital period of a small moon at <paramref name="distanceAu"/> round a planet of the given mass.</summary>
    public static double PeriodFor(double distanceAu, double parentMassEarth) =>
        PlanetConfig.KeplerPeriodDays(distanceAu, parentMassEarth / Units.EarthMassesPerSolarMass);

    /// <summary>
    /// Hill radius: how far out the planet's gravity beats the star's. Moons stay for good only well inside it
    /// (prograde moons out to about half of it).
    /// </summary>
    public static double HillRadiusAu(double planetSemiMajorAxisAu, double planetEccentricity, double parentMassEarth, double starMassSolar) =>
        planetSemiMajorAxisAu * (1 - planetEccentricity) *
        System.Math.Cbrt(parentMassEarth / Units.EarthMassesPerSolarMass / (3 * System.Math.Max(starMassSolar, 0.01)));

    /// <summary>
    /// A rough planet mass from its radius, since the catalog carries no masses: rocky worlds follow
    /// M ∝ R^3.7, Neptunes M ≈ 2.7 R^1.3 (Neptune: 3.9 R⊕, 17 M⊕), and anything Saturn-sized or larger is called a
    /// Jupiter mass, because giants from 0.3 to 10 Jupiter masses are all about Jupiter's size.
    /// </summary>
    public static double EstimateMassEarth(double radiusEarth)
    {
        double r = System.Math.Max(radiusEarth, 0.05);
        if (r <= 1.5) return System.Math.Pow(r, 3.7);
        double neptunian(double x) => 2.7 * System.Math.Pow(x, 1.3);
        if (r <= 8) return System.Math.Max(neptunian(r), System.Math.Pow(1.5, 3.7));
        if (r >= 10) return JupiterMassEarth;
        // Blend from the Neptune line at 8 R⊕ to a Jupiter mass at 10 R⊕, in log mass.
        double f = (r - 8) / 2;
        return System.Math.Exp(System.Math.Log(neptunian(8)) * (1 - f) + System.Math.Log(JupiterMassEarth) * f);
    }

    /// <summary>
    /// Where an imaginary moon goes when its distance is left at 0: 15 planet radii, Ganymede's distance from Jupiter,
    /// pulled in to a third of the Hill radius where the star would strip it away (moons of hot Jupiters), but never
    /// closer than 3 planet radii, inside which tides would tear it apart.
    /// </summary>
    public static double DefaultDistanceAu(double parentRadiusEarth, double hillRadiusAu)
    {
        double rp = parentRadiusEarth * EarthRadiusKm / KmPerAu;
        return System.Math.Max(3 * rp, System.Math.Min(15 * rp, hillRadiusAu / 3));
    }
}

/// <summary>
/// The candidate exomoons: none confirmed yet, but these two are the best cases, both spotted in Kepler transits.
/// Keyed by their planets' archive names, so a planet's moons show in its sky, and each moon can be stood on too.
/// </summary>
public static class KnownMoons
{
    private static MoonDefinition Make(string name, string parent, double parentRadiusEarth, double parentMassEarth,
                                       double radiusEarth, double distanceParentRadii, double inclinationDeg)
    {
        double au = distanceParentRadii * parentRadiusEarth * MoonDefinition.EarthRadiusKm / MoonDefinition.KmPerAu;
        return new MoonDefinition(name, parent, parentRadiusEarth, radiusEarth, au,
                                  MoonDefinition.PeriodFor(au, parentMassEarth), inclinationDeg, Candidate: true);
    }

    /// <summary>
    /// Kepler-1625 b I: Teachey &amp; Kipping (2018), a Neptune-sized moon about 40 radii out from a Jupiter-sized planet
    /// of a few Jupiter masses, on a tilted orbit. Kepler-1708 b I: Kipping et al. (2022, Nature Astronomy), 2.6 Earth
    /// radii, 11.7 planet radii out, 9° tilt, round a 10 Earth-radius giant (mass under 4.6 Jupiters; one is assumed).
    /// The planets' radii are the papers' fits, which differ from the archive's for Kepler-1625 b.
    /// </summary>
    public static readonly IReadOnlyList<MoonDefinition> All =
    [
        Make("Kepler-1625 b I", "Kepler-1625 b", 11.4, 4 * MoonDefinition.JupiterMassEarth, 4.0, 40, 42),
        Make("Kepler-1708 b I", "Kepler-1708 b", 9.96, MoonDefinition.JupiterMassEarth, 2.61, 11.7, 9),
    ];

    public static IEnumerable<MoonDefinition> Of(string planetName) =>
        All.Where(m => m.ParentName.Equals(planetName?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static MoonDefinition? Named(string? name) =>
        All.FirstOrDefault(m => m.Name.Equals(name?.Trim(), StringComparison.OrdinalIgnoreCase));
}

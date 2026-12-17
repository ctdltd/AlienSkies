using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A star in orbit with a stellar-mass black hole. A planet "orbiting the black hole" circles the pair's centre of
/// mass, like a circumbinary planet around Kepler-16: the star is its sun and the black hole a dark second body that
/// bends the light of everything behind it.
/// </summary>
/// <param name="Name">Name used in the sky and the overlay.</param>
/// <param name="Aliases">Other names a tour list or settings may use for the star.</param>
/// <param name="RaDeg">Position on Earth's sky, used to recognise an invented star of the same system.</param>
/// <param name="Star">The visible star (light fraction 1: the black hole adds no light of its own).</param>
/// <param name="MassSolar">The black hole's mass.</param>
/// <param name="Orbit">The black hole's orbit around the star (relative orbit, secondary = black hole).</param>
/// <param name="DiskGlow">How bright its accretion disk looks: 0 for a dormant black hole (no disk), 1 for a bright
/// persistent X-ray binary such as Cygnus X-1.</param>
public sealed record BlackHoleBinary(
    string Name, string[] Aliases, double RaDeg, double DecDeg, BinaryMember Star, double MassSolar, BinaryOrbit Orbit,
    double DiskGlow)
{
    /// <summary>GM/c² for one solar mass, in AU (1.4766 km).</summary>
    public const double GravitationalRadiusAuPerSolarMass = 1.476_625 / 149_597_870.7;

    public double TotalMassSolar => Star.MassSolar + MassSolar;

    /// <summary>The event horizon's radius, 2GM/c², in AU (about 3 km per solar mass).</summary>
    public double SchwarzschildRadiusAu => 2 * GravitationalRadiusAuPerSolarMass * MassSolar;

    /// <summary>
    /// The black hole's own Roche lobe (Eggleton 1983), the most room an accretion disk could have. Real disks fill
    /// about 70% of it.
    /// </summary>
    public double RocheLobeAu
    {
        get
        {
            double q = System.Math.Cbrt(MassSolar / Star.MassSolar);
            return Orbit.SemiMajorAxisAu * 0.49 * q * q / (0.6 * q * q + System.Math.Log(1 + q));
        }
    }

    /// <summary>Outer edge of the accretion disk in AU (0 when there is none).</summary>
    public double DiskRadiusAu => DiskGlow > 0 ? 0.7 * RocheLobeAu : 0;

    /// <summary>
    /// The closest a planet can circle the pair and stay put: Holman &amp; Wiegert (1999)'s critical radius for
    /// circumbinary orbits, with 20% to spare. Gaia BH1's is about 6 AU; Gaia BH3's, on a 16 AU orbit with e = 0.73,
    /// over 90 AU.
    /// </summary>
    public double StableOrbitAu
    {
        get
        {
            double e = Orbit.Eccentricity;
            double mu = System.Math.Min(Star.MassSolar, MassSolar) / TotalMassSolar;
            double ratio = 1.60 + 5.10 * e - 2.22 * e * e + 4.12 * mu - 4.27 * e * mu - 5.09 * mu * mu + 4.61 * e * e * mu * mu;
            return 1.2 * ratio * Orbit.SemiMajorAxisAu;
        }
    }

    /// <summary>The pair as a circumbinary host, with the star called <paramref name="hostName"/> as the planet's system names it.</summary>
    public CircumbinaryHost AsPair(string hostName) =>
        new(Name, Star with { Name = hostName }, new BinaryMember($"{Name} black hole", MassSolar, 0, 0, 0), Orbit) { BlackHole = this };

    /// <summary>True when <paramref name="system"/>'s host is this star: by name, or by position (within 0.1°).</summary>
    public bool Matches(ExoplanetSystem system)
    {
        string host = Normalize(system.HostName);
        if (host == Normalize(Name) || Aliases.Any(a => Normalize(a) == host)) return true;
        var a = Equatorial.ToCartesian(RaDeg, DecDeg, 1);
        var b = Equatorial.ToCartesian(system.RaDeg, system.DecDeg, 1);
        return Vector3d.Dot(a, b) > System.Math.Cos(0.1 * Units.Deg);
    }

    private static string Normalize(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>Semi-major axis from Kepler's third law, for pairs whose papers give only the period and masses.</summary>
    internal static double KeplerAu(double periodDays, double totalMassSolar) =>
        System.Math.Cbrt(totalMassSolar * System.Math.Pow(periodDays / BinaryOrbit.DaysPerJulianYear, 2));
}

/// <summary>
/// Known stellar-mass black holes with a visible companion star. Orbits are measured; where a paper gives the
/// luminous star's argument of periastron, the black hole's is half a turn round. Ascending nodes that nobody has
/// measured are 0, and periastron times that don't matter (circular orbits) are 0.
/// </summary>
public static class BlackHoles
{
    private static BinaryOrbit Circle(double periodDays, double totalMass, double inclinationDeg, double node = 0) =>
        new(periodDays, BlackHoleBinary.KeplerAu(periodDays, totalMass), 0, inclinationDeg, node, 0, 0);

    private static readonly BlackHoleBinary[] All =
    [
        // El-Badry et al. 2023a: a Sun-like star on a 186-day orbit, the nearest known black hole (480 pc). Dormant.
        new("Gaia BH1", ["Gaia DR3 4373465352415301632"], 262.17121, -0.58109,
            new BinaryMember("Gaia BH1", 0.93, 0.99, 1, 0.62), 9.62,
            new BinaryOrbit(185.59, 1.40, 0.451, 126.6, 97.8, 12.8 + 180, PeriapsisDays: 2457387.9 - 2451545.0), 0),
        // El-Badry et al. 2023b: a red giant on a 3.5-year orbit. Dormant.
        new("Gaia BH2", ["Gaia DR3 5870569352746779008"], 207.5698, -59.2390,
            new BinaryMember("Gaia BH2", 1.07, 7.77, 1, 1.15), 8.94,
            new BinaryOrbit(1276.7, 4.96, 0.5176, 34.87, 266.9, 130.9 + 180, PeriapsisDays: 2457438.3 - 2451545.0), 0),
        // Gaia Collaboration (Panuzzo et al.) 2024: the most massive stellar black hole known in the Galaxy, with an
        // old metal-poor giant on an 11.6-year, very eccentric orbit. Dormant.
        new("Gaia BH3", ["Gaia DR3 4318465066420528000"], 294.8278, 14.9311,
            new BinaryMember("Gaia BH3", 0.76, 4.936, 1, 0.85), 32.70,
            new BinaryOrbit(4253.1, 16.55, 0.7291, 110.58, 136.21, 77.79 + 180, PeriapsisDays: 2458177.0 - 2451545.0), 0),
        // Miller-Jones et al. 2021: an O9.7 supergiant feeding a 21 M☉ black hole through its wind; the first black
        // hole ever identified (1972) and a bright persistent X-ray source.
        new("Cygnus X-1", ["Cyg X-1", "HD 226868", "HIP 98298", "V1357 Cyg"], 299.59032, 35.20161,
            new BinaryMember("Cygnus X-1", 40.6, 22.3, 1, -0.30), 21.2,
            new BinaryOrbit(5.599829, 0.244, 0.0189, 27.51, 64, 126.6, 0), 1.0),
        // Cantrell et al. 2010: the nearest X-ray nova (1975 outburst), a K dwarf on a 7.75-hour orbit. Quiet disk.
        new("V616 Mon", ["V616 Monocerotis", "A0620-00", "A 0620-00", "Nova Mon 1975"], 95.6856, -0.3457,
            new BinaryMember("V616 Mon", 0.40, 0.68, 1, 1.15), 6.61, Circle(0.32301405, 7.01, 51.0), 0.35),
        // Khargharia et al. 2013: a K dwarf on a 4.1-hour orbit, high above the galactic plane. Quiet disk.
        new("XTE J1118+480", ["KV UMa"], 169.5450, 48.0369,
            new BinaryMember("XTE J1118+480", 0.18, 0.34, 1, 1.35), 7.46, Circle(0.16993404, 7.64, 73.5), 0.35),
        // Khargharia et al. 2010: a K giant around a 9 M☉ black hole; outbursts in 1938, 1989 and 2015.
        new("V404 Cygni", ["V404 Cyg", "GS 2023+338"], 306.0159, 33.8672,
            new BinaryMember("V404 Cygni", 0.54, 6.0, 1, 1.20), 9.0, Circle(6.4714, 9.54, 67), 0.5),
        // Beer & Podsiadlowski 2002: an F subgiant and a 5.4 M☉ black hole, the source of superluminal jets in 1994.
        new("GRO J1655-40", ["V1033 Sco", "Nova Sco 1994"], 253.5004, -39.8458,
            new BinaryMember("GRO J1655-40", 1.45, 4.85, 1, 0.47), 5.4, Circle(2.62168, 6.85, 70.2), 0.5),
        // Steeghs et al. 2013, Reid et al. 2014: a K giant on a 34-day orbit around a 12 M☉ black hole, in outburst
        // from 1992 to 2018 with superluminal jets.
        new("GRS 1915+105", ["V1487 Aql"], 288.7983, 10.9458,
            new BinaryMember("GRS 1915+105", 0.5, 19, 1, 1.25), 12.4, Circle(33.85, 12.9, 60), 1.0),
    ];

    public static IReadOnlyList<BlackHoleBinary> Known => All;

    /// <summary>The black hole that <paramref name="system"/>'s host star orbits, if it is one of these.</summary>
    public static BlackHoleBinary? For(ExoplanetSystem system) => All.FirstOrDefault(b => b.Matches(system));
}

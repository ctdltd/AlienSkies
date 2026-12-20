namespace AlienSkies.Core.Astronomy;

/// <summary>One star of a close binary, as measured from its eclipses and radial velocities.</summary>
/// <param name="LightFractionV">Share of the pair's combined V-band light. The archive's <c>sy_vmag</c> is for both stars together.</param>
public sealed record BinaryMember(string Name, double MassSolar, double RadiusSolar, double LightFractionV, double ColorBV);

/// <summary>
/// A close binary that a planet orbits as a whole, around the pair's centre of mass (a circumbinary or
/// "P-type" planet, like Kepler-16 b). The planet's orbit in the exoplanet archive is around that barycentre.
/// </summary>
public sealed record CircumbinaryHost(string HostName, BinaryMember Primary, BinaryMember Secondary, BinaryOrbit Orbit)
{
    public double TotalMassSolar => Primary.MassSolar + Secondary.MassSolar;

    /// <summary>Other names the pair goes by, such as its star catalog id ("HIP 23416").</summary>
    public string[] Aliases { get; init; } = [];

    /// <summary>True when <paramref name="name"/> is the pair's name or one of its aliases (case aside).</summary>
    public bool IsCalled(string name) =>
        HostName.Equals(name, StringComparison.OrdinalIgnoreCase) || Aliases.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The closest a planet can circle the pair and stay put.</summary>
    public double StableOrbitAu => Orbit.StableCircumbinaryRadiusAu(Primary.MassSolar, Secondary.MassSolar);

    /// <summary>Set when the secondary is a black hole (<see cref="BlackHoles"/>): it gives no light and is never a sun.</summary>
    public BlackHoleBinary? BlackHole { get; init; }

    /// <summary>Set when the secondary is a neutron star (<see cref="NeutronStars"/>): a tiny, faint point rather than a sun.</summary>
    public NeutronStar? NeutronStar { get; init; }
}

/// <summary>
/// Measured binary orbits the catalogs don't carry. The star catalog has no orbits at all, and the exoplanet
/// archive flags circumbinary planets but doesn't describe the pair they orbit, so both come from here.
/// Unlisted companions get a <see cref="BinaryOrbit.FaceOnCircle"/> stand-in.
/// </summary>
public static class KnownBinaries
{
    /// <summary>Visual orbits keyed by the stars' catalog ids (HIP numbers), primary first.</summary>
    private static readonly (string PrimaryId, string SecondaryId, BinaryOrbit Orbit, double TotalMassSolar)[] Visual =
    [
        // α Cen B around A. Pourbaix & Boyajian 2016 (a = 17.66″, P = 79.91 yr, periastron 1875.66 and again 2035.5),
        // scaled to AU with the catalog parallax of 747.1 mas so the pair sits where the star catalog puts it.
        // Masses 1.105 + 0.937 M☉. Separation runs from 11.2 AU (2035) to 36 AU (1995).
        ("71683", "71681", new BinaryOrbit(
            PeriodDays: 79.91 * BinaryOrbit.DaysPerJulianYear, SemiMajorAxisAu: 17.66 / 0.7471, Eccentricity: 0.524,
            InclinationDeg: 79.32, AscendingNodeDeg: 205.06, ArgumentOfPeriapsisDeg: 232.3,
            PeriapsisDays: BinaryOrbit.DaysSinceJ2000(1875.66)), 2.042),
    ];

    /// <summary>
    /// Circumbinary planet hosts. The ascending nodes on our sky aren't measurable from transits and are set to 0,
    /// the same default the planets get, so each pair is as nearly coplanar with its planet as measured.
    /// Light fractions are main-sequence estimates; both stars' radii and masses are measured.
    /// </summary>
    private static readonly CircumbinaryHost[] Circumbinary =
    [
        // Doyle et al. 2011: the first known circumbinary planet, "Tatooine". An orange K dwarf and a red dwarf, 41 days apart.
        new("Kepler-16",
            new BinaryMember("Kepler-16 A", 0.6897, 0.6489, 0.994, 1.15),
            new BinaryMember("Kepler-16 B", 0.20255, 0.22623, 0.006, 1.6),
            new BinaryOrbit(41.079220, 0.22431, 0.15944, 90.3401, 0, 263.464, PeriapsisDays: 0)),
        // Orosz et al. 2012: a Sun-like star and a red dwarf 7.4 days apart, with planet c in the habitable zone.
        new("Kepler-47",
            new BinaryMember("Kepler-47 A", 1.043, 0.964, 0.996, 0.68),
            new BinaryMember("Kepler-47 B", 0.362, 0.3506, 0.004, 1.5),
            new BinaryOrbit(7.44838, 0.0836, 0.0234, 89.34, 0, 212.3, PeriapsisDays: 0)),
        // Kostov et al. 2020: TESS's first circumbinary planet, found by a summer intern.
        new("TOI-1338",
            new BinaryMember("TOI-1338 A", 1.127, 1.299, 0.9988, 0.55),
            new BinaryMember("TOI-1338 B", 0.3128, 0.3134, 0.0012, 1.55),
            new BinaryOrbit(14.608559, 0.1288, 0.15603, 89.696, 0, 2.08, PeriapsisDays: 0)),

        // ---- long eclipses ----
        // Wide eclipsing pairs whose eclipses last weeks to years, hosts for imaginary planets that circle both stars.
        // Keyed by catalog id as well, so a tour row naming the catalog star picks the pair up with the catalog's light.
        // Light fractions are V-band estimates. Times of periastron are set so the eclipse seen from Earth falls on its
        // observed date; where the argument of periastron isn't measured it is taken as 90° (eclipse at periastron).
        // ε Aurigae: every 27 years the F supergiant is half hidden for nearly two years by a dark, edge-on disk of
        // dust 7.6 AU long and about 1 AU thick round an unseen B star (mid-eclipse mid 2010; next 2036-38).
        // Stefanik et al. 2010, Hoard et al. 2010 (masses 2.2 + 5.9 M☉). The disk is drawn as a dark round disc about as
        // wide as the real one is thick, which hides about half the F star, as the real eclipse does (0.75 mag).
        new("Epsilon Aurigae",
            new BinaryMember("Epsilon Aurigae A", 2.2, 135, 0.9995, 0.54),
            new BinaryMember("Epsilon Aurigae B (in its dust disk)", 5.9, 90, 0.0005, 1.6),
            new BinaryOrbit(9896, 18.117, 0.227, 89, 0, 219.2, PeriapsisDays: 2954.0)) { Aliases = ["HIP 23416", "Almaaz", "eps Aur"] },
        // VV Cephei: one of the largest stars known, a red supergiant some 1000 Sun-widths across, hides its blue
        // companion for well over a year every 20.3 years (2017-19). Wright 1977, Bennett 2010; masses approximate.
        new("VV Cephei",
            new BinaryMember("VV Cephei A", 18, 1050, 0.90, 1.8),
            new BinaryMember("VV Cephei B", 13, 8, 0.10, -0.25),
            new BinaryOrbit(7430.5, 23.41, 0.346, 80, 0, 90, PeriapsisDays: 6684.1)) { Aliases = ["HIP 108317", "VV Cep"] },
        // 31 Cygni: an orange supergiant passes in front of its B companion for about two months every 10.4 years,
        // and the blue star's light shines through the giant's outer atmosphere on the way in and out.
        new("31 Cygni",
            new BinaryMember("31 Cygni A", 6.7, 180, 0.94, 1.4),
            new BinaryMember("31 Cygni B", 4.7, 3.3, 0.06, -0.15),
            new BinaryOrbit(3784.3, 10.696, 0.22, 88, 0, 90, PeriapsisDays: 5186.6)) { Aliases = ["HIP 99675", "omicron1 Cygni", "o1 Cyg"] },
        // ζ Aurigae: the prototype of these giant-and-dwarf eclipses: the B star vanishes behind the orange supergiant
        // for about 38 days every 2.7 years. Griffin 2005, Eaton et al. 2008.
        new("Zeta Aurigae",
            new BinaryMember("Zeta Aurigae A", 5.8, 148, 0.87, 1.5),
            new BinaryMember("Zeta Aurigae B", 4.8, 3.9, 0.13, -0.15),
            new BinaryOrbit(972.16, 4.219, 0.40, 87, 0, 90, PeriapsisDays: 7250.2)) { Aliases = ["HIP 23453", "Saclateni", "zet Aur"] },
        // Algol, the "Demon Star": a dim orange subgiant passes in front of the bright B star for about ten hours every
        // 2.87 days, and the pair's light drops to a third. Baron et al. 2012 (interferometric orbit), Richards 1993 for the
        // light share; primary eclipse JD 2445641.5135 (GCVS). Its third star, Algol C, circles the pair every 1.86 years at
        // 2.7 AU and is left out.
        new("Algol",
            new BinaryMember("Algol A", 3.17, 2.73, 0.93, -0.07),
            new BinaryMember("Algol B", 0.70, 3.48, 0.07, 0.90),
            new BinaryOrbit(2.8673043, 0.0685, 0, 98.7, 0, 270, PeriapsisDays: 2445641.5135 - 2451545)) { Aliases = ["HIP 14576", "Beta Persei", "bet Per"] },
        // γ Persei: a yellow giant and an A star on a very eccentric 14.6-year orbit; the eclipse of November 2019,
        // predicted by Griffin (2007), lasted about ten days.
        new("Gamma Persei",
            new BinaryMember("Gamma Persei A", 2.6, 21, 0.87, 0.80),
            new BinaryMember("Gamma Persei B", 2.5, 2.4, 0.13, 0.05),
            new BinaryOrbit(5346.6, 10.3, 0.785, 89, 0, 90, PeriapsisDays: 7250.2)) { Aliases = ["HIP 14328", "gam Per"] },
    ];

    /// <summary>The measured orbit of <paramref name="secondaryId"/> around <paramref name="primaryId"/>, either way round.</summary>
    public static (BinaryOrbit Orbit, double TotalMassSolar)? VisualOrbit(string primaryId, string secondaryId)
    {
        foreach (var v in Visual)
        {
            if (v.PrimaryId == primaryId && v.SecondaryId == secondaryId) return (v.Orbit, v.TotalMassSolar);
            if (v.PrimaryId == secondaryId && v.SecondaryId == primaryId) return (v.Orbit.Reversed(), v.TotalMassSolar);
        }
        return null;
    }

    /// <summary>The binary a planet's host name refers to, if it is a known circumbinary system ("Kepler-16" or "Kepler-16 AB").</summary>
    public static CircumbinaryHost? CircumbinaryFor(string hostName)
    {
        string name = hostName.Trim();
        if (name.EndsWith(" AB", StringComparison.OrdinalIgnoreCase)) name = name[..^3].TrimEnd();
        return Circumbinary.FirstOrDefault(c => c.IsCalled(name));
    }

    public static IReadOnlyList<CircumbinaryHost> CircumbinaryHosts => Circumbinary;
}

using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A neutron star: the collapsed core of a massive star, about 1.4 solar masses in a ball some 24 km across. Either
/// a planet's own host (a pulsar with planets, such as PSR B1257+12, or a famous pulsar given an imaginary planet), or
/// the dark partner of an ordinary star (an X-ray binary such as Vela X-1), which a planet then circles together with it,
/// as around a black hole binary.
/// <para>
/// Its own light is tiny: a hot surface (10⁵ to 10⁶ K) on so small a ball puts out about a billionth of the Sun's
/// visible light, so seen from a planet it is a brilliant blue-white point and no sun at all; the sky stays dark.
/// A few young pulsars (the Crab) add light from their magnetosphere, and X-ray binaries the light of their accretion
/// disk; <see cref="AbsoluteV"/> then carries that light.
/// </para>
/// </summary>
/// <param name="Name">Name used in the sky and the overlay.</param>
/// <param name="Aliases">Other names a tour list or the planet catalog may use.</param>
/// <param name="RaDeg">Position on Earth's sky, used to recognise an invented star of the same system.</param>
/// <param name="AbsoluteV">Absolute V of the neutron star, or of the disk round it for an X-ray binary.</param>
/// <param name="ColorBV">B−V of that light: about −0.4 (as blue as the colour scale goes) for a hot surface.</param>
/// <param name="SpinPeriodSeconds">How fast it turns, where it is seen to pulse; null when no pulses are known.</param>
/// <param name="Star">The ordinary star of an X-ray binary, the planet's sun; null when the neutron star is the host.</param>
/// <param name="Orbit">The neutron star's orbit around <paramref name="Star"/> (relative orbit, secondary = neutron star).</param>
/// <param name="DiskGlow">How bright its accretion disk looks: 0 for none (wind-fed or dormant), 1 for a bright
/// persistent X-ray source such as Sco X-1.</param>
/// <param name="Magnetar">True for a magnetar: a young neutron star with a field of 10¹⁰ to 10¹¹ tesla, a thousand
/// times a radio pulsar's, which powers its X-rays and giant flares.</param>
public sealed record NeutronStar(
    string Name, string[] Aliases, double RaDeg, double DecDeg, double MassSolar, double RadiusKm, double AbsoluteV,
    double ColorBV, double? SpinPeriodSeconds, BinaryMember? Star = null, BinaryOrbit? Orbit = null, double DiskGlow = 0,
    bool Magnetar = false)
{
    public const double SolarRadiusKm = 695_700;

    /// <summary>B−V of a surface far hotter than any star: the bluest the colour scale has.</summary>
    public const double HotColorBV = -0.4;

    /// <summary>A typical neutron star for one the tables don't list: 1.4 M☉, 12 km, 300 000 K, no known pulses.</summary>
    public static NeutronStar Typical(string name, double raDeg, double decDeg) =>
        new(name, [], raDeg, decDeg, 1.4, 12, ThermalAbsoluteV(12, 3e5), HotColorBV, null);

    public double RadiusSolar => RadiusKm / SolarRadiusKm;

    /// <summary>True for a neutron star seen to pulse: the overlay calls it a pulsar and its beams are drawn.</summary>
    public bool IsPulsar => SpinPeriodSeconds is > 0;

    /// <summary>What to call it: "magnetar", "pulsar" or "neutron star".</summary>
    public string Kind => Magnetar ? "magnetar" : IsPulsar ? "pulsar" : "neutron star";

    /// <summary>True when the neutron star has an ordinary star for a partner, and the planet circles them both.</summary>
    public bool IsBinary => Star is not null && Orbit is not null;

    public double TotalMassSolar => MassSolar + (Star?.MassSolar ?? 0);

    /// <summary>Outer edge of the accretion disk in AU, 0.7 of the neutron star's Roche lobe (0 when there is none).</summary>
    public double DiskRadiusAu => DiskGlow > 0 && Star is { } s && Orbit is { } o ? 0.7 * o.RocheLobeAu(MassSolar, s.MassSolar) : 0;

    /// <summary>The closest a planet can circle an X-ray binary and stay put (0 for a lone neutron star).</summary>
    public double StableOrbitAu => Star is { } s && Orbit is { } o ? o.StableCircumbinaryRadiusAu(s.MassSolar, MassSolar) : 0;

    /// <summary>The binary as a circumbinary host, with the star called <paramref name="hostName"/> as the planet's system names it.</summary>
    public CircumbinaryHost? AsPair(string hostName) => Star is { } s && Orbit is { } o
        ? new(Name, s with { Name = hostName }, new BinaryMember($"{Name} neutron star", MassSolar, RadiusSolar, 0, ColorBV), o) { NeutronStar = this }
        : null;

    /// <summary>
    /// Absolute V of a ball of <paramref name="radiusKm"/> glowing as a black body at <paramref name="kelvin"/>, scaled
    /// from the Sun (5772 K, M_V 4.83) at 550 nm. A 12 km neutron star at 150 000 K comes out near M_V 22, at a
    /// million kelvin near 20: RX J1856.5−3754, the nearest one seen, is about 20.
    /// </summary>
    public static double ThermalAbsoluteV(double radiusKm, double kelvin)
    {
        const double HcOverLambdaK = 0.014_388 / 550e-9; // hc/λk at 550 nm, in kelvin
        static double Planck(double t) => 1 / (System.Math.Exp(HcOverLambdaK / t) - 1);
        return Units.SunAbsoluteV - 5 * System.Math.Log10(radiusKm / SolarRadiusKm) - 2.5 * System.Math.Log10(Planck(kelvin) / Planck(5772));
    }

    /// <summary>
    /// True when <paramref name="system"/>'s host is this one: by name, or by position within 0.02° (72″), tighter than
    /// for black holes so an unrelated catalog star near a lone pulsar isn't taken for it.
    /// </summary>
    public bool Matches(ExoplanetSystem system) => Matches(system.HostName, system.RaDeg, system.DecDeg);

    /// <inheritdoc cref="Matches(ExoplanetSystem)"/>
    public bool Matches(string hostName, double raDeg, double decDeg)
    {
        string host = Normalize(hostName);
        if (host == Normalize(Name) || Aliases.Any(a => Normalize(a) == host)) return true;
        var a = Equatorial.ToCartesian(RaDeg, DecDeg, 1);
        var b = Equatorial.ToCartesian(raDeg, decDeg, 1);
        return Vector3d.Dot(a, b) > System.Math.Cos(0.02 * Units.Deg);
    }

    private static string Normalize(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

/// <summary>
/// Known neutron stars: pulsars with planets, a few famous lone pulsars, magnetars, and X-ray binaries with a measured orbit.
/// Surface temperatures are measured where they could be, otherwise typical for the star's age (old millisecond
/// pulsars about 10⁵ K, after PSR J0437−4715's ultraviolet glow). Ascending nodes nobody has measured are 0, and
/// periastron times that don't matter (near-circular orbits) are 0.
/// </summary>
public static class NeutronStars
{
    private const double Km = 12; // a typical radius, where none is measured

    private static BinaryOrbit Circle(double periodDays, double totalMass, double inclinationDeg) =>
        new(periodDays, BlackHoleBinary.KeplerAu(periodDays, totalMass), 0, inclinationDeg, 0, 0, 0);

    private static readonly double OldMsp = NeutronStar.ThermalAbsoluteV(Km, 1.2e5);

    /// <summary>A magnetar's surface, about 4 million K: M_V about 18.</summary>
    private static readonly double Magnetic = NeutronStar.ThermalAbsoluteV(Km, 4e6);

    private static readonly NeutronStar[] All =
    [
        // ---- pulsars with planets ----
        // Wolszczan & Frail 1992: the first planets ever found beyond the Sun, three of them round a millisecond pulsar.
        new("PSR B1257+12", ["Lich", "PSR J1300+1240"], 195.0149, 12.6824, 1.4, Km, OldMsp, NeutronStar.HotColorBV, 0.006_219),
        // Bailes et al. 2011: a 2.2-hour "diamond planet", the stripped core of a white dwarf.
        new("PSR J1719-1438", [], 259.7920, -14.6336, 1.4, Km, OldMsp, NeutronStar.HotColorBV, 0.005_790),
        // Spiewak et al. 2018: a Jupiter-mass planet on a 7.8-hour orbit round a pulsar 750 ly away.
        new("PSR J2322-2650", [], 350.6443, -26.8495, 1.4, Km, OldMsp, NeutronStar.HotColorBV, 0.003_463),
        // Starovoit & Rodin 2017: a disputed planet on a 27-year orbit round a slow, middle-aged pulsar (5.5 Myr).
        new("PSR B0329+54", ["PSR J0332+5434"], 53.2473, 54.5792, 1.44, Km, NeutronStar.ThermalAbsoluteV(Km, 2e5), NeutronStar.HotColorBV, 0.714_52),
        // Sigurdsson et al. 2003: "Methuselah", a 13-billion-year-old giant planet in the globular cluster M4. It circles
        // the pulsar and a white dwarf together; the white dwarf isn't drawn.
        new("PSR B1620-26", ["Methuselah"], 245.9093, -26.5316, 1.35, Km, OldMsp, NeutronStar.HotColorBV, 0.011_076),
        // ---- famous lone neutron stars (imaginary planets) ----
        // The Crab pulsar, left by the supernova of 1054. Unlike older pulsars it shines in visible light from its
        // magnetosphere, flashing 30 times a second: V 16.65 at 1.9 kpc with about 1.6 magnitudes of dust in the way.
        new("Crab Pulsar", ["PSR B0531+21", "PSR J0534+2200", "Crab"], 83.6331, 22.0145, 1.4, Km, 3.7, -0.1, 0.033_392),
        // The Vela pulsar, 11 000 years old: V 23.6 at 287 pc (Dodson et al. 2003).
        new("Vela Pulsar", ["PSR B0833-45", "PSR J0835-4510", "Vela"], 128.8359, -45.1764, 1.4, Km, 16.1, NeutronStar.HotColorBV, 0.089_33),
        // Geminga, 300 000 years old and 250 pc away (Faherty et al. 2007): V 25.5.
        new("Geminga", ["PSR J0633+1746"], 98.4756, 17.7702, 1.4, Km, 18.5, NeutronStar.HotColorBV, 0.237_1),
        // RX J1856.5−3754, the nearest neutron star seen in visible light: 123 pc (Walter et al. 2010), V 25.7, a bare
        // 600 000 K surface. Its X-rays pulse every 7 s, but it is no radio pulsar.
        new("RX J1856.5-3754", ["RX J1856"], 284.1463, -37.9085, 1.4, Km, 20.2, NeutronStar.HotColorBV, null),

        // ---- magnetars ----
        // Neutron stars whose magnetic field, not their spin, powers them. All turn slowly (1 to 11 s) and are young.
        // Their surfaces glow at about 0.35 keV (4 million K, Olausen & Kaspi 2014); seen from nearby that is all the
        // visible light most of them give. Distances and spins from the McGill magnetar catalogue (Olausen & Kaspi 2014).
        // SGR 1806−20: the giant flare of 27 December 2004, the brightest burst ever recorded from beyond the Sun,
        // briefly lit Earth's upper atmosphere from 8.7 kpc away.
        new("SGR 1806-20", ["SGR 1806−20"], 272.1638, -20.4110, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 7.55, Magnetar: true),
        // SGR 1900+14: a giant flare in August 1998 that pushed instruments on several spacecraft off scale.
        new("SGR 1900+14", [], 286.8085, 9.3222, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 5.20, Magnetar: true),
        // SGR 1935+2154: in April 2020 it gave the first fast radio burst seen from inside our galaxy.
        new("SGR 1935+2154", [], 293.7317, 21.8967, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 3.245, Magnetar: true),
        // 4U 0142+61: one of the few seen in visible light, and pulsing there (Hulleman et al. 2000, Kern & Martin 2002):
        // V 25.6 at 3.6 kpc behind about 5 magnitudes of dust, M_V about 7.7, far more than its surface heat gives.
        new("4U 0142+61", [], 26.5933, 61.7509, 1.4, Km, 7.7, -0.1, 8.689, Magnetar: true),
        // 1E 2259+586: at the centre of the supernova remnant CTB 109; it glitched in 2012 by spinning down, not up.
        new("1E 2259+586", [], 345.2846, 58.8789, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 6.979, Magnetar: true),
        // XTE J1810−197: the first magnetar found to pulse in radio as well (Camilo et al. 2006).
        new("XTE J1810-197", ["XTE J1810−197"], 272.4629, -19.7311, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 5.540, Magnetar: true),
        // Swift J1818.0−1607: found in 2020, a few hundred years old, the youngest neutron star known, and the fastest magnetar.
        new("Swift J1818.0-1607", ["Swift J1818.0−1607"], 274.5008, -16.1314, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 1.364, Magnetar: true),
        // CXOU J164710.2−455216: in the young star cluster Westerlund 1, so its parent star must have been over 40 M☉.
        new("CXOU J164710.2-455216", ["Westerlund 1 magnetar"], 251.7925, -45.8711, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 10.611, Magnetar: true),
        // 1E 1547.0−5408: the fastest-turning magnetar before Swift J1818, also a radio pulsar, with dust-scattered X-ray rings.
        new("1E 1547.0-5408", ["1E 1547.0−5408", "SGR J1550-5418"], 237.7254, -54.3067, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 2.072, Magnetar: true),
        // 1E 1048.1−5937, in Carina, one of the first anomalous X-ray pulsars.
        new("1E 1048.1-5937", ["1E 1048.1−5937"], 162.5296, -59.8892, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 6.458, Magnetar: true),
        // SGR 0501+4516, found by its bursts in 2008, one of the nearest at about 2 kpc.
        new("SGR 0501+4516", [], 75.2783, 45.2761, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 5.762, Magnetar: true),
        // SGR 0418+5729: bursts like a magnetar but has the weakest surface field of any (Rea et al. 2010); its strong field hides inside.
        new("SGR 0418+5729", [], 64.6412, 57.5397, 1.4, Km, Magnetic, NeutronStar.HotColorBV, 9.078, Magnetar: true),

        // ---- neutron stars with an ordinary partner (X-ray binaries and one dormant pair) ----
        // El-Badry et al. 2024: Gaia NS1, a halo G star on a two-year orbit round a dormant 1.9 M☉ neutron star.
        new("Gaia NS1", ["Gaia DR3 6328149636482597888"], 218.0862, -10.3664, 1.90, Km, NeutronStar.ThermalAbsoluteV(Km, 1e5), NeutronStar.HotColorBV, null,
            new BinaryMember("Gaia NS1", 0.79, 1.48, 1, 0.55),
            new BinaryOrbit(731, BlackHoleBinary.KeplerAu(731, 2.69), 0.122, 68.7, 82.7, 259.2 - 180, 2457575.0 - 2451545.0)),
        // Shannon et al. 2014, Miller-Jones et al. 2018: a radio pulsar on a 3.4-year, very eccentric orbit round a Be
        // star (LS 2883), plunging through the star's disk of gas at each periastron (2004, 2007, 2010, ...).
        new("PSR B1259-63", ["LS 2883", "PSR J1302-6350"], 195.6985, -63.8357, 1.4, Km, NeutronStar.ThermalAbsoluteV(Km, 3e5), NeutronStar.HotColorBV, 0.047_762,
            new BinaryMember("LS 2883", 23, 9.2, 1, -0.30),
            new BinaryOrbit(1236.724526, BlackHoleBinary.KeplerAu(1236.724526, 24.4), 0.86988, 154, 189, 138.665, 53071.2464 - 51544.5)),
        // Barziv et al. 2001, Bildsten et al. 1997: a blue supergiant feeding a 1.86 M☉ X-ray pulsar through its wind.
        new("Vela X-1", ["HD 77581", "GP Vel", "4U 0900-40"], 135.5286, -40.5547, 1.86, Km, NeutronStar.ThermalAbsoluteV(Km, 1e6), NeutronStar.HotColorBV, 283.2,
            new BinaryMember("Vela X-1", 23.1, 30, 1, -0.20),
            new BinaryOrbit(8.964357, BlackHoleBinary.KeplerAu(8.964357, 24.96), 0.0898, 78.8, 0, 152.6, 0)),
        // Delgado-Martí et al. 2001: a Be star and a slow X-ray pulsar (14 minutes a turn) on a wide 250-day orbit.
        new("X Persei", ["X Per", "HD 24534", "HIP 18350", "4U 0352+309"], 58.8462, 31.0458, 1.4, Km, NeutronStar.ThermalAbsoluteV(Km, 1e6), NeutronStar.HotColorBV, 836.5,
            new BinaryMember("X Persei", 15.5, 6.5, 1, -0.25),
            new BinaryOrbit(250.3, BlackHoleBinary.KeplerAu(250.3, 16.9), 0.111, 30, 0, 288.3, 0)),
        // Ash et al. 1999: an O giant and a 4.8-second X-ray pulsar on a 2.1-day orbit, the first X-ray pulsar found (1971).
        new("Centaurus X-3", ["Cen X-3", "V779 Cen", "Krzeminski's star"], 170.3129, -60.6238, 1.21, Km, 0.0, -0.10, 4.8,
            new BinaryMember("Centaurus X-3", 20.5, 12.1, 1, -0.28), Circle(2.08704, 21.71, 70.2), 0.4),
        // Reynolds et al. 1997, Leahy & Abdallah 2014: an A-type star (HZ Her) lit up by the X-rays of a 1.24-second
        // pulsar; its tilted disk wobbles every 35 days.
        new("Hercules X-1", ["Her X-1", "HZ Her", "HZ Herculis"], 254.4575, 35.3424, 1.07, Km, 2.5, -0.10, 1.2378,
            new BinaryMember("Hercules X-1", 2.2, 4.2, 1, 0.20), Circle(1.700167, 3.27, 85), 0.6),
        // Deller et al. 2012, Archibald et al. 2009: a millisecond pulsar that grew an accretion disk again in 2013
        // and now flickers between the two states; its visible light pulses too.
        new("PSR J1023+0038", ["AY Sex", "FIRST J102347.6+003841"], 155.9487, 0.6447, 1.71, Km, 6.0, -0.10, 0.001_688,
            new BinaryMember("PSR J1023+0038", 0.24, 0.43, 1, 0.75), Circle(0.198_096, 1.95, 42), 0.3),
        // Steeghs & Casares 2002: Scorpius X-1, the brightest X-ray source in the sky after the Sun (1962). Its disk
        // outshines the small star feeding it (V 12.2 at 2.8 kpc, about M_V −0.7). No pulses are seen.
        new("Scorpius X-1", ["Sco X-1", "V818 Sco"], 244.9795, -15.6402, 1.4, Km, -0.7, -0.10, null,
            new BinaryMember("Scorpius X-1", 0.42, 1.23, 1, 1.20), Circle(0.787_313, 1.82, 44), 1.0),
        // Orosz & Kuulkers 1999, Casares et al. 2010: an evolved A9 giant spilling onto a 1.7 M☉ neutron star.
        new("Cygnus X-2", ["Cyg X-2", "V1341 Cyg"], 326.1715, 38.3214, 1.71, Km, -0.4, -0.10, null,
            new BinaryMember("Cygnus X-2", 0.60, 7.0, 1, 0.30), Circle(9.8444, 2.31, 62.5), 1.0),
    ];

    public static IReadOnlyList<NeutronStar> Known => All;

    /// <summary>
    /// The neutron star in <paramref name="system"/>, if it has one: a listed one matching the host by name or position,
    /// or a typical one when the system is flagged as a neutron star (<see cref="ExoplanetSystem.HostIsNeutronStar"/>) or
    /// named as a pulsar ("PSR ...").
    /// </summary>
    public static NeutronStar? For(ExoplanetSystem system) =>
        All.FirstOrDefault(n => n.Matches(system))
        ?? (system.HostIsNeutronStar || system.HostName.StartsWith("PSR ", StringComparison.OrdinalIgnoreCase)
            ? NeutronStar.Typical(system.HostName, system.RaDeg, system.DecDeg) : null);

    /// <summary>The neutron star that is <paramref name="system"/>'s host itself (not the partner of an ordinary star).</summary>
    public static NeutronStar? HostFor(ExoplanetSystem system) => For(system) is { IsBinary: false } n ? n : null;

    /// <summary>The X-ray binary whose ordinary star is <paramref name="system"/>'s host.</summary>
    public static NeutronStar? BinaryFor(ExoplanetSystem system) => For(system) is { IsBinary: true } n ? n : null;
}

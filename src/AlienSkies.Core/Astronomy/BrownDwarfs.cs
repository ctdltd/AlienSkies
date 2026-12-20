using System.Globalization;
using System.Text.RegularExpressions;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A brown dwarf: a ball of gas too small (under about 75 Jupiter masses, 0.075 M☉) to keep hydrogen burning, so it
/// cools and dims forever. Old ones are about Jupiter's size whatever their mass. Spectral types run on past M:
/// L (2 300 to 1 300 K, hot enough for clouds of rock and iron), T (1 300 to 500 K, methane) and Y (below 500 K, water clouds).
/// <para>
/// Nearly all their light is infrared. In visible light they are dimmer still than their temperature suggests, because
/// sodium and potassium in their air swallow the yellow and red: an L5 dwarf has about M_V 23, a late T dwarf about 29.
/// So a planet warm enough for liquid water has to hug one at a few thousandths of an AU, where it fills a large patch
/// of sky as a dim, deep red disc and the day is a dusky red twilight.
/// </para>
/// </summary>
/// <param name="Name">Name used in the sky and the overlay.</param>
/// <param name="Aliases">Other names a tour list or the planet catalog may use (the archive's host name).</param>
/// <param name="RaDeg">Position on Earth's sky.</param>
/// <param name="SpectralType">Spectral type, M6 to Y4; young brown dwarfs are still warm enough to be late M.</param>
/// <param name="TemperatureK">Effective temperature.</param>
/// <param name="RadiusSolar">Radius in solar radii (Jupiter is 0.10).</param>
/// <param name="MassSolar">Mass in solar masses (Jupiter is 0.000 955).</param>
/// <param name="AbsoluteV">Absolute V magnitude: its visible light, a tiny share of what it gives out.</param>
public sealed record BrownDwarf(
    string Name, string[] Aliases, double RaDeg, double DecDeg, string SpectralType, double TemperatureK,
    double RadiusSolar, double MassSolar, double AbsoluteV)
{
    public const double JupiterMassSolar = 0.000_954_6;

    /// <summary>
    /// B−V standing in for its colour: the B−V a black body of its temperature would have
    /// (<see cref="StellarEstimates.BVFromTemperature"/>), which <see cref="StarColor"/> turns back into that black body's colour.
    /// </summary>
    public double ColorBV => StellarEstimates.BVFromTemperature(TemperatureK);

    /// <summary>Total (bolometric) luminosity in solar units, from L = R² T⁴.</summary>
    public double LuminositySolar =>
        RadiusSolar * RadiusSolar * System.Math.Pow(TemperatureK / StellarEstimates.SunTemperatureK, 4);

    public double MassJupiter => MassSolar / JupiterMassSolar;

    /// <summary>
    /// The closest an Earth-like planet can circle it without being torn apart: the fluid Roche limit,
    /// 2.44 R (ρ_dwarf / ρ_Earth)^⅓. Brown dwarfs are dense (an old one 50 to 100 times the Sun's density),
    /// so this is about six of its radii, a few thousandths of an AU.
    /// </summary>
    public double RocheLimitAu
    {
        get
        {
            const double EarthDensitySolar = 5.51 / 1.41;
            double density = MassSolar / (RadiusSolar * RadiusSolar * RadiusSolar);
            return 2.44 * RadiusSolar * Units.SolarRadiusAu * System.Math.Cbrt(density / EarthDensitySolar);
        }
    }

    /// <summary>
    /// Where an imaginary planet goes by default: where it gets Earth's sunlight (all wavelengths), or just outside the
    /// Roche limit when that is closer in (the coolest Y dwarfs are too faint to warm anything that survives).
    /// </summary>
    public double DefaultOrbitAu => System.Math.Max(StellarEstimates.EarthEquivalentDistanceAu(LuminositySolar), 1.1 * RocheLimitAu);

    /// <summary>
    /// True when the planet's host is this one, by name or alias, or by position within 0.001° (3.6″): tight, so the
    /// star a brown dwarf companion circles (Gliese 229 A, 7.8″ from its brown dwarf) isn't taken for it.
    /// </summary>
    public bool Matches(string hostName, double raDeg, double decDeg)
    {
        if (MatchesName(hostName)) return true;
        var a = Equatorial.ToCartesian(RaDeg, DecDeg, 1);
        var b = Equatorial.ToCartesian(raDeg, decDeg, 1);
        return Vector3d.Dot(a, b) > System.Math.Cos(0.001 * Units.Deg);
    }

    /// <summary>True when <paramref name="hostName"/> is its name or one of its aliases (ignoring case, spaces and punctuation).</summary>
    public bool MatchesName(string hostName)
    {
        string host = Normalize(hostName);
        return host.Length > 0 && (host == Normalize(Name) || Aliases.Any(a => Normalize(a) == host));
    }

    private static string Normalize(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

/// <summary>
/// Brown dwarf hosts: the typical sequence by spectral type, a few famous ones near the Sun, and the planet catalog's
/// brown dwarf hosts (young ones in star-forming regions, microlensing finds).
/// </summary>
public static partial class BrownDwarfs
{
    /// <summary>Id prefix of a tour list's invented brown dwarf (<see cref="Star.Id"/>).</summary>
    public const string IdPrefix = "browndwarf:";

    /// <summary>The most a brown dwarf can weigh; above it hydrogen burns steadily and it is a red dwarf star.</summary>
    public const double MaxMassSolar = 0.075;

    // The field sequence, by type index: M6 = 66, M9 = 69, L0 = 70, T0 = 80, Y0 = 90. Temperatures and radii from
    // Pecaut & Mamajek (2013, table version 2022). M_V there stops at L4 (22.3); later types continue it with a
    // V-band bolometric correction that grows from 7.5 (L4) to about 10 (T5) and 11 (T8), as sodium and potassium
    // absorption deepens, so they are rough (±1 mag). Masses are typical for a field dwarf a few billion years old.
    private static ReadOnlySpan<double> Index => [66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 82, 84, 85, 86, 87, 88, 89, 90, 91, 92, 94];
    private static ReadOnlySpan<double> Kelvin => [2850, 2650, 2570, 2380, 2270, 2160, 2060, 1920, 1870, 1710, 1550, 1530, 1420, 1370, 1255, 1220, 1180, 1160, 950, 825, 680, 560, 450, 360, 320, 250];
    private static ReadOnlySpan<double> Radius => [0.141, 0.118, 0.114, 0.102, 0.102, 0.0995, 0.097, 0.0942, 0.094, 0.0909, 0.0891, 0.0886, 0.0875, 0.0877, 0.098, 0.100, 0.101, 0.101, 0.100, 0.098, 0.095, 0.100, 0.104, 0.105, 0.105, 0.105];
    private static ReadOnlySpan<double> Mv => [16.6, 17.8, 18.7, 19.6, 20.0, 20.5, 20.9, 21.7, 22.3, 22.9, 23.5, 23.9, 24.4, 24.7, 25.0, 25.4, 25.9, 26.3, 27.0, 27.8, 28.8, 30.0, 31.5, 33.0, 34.0, 36.0];
    private static ReadOnlySpan<double> Mass => [0.100, 0.090, 0.085, 0.080, 0.075, 0.074, 0.073, 0.072, 0.071, 0.070, 0.068, 0.067, 0.065, 0.063, 0.060, 0.057, 0.054, 0.050, 0.045, 0.040, 0.034, 0.026, 0.020, 0.014, 0.012, 0.008];

    // Temperature of a field brown dwarf a few billion years old, by mass (after Burrows et al. 1997, Baraffe et al. 2003).
    private static ReadOnlySpan<double> AgedMass => [0.0095, 0.019, 0.029, 0.038, 0.048, 0.057, 0.067, 0.072, 0.075];
    private static ReadOnlySpan<double> AgedKelvin => [300, 450, 600, 750, 900, 1100, 1400, 1800, 2200];

    [GeneratedRegex(@"^\s*([MLTY])\s*(\d(?:\.\d+)?)?\s*(?:V|pec|p|sd|\(.*\))*\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TypePattern();

    /// <summary>True for an L, T or Y spectral type, which <see cref="Astronomy.SpectralType"/> doesn't cover.</summary>
    public static bool IsBrownDwarfType(string? type) =>
        TypePattern().Match(type ?? "") is { Success: true } m && "LTYlty".Contains(m.Groups[1].Value[0]);

    /// <summary>Position along the sequence for a type such as "L7.5" or "T6"; false for anything outside M6 to Y4.</summary>
    public static bool TryTypeIndex(string? type, out double index)
    {
        index = 0;
        var m = TypePattern().Match(type ?? "");
        if (!m.Success) return false;
        int letter = "MLTY".IndexOf(char.ToUpperInvariant(m.Groups[1].Value[0]));
        index = 60 + 10 * letter + (m.Groups[2].Success ? double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 5);
        return index >= Index[0] && index <= Index[^1];
    }

    /// <summary>A typical field brown dwarf of an L, T or Y type (or a late M type), or null for any other type.</summary>
    public static BrownDwarf? Typical(string name, double raDeg, double decDeg, string type)
    {
        if (!TryTypeIndex(type, out double i)) return null;
        return new BrownDwarf(name, [], raDeg, decDeg, type.Trim(), Interpolate(Index, Kelvin, i), Interpolate(Index, Radius, i),
            Interpolate(Index, Mass, i), Interpolate(Index, Mv, i));
    }

    /// <summary>A typical old brown dwarf of the given mass, for a catalog host known only by its mass.</summary>
    public static BrownDwarf TypicalForMass(string name, double raDeg, double decDeg, double massSolar)
    {
        double t = Interpolate(AgedMass, AgedKelvin, massSolar);
        double i = IndexForTemperature(t);
        return new BrownDwarf(name, [], raDeg, decDeg, TypeName(i), t, Interpolate(Index, Radius, i), massSolar, Interpolate(Index, Mv, i));
    }

    /// <summary>
    /// A listed brown dwarf: <paramref name="type"/> sets its temperature and visible brightness from the sequence; a
    /// measured temperature or (for young, still-swollen ones) a larger radius adjust them. Brightness scales with
    /// surface area and, between sequence steps, with temperature the way the sequence does.
    /// </summary>
    private static BrownDwarf Listed(string name, string[] aliases, double raDeg, double decDeg, string type, double massJupiter,
                                     double? radiusSolar = null, double? kelvin = null)
    {
        TryTypeIndex(type, out double i);
        if (kelvin is double k) i = IndexForTemperature(k);
        double seqRadius = Interpolate(Index, Radius, i);
        double r = radiusSolar ?? seqRadius;
        double absV = Interpolate(Index, Mv, i) - 5 * System.Math.Log10(r / seqRadius);
        return new BrownDwarf(name, aliases, raDeg, decDeg, type, kelvin ?? Interpolate(Index, Kelvin, i), r,
            massJupiter * BrownDwarf.JupiterMassSolar, absV);
    }

    private static readonly BrownDwarf[] All =
    [
        // ---- near the Sun (tour) ----
        // Luhman 16 AB (Luhman 2013), the nearest brown dwarfs, 6.5 ly: an L7.5 and a T0.5 3.5 AU apart on a 27-year
        // orbit, with patchy, changing clouds (Garcia et al. 2017 masses).
        Listed("Luhman 16 A", ["WISE J104915.57-531906.1 A", "Luhman 16A", "WISE 1049-5319 A"], 162.3282, -53.3195, "L7.5", 34.2, kelvin: 1350),
        Listed("Luhman 16 B", ["WISE J104915.57-531906.1 B", "Luhman 16B", "WISE 1049-5319 B"], 162.3285, -53.3197, "T0.5", 27.9, kelvin: 1250),
        // WISE 0855−0714 (Luhman 2014), 7.4 ly: the coldest known, about 285 K, with water-ice clouds; 3 to 10 Jupiter masses.
        Listed("WISE 0855-0714", ["WISE J085510.83-071442.5", "WISE 0855−0714"], 133.7951, -7.2451, "Y4", 6, kelvin: 285),
        // ε Indi Ba and Bb (McCaughrean et al. 2004, Chen et al. 2022), 11.9 ly: a T1 and a T6 2.4 AU apart, together
        // 1 460 AU from the orange dwarf ε Indi A. Positions are the catalog's epoch, so A sits the right way off.
        Listed("Epsilon Indi Ba", ["eps Indi Ba", "ε Indi Ba"], 331.0263, -56.7765, "T1", 66.9),
        Listed("Epsilon Indi Bb", ["eps Indi Bb", "ε Indi Bb"], 331.0264, -56.7766, "T6", 53.2),
        // Gliese 229 B (Nakajima et al. 1995), the first T dwarf seen, 45 AU from the red dwarf Gliese 229 A. In 2024 it
        // turned out to be two brown dwarfs (38 and 34 Jupiter masses) on a 12-day orbit (Xuan et al., Whitebook et al.);
        // drawn as one, with their combined light (0.75 magnitude brighter than one).
        Listed("Gliese 229 B", ["GJ 229 B", "Gl 229 B", "Gliese 229 Ba"], 92.6453, -21.8650, "T7", 72, kelvin: 900, radiusSolar: 0.141),
        // SCR 1845−6357 B (Biller et al. 2006), a T6 circling a red dwarf 4.5 AU away, 13 ly.
        Listed("SCR 1845-6357 B", ["SCR J1845-6357 B", "SCR 1845−6357 B"], 281.2719, -63.9632, "T6", 45),
        // UGPS J0722−0540 (Lucas et al. 2010), a T9 about 500 K, 13.4 ly.
        Listed("UGPS J0722-0540", ["UGPS 0722-05", "UGPS J072227.51-054031.2"], 110.6137, -5.6750, "T9", 15, kelvin: 520),
        // 2MASS J0415−0935 (Burgasser et al. 2002), one of the coolest T8 dwarfs, 18.6 ly.
        Listed("2MASS J0415-0935", ["2MASS J04151954-0935066", "2MASSI J0415195-093506"], 63.8314, -9.5852, "T8", 30, kelvin: 760),
        // WISE 1828+2650 (Cushing et al. 2011), the first Y dwarf, perhaps an unresolved pair, 32 ly.
        Listed("WISE 1828+2650", ["WISEPA J182831.08+265037.8"], 277.1295, 26.8438, "Y2", 10, kelvin: 400),
        // LP 944−20 (Tinney 1998), a young M9 brown dwarf with flares, 21 ly.
        Listed("LP 944-20", ["LP 944−20", "2MASS J03393521-3525440"], 54.8968, -35.4289, "M9", 60, radiusSolar: 0.11, kelvin: 2400),
        // Teide 1 (Rebolo et al. 1995), the first brown dwarf confirmed, in the Pleiades (120 million years, 440 ly).
        Listed("Teide 1", ["Teide1", "Cl* Melotte 22 TEIDE 1"], 56.8250, 24.3753, "M8", 55, radiusSolar: 0.13, kelvin: 2600),
        // W1935 (Faherty et al. 2024): a lone Y dwarf whose methane glows in emission, perhaps from aurorae, 47 ly.
        Listed("CWISEP J1935-1546", ["CWISEP J193518.59-154620.3", "W1935"], 293.8262, -15.7726, "Y1", 20, kelvin: 480),

        // ---- planet catalog hosts ----
        // 2M1207 A (Chauvin et al. 2004): the first planet photographed round another sun circles this young (10 Myr) brown dwarf.
        Listed("2MASS J12073346-3932539", ["2M1207", "2M1207 A", "TWA 27"], 181.8891, -39.5484, "M8", 25, radiusSolar: 0.25, kelvin: 2550),
        // Young brown dwarfs with wide planetary-mass partners, still warm and swollen at a few million years.
        Listed("2MASS J04414489+2301513", ["2M0441+2301 Bb"], 70.4371, 23.0309, "M8.5", 20, radiusSolar: 0.23, kelvin: 2300),
        Listed("Oph 11", ["Oph 1622-2405", "Oph 162225-240515"], 245.6050, -24.0872, "M9", 17, radiusSolar: 0.23, kelvin: 2350),
        Listed("FU Tau", ["FU Tau A"], 65.8975, 25.0507, "M7", 50, radiusSolar: 0.45, kelvin: 2700),
        Listed("USco CTIO 108", ["UScoCTIO 108"], 241.4753, -18.3124, "M7", 60, radiusSolar: 0.345, kelvin: 2700),
        Listed("2MASS J0249-0557 A", ["2MASS J02495639-0557352 A"], 42.4852, -5.9600, "M6", 48, radiusSolar: 0.316, kelvin: 2800),
        // Old, cold pairs found nearby: a T9 with a Y-dwarf partner, and a T9 with a T/Y partner.
        Listed("CFBDSIR J145829+101343", ["CFBDSIR 1458+1013 A", "CFBDSIR 1458 A"], 224.6208, 10.2286, "T9", 21, kelvin: 580),
        Listed("WISEP J121756.91+162640.2 A", ["WISE 1217+1626 A", "WISE 1217+16 A"], 184.4871, 16.4445, "T9", 29, radiusSolar: 0.091, kelvin: 575),
        // An L1.5 with an L5.5 partner on a 248-day orbit (Sahlmann et al. 2013), 68 ly.
        Listed("DENIS-P J082303.1-491201", ["DENIS J0823-4912", "DE0823-49"], 125.7621, -49.2003, "L1.5", 75),
    ];

    public static IReadOnlyList<BrownDwarf> Known => All;

    /// <summary>
    /// The brown dwarf that is <paramref name="system"/>'s host: a listed one matching by name or position, or, for a
    /// catalog planet whose host weighs under <see cref="MaxMassSolar"/> and has no V magnitude (most microlensing
    /// finds), a typical old one of that mass. Null for imaginary planets, which carry their host's values already.
    /// </summary>
    public static BrownDwarf? HostFor(ExoplanetSystem system)
    {
        if (system.IsImaginary) return null;
        return For(system.HostName, system.RaDeg, system.DecDeg)
            ?? (system.HostMassSolar is double m && m < MaxMassSolar && system.HostApparentV is null
                ? TypicalForMass(system.HostName, system.RaDeg, system.DecDeg, m) : null);
    }

    /// <summary>A listed brown dwarf by name, alias or position, or null.</summary>
    /// <remarks>Names are tried first: the two halves of a pair (Luhman 16 A and B) sit within the position tolerance.</remarks>
    public static BrownDwarf? For(string hostName, double raDeg, double decDeg) =>
        All.FirstOrDefault(b => b.MatchesName(hostName)) ?? All.FirstOrDefault(b => b.Matches(hostName, raDeg, decDeg));

    /// <summary>
    /// The brown dwarf behind a tour list's invented star: the listed one of that name or position, else a typical one
    /// of the type whose absolute V the star was given (the sequence's M_V only falls, so it pins the type down).
    /// </summary>
    public static BrownDwarf ForInvented(Star star)
    {
        var (ra, dec, _) = Equatorial.FromCartesian(star.Position);
        string name = star.Name ?? star.Id[IdPrefix.Length..];
        if (For(name, ra, dec) is { } listed) return listed;
        double i = Interpolate(Mv, Index, star.AbsoluteMagnitude);
        return Typical(name, ra, dec, TypeName(i))!;
    }

    private static double IndexForTemperature(double kelvin)
    {
        // Kelvin falls along the sequence; interpolate on the reversed arrays.
        Span<double> k = stackalloc double[Kelvin.Length], idx = stackalloc double[Index.Length];
        for (int j = 0; j < k.Length; j++) { k[j] = Kelvin[^(j + 1)]; idx[j] = Index[^(j + 1)]; }
        return Interpolate(k, idx, kelvin);
    }

    private static string TypeName(double index)
    {
        double i = System.Math.Round(System.Math.Clamp(index, Index[0], Index[^1]) * 2) / 2;
        int letter = (int)System.Math.Floor(i / 10) - 6;
        return "MLTY"[System.Math.Clamp(letter, 0, 3)] + (i - 60 - 10 * letter).ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static double Interpolate(ReadOnlySpan<double> xs, ReadOnlySpan<double> ys, double x)
    {
        if (x <= xs[0]) return ys[0];
        for (int i = 1; i < xs.Length; i++)
            if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
        return ys[^1];
    }
}

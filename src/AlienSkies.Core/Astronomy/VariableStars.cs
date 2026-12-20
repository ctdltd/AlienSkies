using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>How a variable star's light changes.</summary>
public enum VariableKind
{
    /// <summary>A pair whose stars pass in front of each other (Algol). Only seen from close to the pair's orbit plane.</summary>
    Eclipsing,

    /// <summary>A star that swells and shrinks on a steady cycle (Cepheids, RR Lyrae, Mira).</summary>
    Pulsating,

    /// <summary>A giant that pulses on a rough cycle with a slower wave on top (Betelgeuse, Antares).</summary>
    SemiRegular,

    /// <summary>Slow, unpredictable wandering (γ Cassiopeiae, P Cygni, η Carinae).</summary>
    Irregular,

    /// <summary>A red dwarf that flares: a sudden brightening over a minute or two, fading over minutes to an hour.</summary>
    Flare,

    /// <summary>Unexplained dips of a few percent to a fifth of its light, lasting days (Tabby's Star).</summary>
    Dipping,

    /// <summary>Deep, sudden fades when a cloud of soot forms in front of it, then a slow recovery (R Coronae Borealis).</summary>
    Fading,
}

/// <summary>A variable star's light at one moment, against the level the catalogs give it.</summary>
/// <param name="DeltaMagnitude">Magnitudes fainter (+) or brighter (−) than the catalog level.</param>
/// <param name="DeltaBV">Change in B−V: + redder (a cool Mira near minimum, soot), − bluer (a flare's hot flash).</param>
/// <param name="FlareFlux">A flare's extra light as a share of the star's quiet light (0 when not flaring).</param>
/// <param name="BelowBrightest">Magnitudes below the star's brightest on its cycle (0 at maximum light).</param>
public readonly record struct VariableLight(double DeltaMagnitude, double DeltaBV = 0, double FlareFlux = 0, double BelowBrightest = 0)
{
    public static readonly VariableLight Steady = new(0);

    /// <summary>Light against the catalog level, as a ratio (2 = twice as bright).</summary>
    public double FluxRatio => System.Math.Pow(10, -0.4 * DeltaMagnitude);
}

/// <summary>
/// A star whose light changes, with a simple model of how. Real stars are messier: these curves keep each kind's
/// shape, size and pace (Algol's ten-hour eclipse every 2.87 days, Mira's 332-day swing of six magnitudes, a red dwarf's
/// flares), and where the timing is known, eclipses and maxima fall on the right dates as seen from Earth.
/// Random events (flares, dips, soot fades) come from a hash of the time, so every screen and every run sees the same
/// ones at the same moment.
/// </summary>
/// <param name="Name">The star's name, used in the info line.</param>
/// <param name="Kind">How its light changes.</param>
public sealed record VariableStar(string Name, VariableKind Kind)
{
    /// <summary>Hipparcos number of the catalog star, for the night sky; null when the catalog lacks it.</summary>
    public string? CatalogId { get; init; }

    /// <summary>Other names a planet or tour list may give the host.</summary>
    public string[] Aliases { get; init; } = [];

    /// <summary>Position on Earth's sky, to recognise an invented star (a tour row with its own ra/dec); NaN when unused.</summary>
    public double RaDeg { get; init; } = double.NaN;
    public double DecDeg { get; init; } = double.NaN;

    /// <summary>V magnitude (from Earth) of the level the catalog draws the star at. Ignored for flares, dips and fades,
    /// whose catalog level is their normal light.</summary>
    public double CatalogV { get; init; }

    /// <summary>V at maximum light (pulsating, eclipsing outside eclipse, semi-regular centre).</summary>
    public double MaxV { get; init; }

    /// <summary>Magnitudes from maximum to minimum (pulsating), the primary eclipse's depth (eclipsing), the half-range
    /// (semi-regular and irregular).</summary>
    public double Amplitude { get; init; }

    public double PeriodDays { get; init; }

    /// <summary>A maximum (pulsating, semi-regular) or the middle of a primary eclipse (eclipsing) as seen from Earth,
    /// in days since J2000.0 (JD − 2451545).</summary>
    public double EpochDays { get; init; }

    /// <summary>Share of the cycle spent brightening (Cepheids rise fast, about a quarter of the cycle).</summary>
    public double RiseFraction { get; init; } = 0.5;

    /// <summary>Depth of the secondary eclipse, half a cycle after the primary.</summary>
    public double SecondaryDepth { get; init; }

    /// <summary>Length of an eclipse, first contact to last, as a share of the period.</summary>
    public double EclipseWidth { get; init; }

    /// <summary>Share of an eclipse spent at full depth (0 for a V-shaped eclipse, ε Aurigae's long flat bottom about 0.6).</summary>
    public double FlatBottom { get; init; }

    /// <summary>
    /// How far, in degrees, a viewer can move round the pair from Earth's line of sight before the eclipses stop:
    /// they only happen for viewers near the orbit plane. Depth fades to 0 at this angle.
    /// </summary>
    public double ViewToleranceDeg { get; init; } = 180;

    /// <summary>B−V change at minimum light: pulsating stars are coolest, so reddest, when faint.</summary>
    public double ColorSwing { get; init; }

    /// <summary>Flares a day at least 0.1 mag strong in V (stronger ones are rarer: N(&gt;A) ∝ A^−1.3).</summary>
    public double FlareRatePerDay { get; init; }

    /// <summary>The strongest flare it gets, in magnitudes.</summary>
    public double MaxFlare { get; init; }

    /// <summary>Second, slower wave of a semi-regular star.</summary>
    public double LongPeriodDays { get; init; }
    public double LongAmplitude { get; init; }

    /// <summary>Pace of irregular wandering, dips or soot fades (days between changes).</summary>
    public double TimescaleDays { get; init; }

    /// <summary>The most it gets brighter than its catalog level, so a star the catalog lists too faint to see can still
    /// show up at its brightest (χ Cygni, R Leonis, a flaring red dwarf).</summary>
    public double MaxBrightening => Kind switch
    {
        VariableKind.Flare => MaxFlare,
        VariableKind.Pulsating or VariableKind.Eclipsing => System.Math.Max(0, CatalogV - MaxV),
        VariableKind.SemiRegular => System.Math.Max(0, CatalogV - MaxV) + Amplitude + LongAmplitude,
        VariableKind.Irregular => Amplitude,
        _ => 0,
    };

    /// <summary>True when the star varies the same way whoever looks: everything but eclipses.</summary>
    public bool SeenFromAnywhere => Kind != VariableKind.Eclipsing;

    /// <summary>
    /// The light at time <paramref name="tDays"/> (days since J2000.0, on Earth's clock: shift it by the light-time
    /// difference first, see <see cref="VariableView"/>).
    /// </summary>
    /// <param name="eclipseScale">Share of the eclipse depth this viewer sees (1 from Earth's direction).</param>
    public VariableLight Light(double tDays, double eclipseScale = 1)
    {
        switch (Kind)
        {
            case VariableKind.Pulsating:
            {
                double f = PulseShape(Phase(tDays), RiseFraction);
                double below = Amplitude * f;
                return new VariableLight(MaxV + below - CatalogV, ColorSwing * f, 0, below);
            }
            case VariableKind.Eclipsing:
            {
                double phase = Phase(tDays); // 0 = mid primary eclipse
                double dip = Amplitude * EclipseShape(phase) + SecondaryDepth * EclipseShape(phase - 0.5);
                double below = dip * System.Math.Clamp(eclipseScale, 0, 1);
                return new VariableLight(MaxV + below - CatalogV, 0, 0, below);
            }
            case VariableKind.SemiRegular:
            {
                double wave = System.Math.Sin(2 * System.Math.PI * Phase(tDays));
                double slow = LongPeriodDays > 0 ? System.Math.Sin(2 * System.Math.PI * (tDays - EpochDays) / LongPeriodDays) : 0;
                double rough = 2 * ValueNoise(tDays / System.Math.Max(TimescaleDays, 1)) - 1;
                // Sine peaks are maxima, so faint is −sin.
                double m = MaxV + Amplitude * (1 - wave) + LongAmplitude * (1 - slow) + 0.25 * Amplitude * rough;
                double below = m - MaxV;
                double span = 2 * (Amplitude + LongAmplitude);
                return new VariableLight(m - CatalogV, span > 0 ? ColorSwing * below / span : 0, 0, below);
            }
            case VariableKind.Irregular:
            {
                double n = 2 * ValueNoise(tDays / TimescaleDays) - 1;
                return new VariableLight(Amplitude * n, 0, 0, Amplitude * (1 + n));
            }
            case VariableKind.Flare:
            {
                double extra = FlareFlux(tDays);
                if (extra <= 0) return VariableLight.Steady;
                // A flare is hot, about 10 000 K: its light is white-blue whatever the star's colour.
                double share = extra / (1 + extra);
                return new VariableLight(-2.5 * System.Math.Log10(1 + extra), -1.6 * share, extra);
            }
            case VariableKind.Dipping:
            {
                double keep = DipTransmission(tDays);
                double dm = -2.5 * System.Math.Log10(keep);
                return new VariableLight(dm, 0, 0, dm);
            }
            case VariableKind.Fading:
            {
                double dm = SootFade(tDays);
                return new VariableLight(dm, 0.06 * dm, 0, dm);
            }
            default:
                return VariableLight.Steady;
        }
    }

    /// <summary>Where in its cycle the star is at <paramref name="tDays"/>, 0 to 1 (0 = maximum, or mid primary eclipse).</summary>
    public double Phase(double tDays)
    {
        if (PeriodDays <= 0) return 0;
        double p = (tDays - EpochDays) / PeriodDays;
        return p - System.Math.Floor(p);
    }

    /// <summary>
    /// 0 at maximum light, 1 at minimum: a smooth fall over (1 − rise) of the cycle, then a smooth climb back.
    /// </summary>
    public static double PulseShape(double phase, double riseFraction)
    {
        double r = System.Math.Clamp(riseFraction, 0.05, 0.95);
        double fall = 1 - r;
        double u = phase < fall ? phase / fall : 1 - (phase - fall) / r;
        return 0.5 - 0.5 * System.Math.Cos(System.Math.PI * u);
    }

    /// <summary>0 outside eclipse, 1 at full depth, for a phase measured from mid-eclipse (any sign, any number of cycles).</summary>
    private double EclipseShape(double phase)
    {
        if (EclipseWidth <= 0) return 0;
        phase -= System.Math.Round(phase);
        double half = EclipseWidth / 2;
        double x = System.Math.Abs(phase);
        if (x >= half) return 0;
        double flat = half * System.Math.Clamp(FlatBottom, 0, 0.95);
        if (x <= flat) return 1;
        double u = (x - flat) / (half - flat); // 0 at the start of full depth, 1 at first or last contact
        // Rounded at the bottom, sharp at contact, like a limb-darkened disc sliding over another.
        return 1 - System.Math.Pow(u, 1.6);
    }

    // ---- random events -----------------------------------------------------

    /// <summary>A flare's length and rise per strength: a 0.1 mag flare fades over about 3 minutes, a 3 mag one over 23.</summary>
    private const double FlareBinDays = 1.0 / 24, FlareBaseDecayDays = 3.0 / 1440, FlareSlope = 1.3;

    /// <summary>Extra light from flares at <paramref name="tDays"/>, as a share of the quiet star's light.</summary>
    public double FlareFlux(double tDays)
    {
        if (FlareRatePerDay <= 0) return 0;
        double chance = System.Math.Min(0.9, FlareRatePerDay * FlareBinDays);
        long now = (long)System.Math.Floor(tDays / FlareBinDays);
        double extra = 0;
        for (long bin = now - 6; bin <= now; bin++)
        {
            var rng = new EventRandom(Seed, bin);
            if (rng.Next() >= chance) continue;
            double start = (bin + rng.Next()) * FlareBinDays;
            double dt = tDays - start;
            if (dt < 0) continue;
            double mag = System.Math.Min(MaxFlare, 0.1 * System.Math.Pow(System.Math.Max(rng.Next(), 1e-9), -1 / FlareSlope));
            double peak = System.Math.Pow(10, 0.4 * mag) - 1;
            double decay = FlareBaseDecayDays * System.Math.Pow(mag / 0.1, 0.6);
            double rise = 0.12 * decay;
            extra += dt < rise
                ? peak * System.Math.Sin(0.5 * System.Math.PI * dt / rise)
                : peak * (0.85 * System.Math.Exp(-(dt - rise) / decay) + 0.15 * System.Math.Exp(-(dt - rise) / (4 * decay)));
        }
        return extra;
    }

    /// <summary>Share of the light that gets through Tabby's Star's dips at <paramref name="tDays"/> (1 = no dip).</summary>
    private double DipTransmission(double tDays)
    {
        double bin = TimescaleDays;
        long now = (long)System.Math.Floor(tDays / bin);
        double keep = 1;
        for (long b = now - 2; b <= now + 1; b++)
        {
            var rng = new EventRandom(Seed, b);
            if (rng.Next() >= 0.18) continue;
            double centre = (b + rng.Next()) * bin;
            double depth = 0.005 * System.Math.Pow(Amplitude / 0.005, rng.Next() * rng.Next()); // most dips shallow
            double width = 0.4 + 4 * rng.Next(); // days
            double x = tDays - centre;
            double sigma = width * (x < 0 ? 0.35 : 0.6); // in faster than out
            keep *= 1 - depth * System.Math.Exp(-0.5 * x * x / (sigma * sigma));
        }
        return keep;
    }

    /// <summary>How many magnitudes a soot cloud takes off at <paramref name="tDays"/> (R Coronae Borealis).</summary>
    private double SootFade(double tDays)
    {
        double bin = TimescaleDays;
        long now = (long)System.Math.Floor(tDays / bin);
        double worst = 0;
        for (long b = now - 2; b <= now; b++)
        {
            var rng = new EventRandom(Seed, b);
            if (rng.Next() >= 0.45) continue;
            double start = (b + rng.Next()) * bin;
            double depth = Amplitude * (0.4 + 0.6 * rng.Next());
            double drop = 15 + 25 * rng.Next(), hold = 10 + 60 * rng.Next(), recover = 120 + 250 * rng.Next();
            double dt = tDays - start;
            double dm = dt < 0 ? 0
                : dt < drop ? depth * System.Math.Sin(0.5 * System.Math.PI * dt / drop)
                : dt < drop + hold ? depth
                : dt < drop + hold + recover ? depth * (1 - (dt - drop - hold) / recover)
                : 0;
            worst = System.Math.Max(worst, dm);
        }
        return worst;
    }

    /// <summary>Smooth noise, 0 to 1, with a new value at every whole <paramref name="x"/>.</summary>
    private double ValueNoise(double x)
    {
        long i = (long)System.Math.Floor(x);
        double f = x - i, s = f * f * (3 - 2 * f);
        double a = new EventRandom(Seed, i).Next(), b = new EventRandom(Seed, i + 1).Next();
        return a + (b - a) * s;
    }

    private ulong Seed => StableHash(Name);

    /// <summary>FNV-1a: string.GetHashCode changes from run to run, and every monitor's process must agree.</summary>
    private static ulong StableHash(string s)
    {
        ulong h = 14695981039346656037;
        foreach (char c in s) { h ^= c; h *= 1099511628211; }
        return h;
    }

    /// <summary>A few uniform numbers from a seed and a time slot (SplitMix64).</summary>
    private struct EventRandom(ulong seed, long slot)
    {
        private ulong _state = seed ^ ((ulong)slot * 0x9E3779B97F4A7C15UL);

        public double Next()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }
    }

    // ---- words for the info line ---------------------------------------------

    /// <summary>One line on what the star is doing now, for the info overlay.</summary>
    public string Describe(VariableLight light)
    {
        double pctOfBrightest = 100 * System.Math.Pow(10, -0.4 * light.BelowBrightest);
        string now = pctOfBrightest >= 99.5 ? "at its brightest" : $"now {Percent(pctOfBrightest)} of its brightest";
        return Kind switch
        {
            VariableKind.Pulsating => $"{Name} pulsates every {Days(PeriodDays)}: {now}",
            VariableKind.Eclipsing => $"{Name} is an eclipsing pair ({Days(PeriodDays)} cycle): {now}",
            VariableKind.SemiRegular => $"{Name} is a semi-regular variable (about {Days(PeriodDays)}): {now}",
            VariableKind.Irregular => $"{Name} varies irregularly over years: {now}",
            VariableKind.Flare => light.FlareFlux >= 0.05
                ? $"{Name} is flaring: {1 + light.FlareFlux:0.0}× its usual light"
                : $"{Name} is a flare star: quiet at the moment",
            VariableKind.Dipping => light.BelowBrightest >= 0.005
                ? $"{Name} is in one of its unexplained dips: {Percent(pctOfBrightest)} of its usual light"
                : $"{Name} dims without warning, by up to a fifth: steady at the moment",
            VariableKind.Fading => light.BelowBrightest >= 0.05
                ? $"{Name} is hidden behind its own soot: {Percent(pctOfBrightest)} of its usual light"
                : $"{Name} fades when it puffs out soot: clear at the moment",
            _ => Name,
        };
    }

    private static string Percent(double p) => p >= 10 ? $"{p:0}%" : p >= 1 ? $"{p:0.#}%" : $"{p:0.##}%";

    private static string Days(double d) => d < 1 ? $"{d * 24:0.#} hours" : d < 1000 ? $"{d:0.##} days" : $"{d / 365.25:0.#} years";

    // ---- matching --------------------------------------------------------------

    /// <summary>True when the host called <paramref name="hostName"/> at this position is this star.</summary>
    public bool Matches(string hostName, double raDeg, double decDeg)
    {
        string host = Normalize(hostName);
        if (host == Normalize(Name) || Aliases.Any(a => Normalize(a) == host)) return true;
        if (CatalogId is not null && host == "hip" + CatalogId) return true;
        if (double.IsNaN(RaDeg)) return false;
        var a = Equatorial.ToCartesian(RaDeg, DecDeg, 1);
        var b = Equatorial.ToCartesian(raDeg, decDeg, 1);
        return Vector3d.Dot(a, b) > System.Math.Cos(0.02 * Units.Deg);
    }

    private static string Normalize(string name) =>
        new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

/// <summary>
/// A variable star as one viewer sees it: its clock shifted by the difference in light travel time from Earth's (a
/// star 100 light-years away seen from 10 light-years nearer is ten years further on), and its eclipses scaled by how
/// close the viewer is to the pair's orbit plane.
/// </summary>
/// <param name="DelayDays">How much later the viewer sees each event than Earth does (negative: earlier).</param>
/// <param name="EclipseScale">Share of the eclipse depth the viewer sees: 1 near Earth's line of sight, 0 far off it.</param>
public sealed record VariableView(VariableStar Star, double DelayDays, double EclipseScale = 1)
{
    public VariableLight At(double tDays) => Star.Light(tDays - DelayDays, EclipseScale);
}

/// <summary>
/// Well-known variable stars, and the rule for ordinary red dwarfs (most of which flare). Periods, ranges and epochs from
/// the General Catalogue of Variable Stars (GCVS) and AAVSO unless noted; epochs are JD − 2451545.
/// </summary>
public static class VariableStars
{
    /// <summary>Light travel time per parsec, in days.</summary>
    public const double DaysPerParsec = 1191.5;

    private static readonly VariableStar[] All =
    [
        // ---- eclipsing pairs (night sky only: a planet of the pair sees its own eclipses, from KnownBinaries) ----
        // Algol, the "Demon Star": a dim orange subgiant hides most of the bright B star for about ten hours every 2.87 days.
        new("Algol", VariableKind.Eclipsing)
        {
            CatalogId = "14576", Aliases = ["Beta Persei", "bet Per"], CatalogV = 2.09, MaxV = 2.09, Amplitude = 1.27,
            PeriodDays = 2.8673043, EpochDays = 2445641.5135 - 2451545, EclipseWidth = 0.14, SecondaryDepth = 0.06,
            ViewToleranceDeg = 16,
        },
        // β Lyrae: two stars so close they are pulled into eggs, one buried in a thick disk; the light never stops changing.
        // Epoch approximate (period lengthens by 19 s a year).
        new("Sheliak", VariableKind.Eclipsing)
        {
            CatalogId = "92420", Aliases = ["Beta Lyrae", "bet Lyr"], CatalogV = 3.52, MaxV = 3.30, Amplitude = 1.05,
            PeriodDays = 12.9414, EpochDays = 2455434.88 - 2451545, EclipseWidth = 1.0, SecondaryDepth = 0.45,
            ViewToleranceDeg = 20,
        },
        // ε Aurigae: half hidden for two years every 27 by a dark disk (mid-eclipse August 2010).
        new("Epsilon Aurigae", VariableKind.Eclipsing)
        {
            CatalogId = "23416", Aliases = ["Almaaz", "eps Aur"], CatalogV = 3.03, MaxV = 2.98, Amplitude = 0.75,
            PeriodDays = 9896, EpochDays = 2455413 - 2451545, EclipseWidth = 0.074, FlatBottom = 0.6, ViewToleranceDeg = 3,
        },

        // ---- long-period pulsators (Miras) ----
        new("Mira", VariableKind.Pulsating)
        {
            CatalogId = "10826", Aliases = ["Omicron Ceti", "omi Cet"], CatalogV = 6.47, MaxV = 3.4, Amplitude = 5.9,
            PeriodDays = 331.96, EpochDays = 2444839 - 2451545, RiseFraction = 0.38, ColorSwing = 0.5,
        },
        new("Chi Cygni", VariableKind.Pulsating)
        {
            CatalogId = "97629", Aliases = ["chi Cyg"], CatalogV = 7.91, MaxV = 4.8, Amplitude = 8.6,
            PeriodDays = 408.05, EpochDays = 2442140 - 2451545, RiseFraction = 0.41, ColorSwing = 0.5,
        },
        new("R Leonis", VariableKind.Pulsating)
        {
            CatalogId = "48036", Aliases = ["R Leo"], CatalogV = 10.35, MaxV = 5.8, Amplitude = 4.6,
            PeriodDays = 309.95, EpochDays = 2444164 - 2451545, RiseFraction = 0.43, ColorSwing = 0.5,
        },
        // R Hydrae: its period has shrunk from 500 to 380 days in three centuries. Phase approximate.
        new("R Hydrae", VariableKind.Pulsating)
        {
            CatalogId = "65835", Aliases = ["R Hya"], CatalogV = 6.40, MaxV = 4.8, Amplitude = 5.0,
            PeriodDays = 380, EpochDays = 0, RiseFraction = 0.49, ColorSwing = 0.5,
        },
        // R Doradus: the star with the largest face in our sky after the Sun. Semi-regular; phase approximate.
        new("R Doradus", VariableKind.Pulsating)
        {
            CatalogId = "21479", Aliases = ["R Dor"], CatalogV = 5.59, MaxV = 4.9, Amplitude = 1.5,
            PeriodDays = 338, EpochDays = 0, RiseFraction = 0.5, ColorSwing = 0.2,
        },

        // ---- Cepheids and RR Lyrae: the standard candles ----
        new("Delta Cephei", VariableKind.Pulsating)
        {
            CatalogId = "110991", Aliases = ["del Cep"], CatalogV = 4.07, MaxV = 3.48, Amplitude = 0.89,
            PeriodDays = 5.366249, EpochDays = 2436075.445 - 2451545, RiseFraction = 0.25, ColorSwing = 0.3,
        },
        new("Eta Aquilae", VariableKind.Pulsating)
        {
            CatalogId = "97804", Aliases = ["eta Aql"], CatalogV = 3.87, MaxV = 3.48, Amplitude = 0.91,
            PeriodDays = 7.176641, EpochDays = 2436084.656 - 2451545, RiseFraction = 0.32, ColorSwing = 0.3,
        },
        new("Mekbuda", VariableKind.Pulsating)
        {
            CatalogId = "34088", Aliases = ["Zeta Geminorum", "zet Gem"], CatalogV = 4.01, MaxV = 3.62, Amplitude = 0.56,
            PeriodDays = 10.15073, EpochDays = 2443805.927 - 2451545, RiseFraction = 0.48, ColorSwing = 0.2,
        },
        // Polaris: a Cepheid whose pulses have nearly died away (a few hundredths of a magnitude).
        new("Polaris", VariableKind.Pulsating)
        {
            CatalogId = "11767", Aliases = ["alf UMi"], CatalogV = 1.97, MaxV = 1.95, Amplitude = 0.04,
            PeriodDays = 3.9696, EpochDays = 2428260.727 - 2451545, RiseFraction = 0.4,
        },
        new("RR Lyrae", VariableKind.Pulsating)
        {
            CatalogId = "95497", Aliases = ["RR Lyr"], CatalogV = 7.92, MaxV = 7.06, Amplitude = 1.06,
            PeriodDays = 0.56686776, EpochDays = 2442923.4193 - 2451545, RiseFraction = 0.16, ColorSwing = 0.25,
        },

        // ---- red supergiants ----
        // Betelgeuse: a 400-day pulse on a 6-year wave; at its Great Dimming in early 2020 it fell to mag 1.6.
        new("Betelgeuse", VariableKind.SemiRegular)
        {
            CatalogId = "27989", Aliases = ["alf Ori"], CatalogV = 0.45, MaxV = 0.2, Amplitude = 0.2,
            PeriodDays = 400, EpochDays = 2458000 - 2451545, LongPeriodDays = 2100, LongAmplitude = 0.15,
            TimescaleDays = 90, ColorSwing = 0.15,
        },
        new("Antares", VariableKind.SemiRegular)
        {
            CatalogId = "80763", Aliases = ["alf Sco"], CatalogV = 1.06, MaxV = 0.75, Amplitude = 0.15,
            PeriodDays = 1650, EpochDays = 0, TimescaleDays = 120, ColorSwing = 0.1,
        },

        // ---- slow and irregular ----
        new("Gamma Cassiopeiae", VariableKind.Irregular)
        {
            CatalogId = "4427", Aliases = ["Cih", "gam Cas"], Amplitude = 0.35, TimescaleDays = 1500,
        },
        new("P Cygni", VariableKind.Irregular)
        {
            CatalogId = "100044", Aliases = ["P Cyg"], Amplitude = 0.15, TimescaleDays = 200,
        },
        new("Eta Carinae", VariableKind.Irregular)
        {
            Aliases = ["eta Car"], RaDeg = 161.2648, DecDeg = -59.6845, Amplitude = 0.3, TimescaleDays = 900,
        },

        // ---- strange ones ----
        // Tabby's (Boyajian's) Star: dips of up to 22% lasting days, at no regular interval, still argued over.
        new("Tabby's Star", VariableKind.Dipping)
        {
            Aliases = ["Boyajian's Star", "KIC 8462852"], RaDeg = 301.5644, DecDeg = 44.4569, Amplitude = 0.22, TimescaleDays = 12,
        },
        // R Coronae Borealis: every few years soot condenses in front of it and it fades by up to 8 magnitudes for months.
        new("R Coronae Borealis", VariableKind.Fading)
        {
            CatalogId = "77442", Aliases = ["R CrB"], RaDeg = 237.1434, DecDeg = 28.1568, Amplitude = 7, TimescaleDays = 500,
        },

        // ---- flare stars ----
        // Proxima Centauri: in March 2016 a superflare made it briefly bright enough to see without a telescope from Earth.
        new("Proxima Centauri", VariableKind.Flare)
        {
            CatalogId = "70890", Aliases = ["Proxima Cen", "V645 Cen", "alf Cen C"], FlareRatePerDay = 8, MaxFlare = 4,
        },
        new("TRAPPIST-1", VariableKind.Flare) { Aliases = ["2MASS J23062928-0502285"], RaDeg = 346.6264, DecDeg = -5.0435, FlareRatePerDay = 3, MaxFlare = 3.5 },
        new("AU Microscopii", VariableKind.Flare) { CatalogId = "102409", Aliases = ["AU Mic"], FlareRatePerDay = 6, MaxFlare = 1.5 },
        new("YZ Ceti", VariableKind.Flare) { Aliases = ["YZ Cet", "GJ 54.1"], RaDeg = 18.1331, DecDeg = -16.9962, FlareRatePerDay = 4, MaxFlare = 3 },
        new("UV Ceti", VariableKind.Flare) { Aliases = ["UV Cet", "Gliese 65 B", "Luyten 726-8 B"], RaDeg = 24.7592, DecDeg = -17.9503, FlareRatePerDay = 10, MaxFlare = 4.5 },
        new("Wolf 359", VariableKind.Flare) { Aliases = ["CN Leonis", "CN Leo"], RaDeg = 164.1203, DecDeg = 7.0147, FlareRatePerDay = 8, MaxFlare = 3.5 },
        new("EV Lacertae", VariableKind.Flare) { CatalogId = "112460", Aliases = ["EV Lac"], FlareRatePerDay = 8, MaxFlare = 3 },
        new("YZ Canis Minoris", VariableKind.Flare) { CatalogId = "37766", Aliases = ["YZ CMi"], FlareRatePerDay = 6, MaxFlare = 3 },
        new("EQ Pegasi", VariableKind.Flare) { CatalogId = "116132", Aliases = ["EQ Peg"], FlareRatePerDay = 5, MaxFlare = 2.5 },
        // Barnard's Star: old and quiet, but it still flares now and then.
        new("Barnard's Star", VariableKind.Flare) { CatalogId = "87937", Aliases = ["Barnard's star", "V2500 Oph"], FlareRatePerDay = 0.4, MaxFlare = 1 },
    ];

    private static readonly Dictionary<string, VariableStar> ById =
        All.Where(v => v.CatalogId is not null).ToDictionary(v => v.CatalogId!);

    public static IReadOnlyList<VariableStar> Known => All;

    /// <summary>
    /// True for a red dwarf, which as a rule flares (old ones less, but the catalogs don't give ages): an M dwarf, B−V
    /// 1.4 or redder and absolute V 8.5 or fainter. Red giants are as red but far brighter.
    /// </summary>
    public static bool IsRedDwarf(double absoluteV, double colorBV) => colorBV >= 1.4 && absoluteV >= 8.5;

    /// <summary>An ordinary red dwarf's flares: a couple a day of 0.1 mag, a strong one now and then.</summary>
    public static VariableStar RedDwarf(string name) => new(name, VariableKind.Flare) { FlareRatePerDay = 2, MaxFlare = 2 };

    /// <summary>The variable a catalog star is, or null for a steady one.</summary>
    public static VariableStar? ForCatalogStar(Star star) =>
        ById.TryGetValue(star.Id, out var v) ? v
        : IsRedDwarf(star.AbsoluteMagnitude, star.ColorBV) ? RedDwarf(star.Name ?? "HIP " + star.Id)
        : null;

    /// <summary>
    /// How a planet of <paramref name="system"/> sees its host vary, or null when it doesn't. Eclipsing pairs are left
    /// out: a planet circling the pair sees its own eclipses (<see cref="KnownBinaries"/>), not Earth's.
    /// </summary>
    public static VariableView? ForHost(ExoplanetSystem system, double hostAbsoluteV, double hostColorBV)
    {
        var known = All.FirstOrDefault(v => v.Matches(system.HostName, system.RaDeg, system.DecDeg));
        if (known is { SeenFromAnywhere: false }) return null;
        var star = known ?? (IsRedDwarf(hostAbsoluteV, hostColorBV) ? RedDwarf(system.HostName) : null);
        return star is null ? null : FromItsSystem(star, system);
    }

    /// <summary>
    /// A star of <paramref name="system"/> as its planet sees it: each change as it happens, where Earth sees it a
    /// light-travel time later.
    /// </summary>
    public static VariableView FromItsSystem(VariableStar star, ExoplanetSystem system) =>
        new(star, -system.DistanceParsecs * DaysPerParsec);

    /// <summary>The most any star here brightens past its catalog level, to know which faint catalog stars to check.</summary>
    public static readonly double LargestBrightening = All.Max(v => v.MaxBrightening) is var m && m > 2 ? m : 2;

    /// <summary>How a viewer at <paramref name="viewer"/> sees <paramref name="variable"/> at <paramref name="star"/> (both heliocentric, pc).</summary>
    public static VariableView View(VariableStar variable, Vector3d star, Vector3d viewer)
    {
        var fromViewer = star - viewer;
        double dViewer = fromViewer.Length, dEarth = star.Length;
        double scale = 1;
        if (!variable.SeenFromAnywhere && dViewer > 0 && dEarth > 0)
        {
            double angle = System.Math.Acos(System.Math.Clamp(Vector3d.Dot(fromViewer / dViewer, star / dEarth), -1, 1)) / Units.Deg;
            scale = System.Math.Clamp(1 - angle / variable.ViewToleranceDeg, 0, 1);
        }
        return new VariableView(variable, (dViewer - dEarth) * DaysPerParsec, scale);
    }
}

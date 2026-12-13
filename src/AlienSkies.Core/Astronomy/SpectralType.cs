using System.Globalization;
using System.Text.RegularExpressions;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// Turns an MK spectral type such as "G2V", "M5.5V" or "K1III" into the absolute V magnitude and B−V colour a catalog
/// row would carry, so a star that isn't in the catalog (an invented one from a tour list) can be drawn and estimated
/// like any other. Values are typical ones, interpolated within each luminosity class: main sequence after Pecaut &amp;
/// Mamajek (2013), giants after Schmidt-Kaler (1982), rounded. Good enough to colour a sun and size its habitable zone.
/// </summary>
public static partial class SpectralType
{
    // Index along the sequence: O0 = 0, B0 = 10, A0 = 20, F0 = 30, G0 = 40, K0 = 50, M0 = 60, M9 = 69.
    private static ReadOnlySpan<double> DwarfIndex => [5, 10, 13, 15, 18, 20, 25, 30, 35, 40, 42, 45, 50, 55, 60, 62, 63, 64, 65, 66, 68, 69];
    private static ReadOnlySpan<double> DwarfMv => [-5.1, -3.9, -1.9, -1.1, 0.0, 1.11, 1.95, 2.51, 3.40, 4.39, 4.79, 5.10, 5.86, 7.25, 8.91, 10.25, 11.15, 12.8, 14.3, 16.6, 18.7, 19.6];
    private static ReadOnlySpan<double> DwarfBV => [-0.32, -0.30, -0.20, -0.16, -0.10, 0.00, 0.17, 0.30, 0.44, 0.59, 0.65, 0.68, 0.82, 1.15, 1.42, 1.50, 1.54, 1.65, 1.83, 2.00, 2.10, 2.10];

    private static ReadOnlySpan<double> GiantIndex => [5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 69];
    private static ReadOnlySpan<double> GiantMv => [-5.5, -5.0, -2.2, -0.6, 0.3, 0.6, 0.9, 0.9, 0.8, 0.7, -0.2, -0.4, -0.8, -0.5];
    private static ReadOnlySpan<double> GiantBV => [-0.32, -0.29, -0.16, -0.02, 0.15, 0.30, 0.43, 0.65, 0.86, 1.00, 1.50, 1.56, 1.63, 1.65];

    [GeneratedRegex(@"^\s*([OBAFGKM])\s*(\d(?:\.\d+)?)?\s*(Iab|Ia|Ib|III|II|IV|V|I)?", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    /// <summary>
    /// Absolute V and B−V for a spectral type. The letter is required (O B A F G K M); the subtype defaults to 5 and the
    /// luminosity class to V (main sequence). Returns false for anything else, such as white dwarfs or brown dwarfs.
    /// </summary>
    public static bool TryEstimate(string? type, out double absoluteV, out double colorBV)
    {
        absoluteV = colorBV = 0;
        var m = Pattern().Match(type ?? "");
        if (!m.Success) return false;

        double index = "OBAFGKM".IndexOf(char.ToUpperInvariant(m.Groups[1].Value[0])) * 10
            + (m.Groups[2].Success ? double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 5);
        string cls = m.Groups[3].Success ? m.Groups[3].Value.ToUpperInvariant() : "V";

        double dwarfV = Interpolate(DwarfIndex, DwarfMv, index), dwarfBV = Interpolate(DwarfIndex, DwarfBV, index);
        double giantV = Interpolate(GiantIndex, GiantMv, index), giantBV = Interpolate(GiantIndex, GiantBV, index);
        (absoluteV, colorBV) = cls switch
        {
            "V" => (dwarfV, dwarfBV),
            "IV" => ((dwarfV + giantV) / 2, (dwarfBV + giantBV) / 2),
            "III" => (giantV, giantBV),
            "II" => (giantV - 2.5, giantBV),
            _ => (-6.5, giantBV), // supergiants: I, Ia, Iab, Ib
        };
        return true;
    }

    private static double Interpolate(ReadOnlySpan<double> xs, ReadOnlySpan<double> ys, double x)
    {
        if (x <= xs[0]) return ys[0];
        for (int i = 1; i < xs.Length; i++)
            if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
        return ys[^1];
    }
}

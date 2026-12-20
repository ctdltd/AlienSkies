using System.ComponentModel;
using AlienSkies.Core.Astronomy;

namespace AlienSkies.Core.Catalog;

/// <summary>
/// Short notes about a planet for pick-lists: "Kepler-16 b (circumbinary, gas giant)". Derived from the catalog values
/// with the same rules the sky uses (a planet closer than 0.1 AU is treated as tidally locked), so they are estimates,
/// not archive flags.
/// </summary>
public static class PlanetLabels
{
    /// <summary>
    /// Sunlight, in Earth's, at the edges of the optimistic habitable zone ("recent Venus" to "early Mars",
    /// Kopparapu et al. 2013). Wide enough for red dwarfs, whose edges sit at lower fluxes than the Sun's.
    /// </summary>
    private const double HabitableInnerFlux = 1.5, HabitableOuterFlux = 0.3;

    public static IReadOnlyList<string> For(ExoplanetSystem planet)
    {
        var labels = new List<string>();
        var binary = KnownBinaries.CircumbinaryFor(planet.HostName);
        bool circumbinary = binary is not null;
        if (circumbinary) labels.Add("circumbinary");
        else if (IsComponentOfMultipleStar(planet.HostName)) labels.Add("binary star");

        double? a = planet.SemiMajorAxisAu
            ?? (planet.OrbitalPeriodDays is double p ? PlanetConfig.KeplerSemiMajorAxisAu(p, planet.CentralMassSolar) : null);
        if (a is double close && close < 0.1) labels.Add("tidally locked");

        double? luminosity = BrownDwarfs.HostFor(planet) is { } dwarf ? dwarf.LuminositySolar // mass–luminosity stops at stars
            : binary is not null
            ? MassLuminosity(binary.Primary.MassSolar) + MassLuminosity(binary.Secondary.MassSolar)
            : planet.HostMassSolar is double m && m > 0 ? MassLuminosity(m)
            : planet.HostApparentV is not null ? StellarEstimates.LuminositySolar(planet.HostAbsoluteV, planet.HostColorBVOrEstimate)
            : null;
        if (a is double au && au > 0 && luminosity is double lum)
        {
            double flux = lum / (au * au);
            if (flux is >= HabitableOuterFlux and <= HabitableInnerFlux) labels.Add("habitable zone");
        }

        if (planet.PlanetRadiusEarth is double r)
        {
            if (r is >= 0.8 and <= 1.25) labels.Add("Earth-sized");
            else if (r >= 6) labels.Add("gas giant");
        }

        if (planet.Eccentricity is >= 0.4) labels.Add("eccentric orbit");
        return labels;
    }

    /// <summary>
    /// Main-sequence mass–luminosity relation, in solar units. The archive's masses are measured, and for red dwarfs
    /// this is far steadier than working back from a V magnitude, which misses most of their (infrared) light.
    /// </summary>
    private static double MassLuminosity(double massSolar) => massSolar switch
    {
        < 0.43 => 0.23 * System.Math.Pow(massSolar, 2.3),
        < 2 => System.Math.Pow(massSolar, 4),
        _ => 1.4 * System.Math.Pow(massSolar, 3.5),
    };

    /// <summary>Labels for one of the user's imaginary planets, without looking its star up.</summary>
    public static IReadOnlyList<string> For(ImaginaryPlanet planet)
    {
        var labels = new List<string>();
        if (!planet.DisplayName.Contains("imaginary", StringComparison.OrdinalIgnoreCase)) labels.Add("imaginary");
        if (planet.IsMoon)
        {
            labels.Add($"moon of {planet.MoonOf.Trim()}");
            return labels;
        }
        bool locked = planet.RotationMode switch
        {
            RotationMode.TidallyLocked => true,
            RotationMode.Free => false,
            _ => planet.OrbitalRadiusAu is > 0 and < 0.1,
        };
        if (locked) labels.Add("tidally locked");
        if (planet.OrbitalRadiusAu == 0) labels.Add("habitable zone"); // placed where it gets Earth's sunlight
        return labels;
    }

    /// <summary>
    /// "Kepler-16 b" + [circumbinary] → "Kepler-16 b (circumbinary)". A name that already ends in brackets gets the
    /// labels inside them: "alf Cen A (hypothetical Earth, binary star)".
    /// </summary>
    public static string Decorate(string name, IReadOnlyList<string> labels)
    {
        if (labels.Count == 0) return name;
        string notes = string.Join(", ", labels);
        return name.EndsWith(')') ? $"{name[..^1]}, {notes})" : $"{name} ({notes})";
    }

    /// <summary>Host names like "alf Cen A" or "HD 41004 B" name one star of a multiple system.</summary>
    private static bool IsComponentOfMultipleStar(string hostName)
    {
        var name = hostName.TrimEnd();
        return name.Length > 2 && name[^2] == ' ' && name[^1] is 'A' or 'B' or 'C';
    }
}

/// <summary>
/// A TypeConverter whose standard values have a fuller text to show in a pick-list than the value that is saved
/// (the planet name). Hosts that build their own lists (the Windows drop-down, the Android picker) show this text.
/// </summary>
public interface IDescribesStandardValues
{
    string Describe(ITypeDescriptorContext? context, string value);
}

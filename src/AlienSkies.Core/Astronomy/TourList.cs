using System.Globalization;
using System.Text;
using AlienSkies.Core.Catalog;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A tour list: a CSV file of imaginary planets that tour mode visits in order, looping back to the top.
/// <code>
/// star,planet,orbit_au,period_days,eccentricity,inclination,day_hours,tilt,locked,ra,dec,distance_ly,spectral_type
/// Tau Ceti,Tau Ceti f
/// HIP 8102,Ceti Prime,0.9,,0.05,60,30,12
/// Nova Kessa,Kessa II,,,,,,,,123.4,-45.6,85,K1V
/// </code>
/// A row with <c>moon_of</c> (a planet's name) is a moon of that planet instead, and needs no star; <c>moon_distance</c>
/// (planet radii), <c>moon_tilt</c> (degrees) and <c>radius</c> (Earth radii) are optional.
/// The header row is required and columns may come in any order; only <c>star</c> is required, and a blank cell means
/// the same default an imaginary planet gets in settings. A star the catalog knows (by name or "HIP n") is used as is;
/// any other star is invented from <c>ra</c>, <c>dec</c> (degrees), <c>distance_ly</c> and <c>spectral_type</c>, which
/// are ignored for catalog stars. A <c>spectral_type</c> of "pulsar", "magnetar" or "neutron star" makes the host a neutron star, and an L, T or Y type a brown dwarf. Blank lines and lines starting with # are skipped. Rows that can't be used are left
/// out and reported in <see cref="Result.Problems"/>; the rest of the file still loads.
/// </summary>
public static class TourList
{
    public sealed record Result(IReadOnlyList<ImaginaryPlanet> Planets, IReadOnlyList<string> Problems);

    private static readonly string[] Known =
    [
        "star", "planet", "orbit_au", "period_days", "eccentricity", "inclination", "day_hours", "tilt", "locked",
        "ra", "dec", "distance_ly", "spectral_type", "radius", "moon_of", "moon_distance", "moon_tilt",
    ];

    public static Result Load(string path, IEnumerable<Star> catalog)
    {
        try
        {
            using var reader = new StreamReader(path);
            return Parse(reader, catalog);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return new Result([], [$"Can't read the tour list {path}: {e.Message}"]);
        }
    }

    public static Result Parse(TextReader reader, IEnumerable<Star> catalog)
    {
        var planets = new List<ImaginaryPlanet>();
        var problems = new List<string>();
        Dictionary<string, int>? columns = null;
        int lineNo = 0;

        for (string? line; (line = reader.ReadLine()) is not null;)
        {
            lineNo++;
            line = Unwrap(line);
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            var cells = SplitCsv(line);

            if (columns is null)
            {
                columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < cells.Count; i++)
                {
                    var name = cells[i].Trim().Replace(' ', '_');
                    if (Array.Exists(Known, k => k.Equals(name, StringComparison.OrdinalIgnoreCase))) columns.TryAdd(name, i);
                    else if (name.Length > 0) problems.Add($"Line {lineNo}: unknown column \"{cells[i].Trim()}\" ignored.");
                }
                if (!columns.ContainsKey("star"))
                {
                    problems.Add($"Line {lineNo}: the header row needs a \"star\" column, e.g. star,planet");
                    return new Result([], problems);
                }
                continue;
            }

            try
            {
                if (Row(cells, columns, catalog) is { } planet) planets.Add(planet);
            }
            catch (FormatException e)
            {
                problems.Add($"Line {lineNo}: {e.Message} Skipped.");
            }
        }

        if (columns is null) problems.Add("The tour list is empty.");
        return new Result(planets, problems);
    }

    /// <summary>One planet from a data row, or null for a row with no star. Throws FormatException with the reason.</summary>
    private static ImaginaryPlanet? Row(List<string> cells, Dictionary<string, int> columns, IEnumerable<Star> catalog)
    {
        string Cell(string column) =>
            columns.TryGetValue(column, out int i) && i < cells.Count ? cells[i].Trim() : "";

        double? Number(string column, double min = double.MinValue, double max = double.MaxValue)
        {
            var text = Cell(column);
            if (text.Length == 0) return null;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v < min || v > max)
                throw new FormatException($"{column} \"{text}\" isn't a number{(min > double.MinValue ? $" from {min} to {max}" : "")}.");
            return v;
        }

        var star = Cell("star");
        var moonOf = Cell("moon_of");
        if (star.Length == 0 && moonOf.Length == 0)
        {
            if (cells.All(c => c.Trim().Length == 0)) return null;
            throw new FormatException("no star (or moon_of planet) given.");
        }

        var planet = new ImaginaryPlanet
        {
            HostStar = star,
            Name = Cell("planet"),
            OrbitalRadiusAu = Number("orbit_au", 0) ?? 0,
            OrbitalPeriodDays = Number("period_days", 0) ?? 0,
            Eccentricity = Number("eccentricity", 0, 0.99) ?? 0,
            RadiusEarth = Number("radius", 0, 30) ?? 0,
            MoonOf = moonOf,
            MoonDistancePlanetRadii = Number("moon_distance", 0) ?? 0,
            MoonInclinationDeg = Number("moon_tilt", -90, 90) ?? 0,
        };
        if (Number("inclination", -180, 180) is { } inc) planet.InclinationDeg = inc;
        if (Number("day_hours") is { } day) planet.RotationPeriodHours = day;
        if (Number("tilt", -180, 180) is { } tilt) planet.ObliquityDeg = tilt;
        planet.RotationMode = Cell("locked").ToLowerInvariant() switch
        {
            "" or "auto" => RotationMode.Auto,
            "yes" or "y" or "true" or "1" or "locked" => RotationMode.TidallyLocked,
            "no" or "n" or "false" or "0" or "free" => RotationMode.Free,
            var other => throw new FormatException($"locked \"{other}\" should be yes, no or auto."),
        };

        // A moon takes its star from its planet, which is looked up when the tour gets there.
        if (moonOf.Length > 0 || Star.Find(catalog, star) is not null) return planet;

        // Not a catalog star: invent it from position and spectral type.
        var ra = Number("ra", 0, 360);
        var dec = Number("dec", -90, 90);
        var ly = Number("distance_ly", 0.01);
        var type = Cell("spectral_type");
        if (ra is null || dec is null || ly is null || type.Length == 0)
            throw new FormatException($"\"{star}\" isn't in the star catalog, so it needs ra, dec, distance_ly and spectral_type.");
        double parsecs = ly.Value / Units.LightYearsPerParsec;
        var position = Equatorial.ToCartesian(ra.Value, dec.Value, parsecs);
        if (IsNeutronStarType(type))
        {
            // The neutron star is the host: a listed one (NeutronStars) brings its own light, mass and spin, others are typical.
            var probe = new ExoplanetSystem("", star, ra.Value, dec.Value, parsecs, null, null, null, null, null, null, null);
            if (NeutronStars.For(probe) is { IsBinary: true } binary)
                throw new FormatException($"\"{star}\" is the ordinary star of the neutron star binary {binary.Name}: give that star's spectral type instead.");
            var ns = NeutronStars.For(probe with { HostIsNeutronStar = true })!;
            return planet.WithInventedStar(new Star(ExoplanetSystem.NeutronStarIdPrefix + star, star, position, ns.AbsoluteV, ns.ColorBV));
        }
        if (BrownDwarfs.IsBrownDwarfType(type) || BrownDwarfs.For(star, ra.Value, dec.Value) is not null)
        {
            // A brown dwarf: a listed one (BrownDwarfs, by name or position) brings its own temperature, size and mass,
            // whatever type the row gives; others are typical for their L, T or Y type.
            var bd = BrownDwarfs.For(star, ra.Value, dec.Value) ?? BrownDwarfs.Typical(star, ra.Value, dec.Value, type)
                ?? throw new FormatException($"spectral_type \"{type}\" is past the end of the brown dwarf sequence (Y4 is the coolest).");
            return planet.WithInventedStar(new Star(BrownDwarfs.IdPrefix + star, star, position, bd.AbsoluteV, bd.ColorBV));
        }
        if (!SpectralType.TryEstimate(type, out double absV, out double bv))
            throw new FormatException($"spectral_type \"{type}\" isn't one I know (use a type like G2V, K1III, M5.5V or T6, or pulsar).");

        return planet.WithInventedStar(new Star("invented:" + star, star, position, absV, bv));
    }

    /// <summary>spectral_type values that make the invented host a neutron star.</summary>
    private static bool IsNeutronStarType(string type) =>
        type.Trim().ToLowerInvariant() is "pulsar" or "psr" or "neutron star" or "neutron_star" or "ns" or "magnetar";

    /// <summary>
    /// A whole line wrapped in one pair of double quotes, as spreadsheets write a line they saw as a single cell
    /// ("star,planet" or "# a comment, with a comma"), is read as the line inside the quotes.
    /// </summary>
    private static string Unwrap(string line)
    {
        var t = line.Trim();
        if (t.Length < 2 || t[0] != '"' || t[^1] != '"') return line;
        var cells = SplitCsv(t);
        return cells.Count == 1 ? cells[0] : line;
    }

    /// <summary>Splits one CSV line; double quotes may wrap a cell that holds commas, and "" inside them is a quote.</summary>
    private static List<string> SplitCsv(string line)
    {
        var cells = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
            else cell.Append(c);
        }
        cells.Add(cell.ToString());
        return cells;
    }
}

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AlienSkies.Rendering;

/// <summary>A tour list file: one in the repository's tours folder on GitHub, or one already downloaded.</summary>
/// <param name="FileName">The file's name, such as <c>binary-stars-tour.csv</c>.</param>
/// <param name="DownloadUrl">Where to fetch it from; null for a downloaded copy GitHub no longer lists.</param>
/// <param name="LocalPath">The downloaded copy, or null if it hasn't been downloaded.</param>
public sealed record OnlineTour(string FileName, string? DownloadUrl, string? LocalPath)
{
    /// <summary>The name shown in pick-lists: <c>binary-stars-tour.csv</c> → "Binary stars", <c>TrekPlanets.csv</c> → "Trek planets".</summary>
    public string Title => OnlineTours.TitleOf(FileName);

    public bool IsDownloaded => LocalPath is not null;

    public override string ToString() => Title;
}

/// <summary>
/// The sample tour lists in the <c>tours</c> folder of the Alien Skies repository on GitHub: lists what's there and
/// downloads one into a local folder, so the settings screens can offer them in a drop-down. The screen saver itself
/// never goes online; only the settings screens call this, and only when the user asks for the list.
/// Nothing is sent but the request for the public folder listing and the file (no account, no identifiers).
/// </summary>
public static class OnlineTours
{
    /// <summary>The GitHub contents API listing of the repository's tours folder on main.</summary>
    public const string ListUrl = "https://api.github.com/repos/ctdltd/AlienSkies/contents/tours?ref=main";

    /// <summary>Where the folder can be browsed by a person.</summary>
    public const string BrowseUrl = "https://github.com/ctdltd/AlienSkies/tree/main/tours";

    /// <summary>Tour files are a few KB; anything far bigger isn't one of ours.</summary>
    public const long MaxBytes = 2 * 1024 * 1024;

    /// <summary>Where downloaded tours are kept on desktop: a <c>tours</c> folder next to settings.json.</summary>
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(SaverSettings.FilePath)!, "tours");

    private static readonly Lazy<HttpClient> Shared = new(() =>
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        // GitHub's API refuses requests without a User-Agent.
        var version = AboutInfo.Version;
        http.DefaultRequestHeaders.UserAgent.TryParseAdd(version.Length > 0 ? $"AlienSkies/{version}" : "AlienSkies");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return http;
    });

    /// <summary>
    /// The tours on GitHub, merged with those already in <paramref name="folder"/>, sorted by title. If GitHub can't
    /// be reached the downloaded ones are still returned, and <paramref name="error"/> says why the rest are missing.
    /// </summary>
    public static async Task<(IReadOnlyList<OnlineTour> Tours, string? Error)> ListAsync(string folder,
        HttpClient? http = null, CancellationToken cancel = default)
    {
        IReadOnlyList<OnlineTour> remote = [];
        string? error = null;
        try
        {
            using var response = await (http ?? Shared.Value).GetAsync(ListUrl, cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                error = response.StatusCode == System.Net.HttpStatusCode.Forbidden
                    ? "GitHub is limiting requests from this network for now; try again in an hour."
                    : $"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}.";
            else
                remote = ParseListing(await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException)
        {
            error = e is TaskCanceledException && !cancel.IsCancellationRequested
                ? "GitHub didn't answer in time."
                : "Couldn't reach GitHub: " + e.Message;
        }
        return (Merge(remote, folder), error);
    }

    /// <summary>
    /// Downloads <paramref name="tour"/> into <paramref name="folder"/> (replacing an older copy) and returns its path.
    /// The file is written only once it has arrived whole, so a failed download leaves the old copy in place.
    /// </summary>
    public static async Task<string> DownloadAsync(OnlineTour tour, string folder,
        HttpClient? http = null, CancellationToken cancel = default)
    {
        if (tour.DownloadUrl is null)
            return tour.LocalPath ?? throw new InvalidOperationException("That tour has no download address.");

        using var response = await (http ?? Shared.Value).GetAsync(tour.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxBytes)
            throw new InvalidDataException($"{tour.FileName} is too big to be a tour list.");

        await using var body = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(chunk, cancel).ConfigureAwait(false)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBytes) throw new InvalidDataException($"{tour.FileName} is too big to be a tour list.");
        }

        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, SafeFileName(tour.FileName));
        string temp = path + ".download";
        await File.WriteAllBytesAsync(temp, buffer.ToArray(), cancel).ConfigureAwait(false);
        File.Move(temp, path, overwrite: true);
        return path;
    }

    /// <summary>The CSV files in a GitHub contents API folder listing.</summary>
    public static IReadOnlyList<OnlineTour> ParseListing(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
        var tours = new List<OnlineTour>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (Text(item, "type") != "file") continue;
            var name = Text(item, "name");
            var url = Text(item, "download_url");
            if (name is null || url is null || !name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) continue;
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
            tours.Add(new OnlineTour(name, url, null));
        }
        return tours;

        static string? Text(JsonElement e, string key) =>
            e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }

    /// <summary>GitHub's tours plus the downloaded copies in <paramref name="folder"/>, one entry per file name.</summary>
    public static IReadOnlyList<OnlineTour> Merge(IReadOnlyList<OnlineTour> remote, string folder)
    {
        var local = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.csv").ToDictionary(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var merged = remote
            .Select(t => t with { LocalPath = local.GetValueOrDefault(SafeFileName(t.FileName)) })
            .ToList();
        foreach (var (name, path) in local)
            if (!merged.Any(t => string.Equals(SafeFileName(t.FileName), name, StringComparison.OrdinalIgnoreCase)))
                merged.Add(new OnlineTour(name, null, path));
        return merged.OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary><c>binary-stars-tour.csv</c> → "Binary stars", <c>TrekPlanets.csv</c> → "Trek planets".</summary>
    public static string TitleOf(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        stem = Regex.Replace(stem, @"[-_ ]?tour$", "", RegexOptions.IgnoreCase);
        stem = Regex.Replace(stem, @"(?<=[a-z0-9])(?=[A-Z])", " "); // TrekPlanets → Trek Planets
        var words = stem.Split(['-', '_', ' '], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return fileName;
        var title = new StringBuilder();
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i];
            // Keep acronyms (WR, TOI) as they are and single letters capital (white-a-stars → White A stars);
            // lower-case the rest after the first word.
            bool acronym = w.Length == 1 || w.All(c => !char.IsLetter(c) || char.IsUpper(c));
            if (w.Length == 1) w = w.ToUpperInvariant();
            if (i > 0) title.Append(' ');
            title.Append(i == 0 ? char.ToUpperInvariant(w[0]) + (acronym ? w[1..] : w[1..].ToLowerInvariant())
                               : acronym ? w : w.ToLowerInvariant());
        }
        return title.ToString();
    }

    /// <summary>The file name with anything that could leave the folder or upset a file system removed.</summary>
    public static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/').Split('/').Last());
        var invalid = Path.GetInvalidFileNameChars().Concat(['<', '>', ':', '"', '|', '?', '*']).ToHashSet();
        name = new string(name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim(' ', '.');
        return name.Length == 0 ? "tour.csv" : name;
    }
}

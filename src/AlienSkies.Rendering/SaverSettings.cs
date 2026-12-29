using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;

namespace AlienSkies.Rendering;

/// <summary>
/// User-facing configuration, edited in a PropertyGrid and stored as JSON in
/// %APPDATA%\AlienSkies\settings.json. Category prefixes keep the grid in a sensible order.
/// </summary>
public sealed class SaverSettings
{
    // ---- Planet ------------------------------------------------------------
    // Windows only: the PropertyGrid drop-down (named by string so this project needs no WinForms reference).
    [Editor("AlienSkies.Screensaver.Settings.PickListEditor, AlienSkies", "System.Drawing.Design.UITypeEditor, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
    [Category("1. Planet"), DisplayName("Planet"), TypeConverter(typeof(PlanetNameConverter))]
    [Description("Planet to stand on: one of yours from Imaginary planets, or any planet in the exoplanet catalog.")]
    public string PlanetName { get; set; } = "alf Cen A (hypothetical Earth)";

    [Category("1. Planet"), DisplayName("Imaginary planets")]
    [Description("Your own made-up planets around any catalog star, each with its own orbit and spin. They appear in the Planet list, and tour mode can visit them.")]
    public List<ImaginaryPlanet> ImaginaryPlanets { get; set; } = [];

    /// <summary>The imaginary planet chosen as <see cref="PlanetName"/>, if any.</summary>
    public ImaginaryPlanet? SelectedImaginaryPlanet() =>
        ImaginaryPlanets.FirstOrDefault(p => p.DisplayName.Equals(PlanetName?.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Keeps the selection on an imaginary planet that was renamed while editing: <paramref name="selected"/> and
    /// <paramref name="oldName"/> are what <see cref="SelectedImaginaryPlanet"/> returned before the edit.
    /// </summary>
    public void FollowRename(ImaginaryPlanet? selected, string? oldName)
    {
        if (selected is not null && ImaginaryPlanets.Contains(selected) &&
            string.Equals(PlanetName?.Trim(), oldName, StringComparison.OrdinalIgnoreCase))
            PlanetName = selected.DisplayName;
    }

    [Category("1. Planet"), DisplayName("Use catalog orbit")]
    [Description("Catalog planets only (imaginary planets have their own orbit). True: orbit values come from the exoplanet catalog, unknowns get defaults. False: use the overrides below.")]
    public bool UseCatalogOrbit { get; set; } = true;

    [Category("1. Planet"), DisplayName("Orbital radius (AU)")]
    [Description("Semi-major axis override. Sets how big and bright the host star looks.")]
    public double OrbitalRadiusAu { get; set; } = 1.0;

    [Category("1. Planet"), DisplayName("Orbital period (days)")]
    [Description("Period override. 0 = derive from Kepler's third law using the host star's mass (recommended: radius and period are not independent).")]
    public double OrbitalPeriodDays { get; set; }

    [Category("1. Planet"), DisplayName("Eccentricity")]
    public double Eccentricity { get; set; }

    [Category("1. Planet"), DisplayName("Inclination (°)")]
    [Description("Orbit tilt relative to Earth's line of sight, archive convention: 0 = face-on to us, 90 = edge-on. Transiting planets are ≈90°, which puts our Sun in their zodiac.")]
    public double InclinationDeg { get; set; } = 90;

    [Category("1. Planet"), DisplayName("Ascending node (°)")]
    [Description("Position angle of the orbit's ascending node on Earth's sky. Almost never measured; 0 is a guess.")]
    public double AscendingNodeDeg { get; set; }

    // ---- Spin --------------------------------------------------------------
    [Category("2. Spin"), DisplayName("Rotation")]
    [Description("Catalog planets only (imaginary planets have their own spin). Tidally locked worlds keep their star fixed in the sky; the stars still wheel past once per orbit.")]
    public RotationMode RotationMode { get; set; } = RotationMode.Auto;

    [Category("2. Spin"), DisplayName("Rotation period (hours)")]
    [Description("Sidereal day length for free-rotating planets. Negative = retrograde.")]
    public double RotationPeriodHours { get; set; } = 24;

    [Category("2. Spin"), DisplayName("Axial tilt (°)")]
    [Description("Obliquity of the spin axis to the orbit normal (Earth 23.44°). Sets which stars are circumpolar and gives seasons.")]
    public double ObliquityDeg { get; set; }

    [Category("2. Spin"), DisplayName("Axial tilt direction (°)")]
    [Description("Which way the axis leans, measured in the orbit plane from the ascending node.")]
    public double ObliquityAzimuthDeg { get; set; }

    // ---- Observer ----------------------------------------------------------
    [Category("3. Observer"), DisplayName("Latitude (°)")]
    public double LatitudeDeg { get; set; } = 30;

    [Category("3. Observer"), DisplayName("Longitude (°)")]
    [Description("On a tidally locked world: 0 = star overhead (permanent noon), 90/270 = terminator (permanent sunset), 180 = permanent night.")]
    public double LongitudeDeg { get; set; }

    // ---- View --------------------------------------------------------------
    [Category("4. View"), DisplayName("Look azimuth (°)")]
    [Description("Compass direction to face: 0 = planet's north, 90 = east, 180 = south.")]
    public double ViewAzimuthDeg { get; set; } = 180;

    [Category("4. View"), DisplayName("Look altitude (°)")]
    public double ViewAltitudeDeg { get; set; } = 25;

    [Category("4. View"), DisplayName("Field of view (°)")]
    public double FieldOfViewDeg { get; set; } = 100;

    [Category("4. View"), DisplayName("Pan across monitors")]
    [Description("Each additional monitor continues the panorama to the right instead of repeating the view.")]
    public bool PanoramaAcrossMonitors { get; set; } = true;

    [Category("4. View"), DisplayName("Limiting magnitude")]
    [Description("Faintest star drawn. 6.5 ≈ dark-sky naked eye; raise it for a richer sky.")]
    public double LimitingMagnitude { get; set; } = 6.5;

    [Category("4. View"), DisplayName("Star size scale")]
    public double StarScale { get; set; } = 1.0;

    [Category("4. View"), DisplayName("Star colour boost")]
    [Description("1 = true star colours (black-body, subtle: the Sun is nearly white). Higher values (up to 3) exaggerate the tints the way long-exposure photos do; 0 = white.")]
    public double ColorBoost { get; set; } = 1.5;

    [Category("4. View"), DisplayName("Atmosphere / daylight")]
    [Description("Brighten the sky and wash out stars when the host star is up. Off = airless moon.")]
    public bool Atmosphere { get; set; } = true;

    [Category("4. View"), DisplayName("Stars in daylight")]
    [Description("How many stars stay visible when a sun lights the sky. 0 = realistic: daylight washes them all out. 1 = the whole night sky stays, drawn over the blue. In between keeps the brighter ones.")]
    public double StarsInDaylight { get; set; } = 0.8;

    [Category("4. View"), DisplayName("Daylight brightness")]
    [Description("How bright a sunlit sky gets. 1 = a full blue daytime sky, lower values keep the day sky dimmer and moodier. 0 = the sky stays dark even with a sun up.")]
    public double DaylightBrightness { get; set; } = 0.7;

    [Category("4. View"), DisplayName("Dim daylight at night")]
    [Description("When it is night where you are (by this computer's clock, about 9 PM to 7 AM), turn the planet's daylight down further so the screen doesn't light up a dark room.")]
    public bool DimDaylightAtNight { get; set; } = true;

    [Category("4. View"), DisplayName("Night-time daylight brightness")]
    [Description("With \"Dim daylight at night\" on, how bright a sunlit sky gets during your night, as a fraction of Daylight brightness.")]
    public double NightDaylightBrightness { get; set; } = 0.35;

    /// <summary>
    /// How much of the planet's daylight to show at <paramref name="localTime"/> on the viewer's own clock: Daylight
    /// brightness, times Night-time daylight brightness during the viewer's night, with an hour's fade either side
    /// (dims from 8 to 9 PM, brightens again from 6 to 7 AM).
    /// </summary>
    public double DaylightScale(TimeSpan localTime)
    {
        double scale = Math.Clamp(DaylightBrightness, 0, 1);
        if (!DimDaylightAtNight) return scale;
        double h = localTime.TotalHours % 24;
        // 0 by day, 1 by night, linear over the hour 20-21 and the hour 6-7.
        double night = h >= 21 || h < 6 ? 1 : h >= 20 ? h - 20 : h < 7 ? 7 - h : 0;
        return scale * (1 - night * (1 - Math.Clamp(NightDaylightBrightness, 0, 1)));
    }

    [Category("4. View"), DisplayName("Show ground")]
    public bool ShowGround { get; set; } = true;

    [Category("4. View"), DisplayName("Show Earth's constellations")]
    [Description("Draw Earth's constellation figures so you can watch them distort with distance.")]
    public bool ShowConstellations { get; set; } = true;

    [Category("4. View"), DisplayName("Name the constellations")]
    [Description("Write each constellation's name in the middle of its figure whenever the figures are shown. Names that would overlap are left out.")]
    public bool ShowConstellationNames { get; set; } = true;

    [Category("4. View"), DisplayName("Show the Milky Way")]
    [Description("Draw the band of the Milky Way as it looks from this planet. From any nearby star it is almost the same as from Earth; from distant systems it shifts.")]
    public bool ShowMilkyWay { get; set; } = true;

    [Category("4. View"), DisplayName("Milky Way brightness")]
    [Description("1 = a dark country sky. Lower it for a subtler band, raise it (up to 3) for a long-exposure look.")]
    public double MilkyWayBrightness { get; set; } = 1.0;

    [Category("4. View"), DisplayName("Milky Way style")]
    [Description("Soft tint shades where the band is, brighter towards its middle, and is cheap enough for phones. Detailed adds the dust lanes and star clouds but costs several times as much per frame.")]
    public MilkyWayStyle MilkyWayStyle { get; set; } = MilkyWayStyle.Tint;

    [Category("4. View"), DisplayName("Show orbital plane (ecliptic)")]
    [Description("A faint line across the sky along this planet's orbit, its ecliptic. Its sun, and usually its sibling planets, travel along it.")]
    public bool ShowOrbitPlane { get; set; } = true;

    [Category("4. View"), DisplayName("Show sibling planets")]
    [Description("Show the other planets of the same system as bright wandering points, with their phases when they are close enough to show a disc.")]
    public bool ShowSiblingPlanets { get; set; } = true;

    [Category("4. View"), DisplayName("Show moons")]
    [Description("Show the moons of the planet you stand on, with their phases: the candidate exomoons of Kepler-1625 b and Kepler-1708 b, and any imaginary moons you give a planet. Standing on a moon, its planet always shows, filling a good part of the sky.")]
    public bool ShowMoons { get; set; } = true;

    [Category("4. View"), DisplayName("Black hole ring size (°)")]
    [Description("Planets around a black hole (Gaia BH1, Cygnus X-1 and others) see it bend starlight into an Einstein ring. From a safe orbit the real ring is a few arcseconds across, too small to see, so it is drawn this many degrees wide. 0 = true size.")]
    public double BlackHoleRingDeg { get; set; } = 8;

    [Category("4. View"), DisplayName("Pulsar beam turn (seconds)")]
    [Description("Pulsars (PSR B1257+12, the Crab, Vela X-1 and others) sweep two beams round like a lighthouse. The beams are radio waves and X-rays, invisible to the eye, and most turn many times a second, so they are drawn as faint light turning once every this many seconds (or at their real speed if that is slower). 0 = don't draw them.")]
    public double PulsarBeamSeconds { get; set; } = 4;

    [Category("4. View"), DisplayName("Variable stars change")]
    [Description("Let variable stars change brightness, as suns and in the night sky: Algol's eclipses, Mira's and the Cepheids' pulses, Betelgeuse's slow swings, Tabby's Star's dips, R Coronae Borealis hiding in its soot, and the flares of red dwarfs such as Proxima Centauri. They follow the simulated clock, so at the time scale's normal speed a strong flare comes and goes in a few seconds. Off = every star shines steadily at its catalog brightness.")]
    public bool ShowVariableStars { get; set; } = true;

    [Category("4. View"), DisplayName("Label stars brighter than")]
    [Description("Magnitude threshold for name labels. Set below -30 to turn labels off.")]
    public double LabelMagnitudeLimit { get; set; } = 1.5;

    [Category("4. View"), DisplayName("Mark our Sun")]
    [Description("Ring and label our Sun wherever it is in the sky, with the constellation it sits in. When it is out of view an arrow at the screen edge shows which way to look, and when it is below the horizon a dashed ring marks where it is under the ground.")]
    public bool MarkSol { get; set; } = true;

    [Category("4. View"), DisplayName("Show info overlay")]
    [Description("Planet name, distance from Earth, the latitude and longitude you are viewing from, the suns, the sibling planets, and where our Sun is: its direction, the constellation it sits in and how it ranks among the night-sky stars.")]
    public bool ShowInfo { get; set; } = true;

    [Category("4. View"), DisplayName("Drift info overlay")]
    [Description("Slowly move the info text around the bottom of the screen so it doesn't burn into OLED or plasma screens left on for hours.")]
    public bool DriftInfo { get; set; } = true;

    // ---- Time --------------------------------------------------------------
    [Category("5. Time"), DisplayName("Time scale (×)")]
    [Description("Simulated seconds per real second. 600 = one Earth day every 2.4 minutes.")]
    public double TimeScale { get; set; } = 600;

    [Category("5. Time"), DisplayName("Start time (days)")]
    [Description("Orbital phase to start from, in days since periapsis/epoch.")]
    public double StartDays { get; set; }

    // ---- Tour --------------------------------------------------------------
    [Category("6. Tour"), DisplayName("Tour mode")]
    [Description("Visit a random planet, or the next one in your tour list, at a fixed interval.")]
    public bool TourMode { get; set; }

    [Category("6. Tour"), DisplayName("Random spot on each planet")]
    [Description("Stand at a new random latitude and longitude on every visit, so a planet's sky differs each time the tour comes round to it. Off = always use the Observer latitude and longitude.")]
    public bool TourRandomSpot { get; set; } = true;

    [Category("6. Tour"), DisplayName("Include imaginary planets")]
    [Description("Let the tour visit your imaginary planets as well as catalog ones. Not used while a tour list file is set.")]
    public bool TourIncludesImaginary { get; set; } = true;

    // Windows: a drop-down of the tours on GitHub plus "Browse for a file…" (TourListEditor, named by string so
    // Rendering needs no WinForms reference). Android has its own picker in SettingsActivity.
    [Editor("AlienSkies.Screensaver.Settings.TourListEditor, AlienSkies", "System.Drawing.Design.UITypeEditor, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
    [Category("6. Tour"), DisplayName("Tour list file")]
    [Description("A CSV file of imaginary planets for the tour to visit in order, looping back to the top: a header row such as star,planet and then one planet per line. Blank = tour the catalog as usual. On Windows and Android you can also pick one of the ready-made tours from GitHub; it is downloaded and kept. See docs/TOUR-LIST.md for the optional columns (orbit, day length, invented stars).")]
    public string TourListFile { get; set; } = "";

    [Category("6. Tour"), DisplayName("Tour interval (minutes)")]
    [Description("How long to stay on each planet. 0 = stay until the sky has turned once all the way round (one sidereal day at the current time speed; a tidally locked planet turns once per orbit), then move on. Never longer than an hour, and 5 minutes if time is stopped.")]
    public double TourIntervalMinutes { get; set; } = 5;

    [Category("6. Tour"), DisplayName("Fly between stars")]
    [Description("Travel to each new planet instead of cutting to it: lift off, fly through space while the stars and constellations shift around you, and land.")]
    public bool TourFlights { get; set; } = true;

    [Category("6. Tour"), DisplayName("Flight length (seconds)")]
    [Description("How long each flight takes, lift-off to landing. The distance doesn't matter: a hop to the next star and a trip across the catalog take the same time.")]
    public double FlightSeconds { get; set; } = 30;

    [Category("6. Tour"), DisplayName("Near-light-speed look")]
    [Description("While flying, crowd the stars toward the way you're heading and tint them blue ahead and red behind, as they would look close to the speed of light.")]
    public bool FlightWarp { get; set; } = true;

    // ---- Extras ------------------------------------------------------------
    [Category("7. Extras"), DisplayName("Passing starship")]
    [Description("Every 10 to 20 minutes, at random, a small starship cruises across the sky and jumps away to warp.")]
    public bool StarshipFlybys { get; set; } = true;

    // ---- Persistence -------------------------------------------------------
    // Source-generated (see SaverSettingsJsonContext below) so the NativeAOT macOS build can read and write it too.
    private static JsonTypeInfo<SaverSettings> Json => SaverSettingsJsonContext.Default.SaverSettings;

    public static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AlienSkies", "settings.json");

    public static SaverSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize(File.ReadAllText(FilePath), Json) ?? new();
        }
        catch (Exception)
        {
            // Corrupt or incompatible settings: fall back to defaults rather than crash a screen saver.
        }
        return new SaverSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }

    /// <summary>
    /// Puts every setting back to its default, except the user's imaginary planets, which are their own work and
    /// are kept. The Planet choice goes back to the default too.
    /// </summary>
    public void ResetToDefaults()
    {
        var defaults = new SaverSettings();
        foreach (var p in typeof(SaverSettings).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite || p.Name == nameof(ImaginaryPlanets)) continue;
            p.SetValue(this, p.GetValue(defaults));
        }
    }

    public SaverSettings Clone() =>
        JsonSerializer.Deserialize(JsonSerializer.Serialize(this, Json), Json)!;
}

/// <summary>settings.json format: indented, enums as names. New SaverSettings properties are picked up automatically.</summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SaverSettings))]
internal sealed partial class SaverSettingsJsonContext : JsonSerializerContext;

/// <summary>
/// Offers the user's imaginary planets, then catalog planet names, as a drop-down (PropertyGrid on Windows, Spinner on
/// Android); only listed names are accepted. The lists show each name with its labels (<see cref="PlanetLabels"/>),
/// but only the name is saved. The imaginary ones come from the settings being edited (the context's instance).
/// </summary>
public sealed class PlanetNameConverter : StringConverter, IDescribesStandardValues
{
    // Catalog planets, and the candidate exomoons whose planets are in the catalog (so they can be stood on too).
    private static readonly Lazy<string[]> Names = new(() =>
    {
        var planets = CatalogLoader.LoadExoplanets().Select(p => p.PlanetName).ToList();
        var moons = KnownMoons.All.Where(m => planets.Contains(m.ParentName, StringComparer.OrdinalIgnoreCase)).Select(m => m.Name);
        return planets.Concat(moons).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    });

    /// <summary>"Kepler-16 b" → "Kepler-16 b (circumbinary, gas giant)" for every catalog planet that has labels.</summary>
    private static readonly Lazy<Dictionary<string, string>> Described = new(() =>
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in CatalogLoader.LoadExoplanets())
            map.TryAdd(p.PlanetName, PlanetLabels.Decorate(p.PlanetName, PlanetLabels.For(p)));
        foreach (var m in KnownMoons.All)
            map.TryAdd(m.Name, PlanetLabels.Decorate(m.Name, [$"candidate moon of {m.ParentName}"]));
        return map;
    });

    /// <summary>The planet name with its labels in brackets. Imaginary planets come first, as in the list.</summary>
    public string Describe(ITypeDescriptorContext? context, string value)
    {
        var mine = (context?.Instance as SaverSettings)?.ImaginaryPlanets
            .FirstOrDefault(p => p.DisplayName.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (mine is not null) return PlanetLabels.Decorate(mine.DisplayName, PlanetLabels.For(mine));
        return Described.Value.TryGetValue(value, out var text) ? text : value;
    }

    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)
    {
        var mine = (context?.Instance as SaverSettings)?.ImaginaryPlanets.Select(p => p.DisplayName) ?? [];
        return new(mine.Concat(Names.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }
}

/// <summary>Minimal <see cref="ITypeDescriptorContext"/> that just names the object being edited (for hosts without a PropertyGrid).</summary>
public sealed class InstanceContext(object instance) : ITypeDescriptorContext
{
    public object Instance => instance;
    public IContainer? Container => null;
    public PropertyDescriptor? PropertyDescriptor => null;
    public bool OnComponentChanging() => true;
    public void OnComponentChanged() { }
    public object? GetService(Type serviceType) => null;
}

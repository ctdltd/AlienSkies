using System.Diagnostics;
using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Rendering;

/// <summary>
/// The simulation state shared by every monitor: which planet, where the observer stands, and the clock.
/// Heavy work (re-projecting the catalog) happens only when the planet changes.
/// </summary>
public sealed partial class SkyScene
{
    private static readonly Lazy<IReadOnlyList<Star>> Catalog = new(CatalogLoader.LoadStars);
    private static readonly Lazy<IReadOnlyList<ExoplanetSystem>> Planets = new(CatalogLoader.LoadExoplanets);
    private static readonly Lazy<IReadOnlyList<(string, string, string)>> Lines = new(CatalogLoader.LoadConstellationLines);

    private readonly SaverSettings _settings;
    private readonly Stopwatch _clock;
    private readonly Random _random;
    private double _epochDays;
    private TimeSpan _lastHop;
    private readonly IReadOnlyList<ImaginaryPlanet> _tourList = [];
    private int _tourNext;

    public AlienSky Sky { get; private set; } = null!;
    public PlanetFrame Frame { get; private set; } = null!;
    public PlanetConfig Config => Frame.Config;
    public IReadOnlyDictionary<string, VisibleStar> StarsById { get; private set; } = null!;
    public IReadOnlyList<(string Constellation, string FromId, string ToId)> ConstellationLines => Lines.Value;

    /// <summary>The other planets of the current system (catalog and imaginary), shown as wandering points.</summary>
    public IReadOnlyList<SiblingPlanet> Siblings { get; private set; } = [];

    /// <summary>
    /// Moons in this sky: those of the planet underfoot, or, standing on a moon, the other moons of its planet. Their
    /// orbits are round <see cref="PlanetFrame.ParentOffsetAu"/>.
    /// </summary>
    public IReadOnlyList<MoonDefinition> Moons { get; private set; } = [];

    /// <summary>Why rows of the tour list file were skipped (or why it couldn't be read); empty when all is well.</summary>
    public IReadOnlyList<string> TourListProblems { get; } = [];

    /// <summary>The flight under way between two systems in tour mode, or null when standing on a planet.</summary>
    public TourFlight? Flight { get; private set; }

    /// <param name="settings">The settings to show.</param>
    /// <param name="seed">
    /// Seeds tour picks and starship flybys. Hosts that run one process per monitor (XScreenSaver on Linux) pass the same
    /// seed to every process so their screens keep showing the same planet; others leave it null for a random one.
    /// </param>
    public SkyScene(SaverSettings settings, int? seed = null)
    {
        _settings = settings;
        _random = seed is { } s ? new Random(s) : new Random();
        _clock = Stopwatch.StartNew();
        if (!string.IsNullOrWhiteSpace(settings.TourListFile))
        {
            var list = TourList.Load(settings.TourListFile.Trim(), Catalog.Value);
            (_tourList, TourListProblems) = (list.Planets, list.Problems);
            ReportTourListProblems(list.Problems);
        }

        // A tour list starts at its first planet; otherwise start on the chosen one. The first stop of a tour gets a
        // random spot like every later one, or each start of the screen saver would open on the same sky.
        var (lat, lon) = settings.TourMode ? TourSpot() : (settings.LatitudeDeg, settings.LongitudeDeg);
        var first = settings.TourMode && _tourList.Count > 0
            ? _tourList[_tourNext++].ToConfig(Catalog.Value, lat, lon, FindPlanet)
            : null;
        Load(first ?? ConfigFor(settings.PlanetName, lat, lon) ?? CatalogConfig(Planets.Value[0], lat, lon));
    }

    /// <summary>
    /// Screen savers have nowhere to show errors, so the reasons go to tour-list-problems.txt next to settings.json
    /// (removed again once the list loads cleanly).
    /// </summary>
    private static void ReportTourListProblems(IReadOnlyList<string> problems)
    {
        try
        {
            var path = Path.Combine(Path.GetDirectoryName(SaverSettings.FilePath)!, "tour-list-problems.txt");
            if (problems.Count == 0) { if (File.Exists(path)) File.Delete(path); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllLines(path, [$"Tour list checked {DateTime.Now:yyyy-MM-dd HH:mm}:", .. problems]);
        }
        catch (Exception)
        {
            // A read-only profile shouldn't stop the screen saver.
        }
    }

    /// <summary>A second view of the same simulation (same settings and clock), used for the two ends of a flight.</summary>
    private SkyScene(SaverSettings settings, Stopwatch clock, IReadOnlyList<ImaginaryPlanet> tourList)
    {
        _settings = settings;
        _tourList = tourList;
        _random = new Random();
        _clock = clock;
    }

    /// <summary>
    /// Where the observer stands at a tour stop: a random spot, uniform on the sphere (not uniform in latitude, which
    /// would crowd the poles), or the settings' latitude and longitude when random spots are turned off.
    /// </summary>
    private (double LatitudeDeg, double LongitudeDeg) TourSpot() => _settings.TourRandomSpot
        ? (Math.Asin(2 * _random.NextDouble() - 1) / Units.Deg, _random.NextDouble() * 360)
        : (_settings.LatitudeDeg, _settings.LongitudeDeg);

    /// <summary>
    /// An imaginary planet by display name, else a catalog planet by name, with the observer at the given latitude and
    /// longitude; null if nothing has that name.
    /// </summary>
    private PlanetConfig? ConfigFor(string? planetName, double lat, double lon)
    {
        var name = planetName?.Trim();
        var mine = _settings.ImaginaryPlanets.Concat(_tourList)
            .FirstOrDefault(p => p.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (mine?.ToConfig(Catalog.Value, lat, lon, FindPlanet) is { } config) return config;
        var planet = Planets.Value.FirstOrDefault(p => p.PlanetName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (planet is not null) return CatalogConfig(planet, lat, lon);
        // A candidate exomoon, standing on it.
        if (KnownMoons.Named(name) is { } moon && FindPlanet(moon.ParentName) is { } parent)
            return ImaginaryPlanet.MoonConfigFor(parent, moon, lat, lon, isImaginary: false);
        return null;
    }

    /// <summary>
    /// A planet's own orbit by name, for moons to circle: one of the user's or the tour list's imaginary planets (not
    /// moons), else a catalog planet with its catalog orbit. Null when nothing has that name.
    /// </summary>
    private PlanetConfig? FindPlanet(string planetName)
    {
        var name = planetName.Trim();
        var mine = _settings.ImaginaryPlanets.Concat(_tourList)
            .FirstOrDefault(p => !p.IsMoon && p.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (mine?.ToConfig(Catalog.Value, 0, 0) is { } config) return config;
        var planet = Planets.Value.FirstOrDefault(p => p.PlanetName.Equals(name, StringComparison.OrdinalIgnoreCase));
        return planet is null ? null : PlanetConfig.FromCatalog(planet);
    }

    /// <summary>
    /// Simulated time in days. Day 0 is J2000.0 for binary orbits (where α Cen B is, which way Kepler-16's
    /// stars are turning); planets' own orbits just start at periapsis then.
    /// </summary>
    public double TimeDays => _epochDays + _clock.Elapsed.TotalSeconds * _settings.TimeScale / 86_400.0;

    /// <summary>Call once per frame; handles tour hops and flights.</summary>
    public void Tick()
    {
        TickStarship();
        if (Flight is { } flight)
        {
            flight.Progress = (_clock.Elapsed - flight.StartedAt).TotalSeconds / flight.DurationSeconds;
            if (flight.Progress < 1) return;
            Arrive(flight);
            return;
        }

        if (!_settings.TourMode || _settings.TourIntervalMinutes < 0) return;
        if (_clock.Elapsed - _lastHop < TourStay) return;

        _lastHop = _clock.Elapsed;
        var (lat, lon) = TourSpot();

        PlanetConfig config;
        if (_tourList.Count > 0)
        {
            // A tour list is visited in order, looping back to the top.
            // A moon whose planet can't be found (a typo in the file) falls back to a catalog planet.
            config = _tourList[_tourNext++ % _tourList.Count].ToConfig(Catalog.Value, lat, lon, FindPlanet)
                     ?? CatalogConfig(Planets.Value[_random.Next(Planets.Value.Count)], lat, lon);
            _tourNext %= _tourList.Count;
        }
        else
        {
            // Every catalog planet and every valid imaginary one get an equal chance.
            var mine = _settings.TourIncludesImaginary ? _settings.ImaginaryPlanets : [];
            int pick = _random.Next(Planets.Value.Count + mine.Count);
            config = pick < Planets.Value.Count
                ? CatalogConfig(Planets.Value[pick], lat, lon)
                : mine[pick - Planets.Value.Count].ToConfig(Catalog.Value, lat, lon, FindPlanet)
                  ?? CatalogConfig(Planets.Value[_random.Next(Planets.Value.Count)], lat, lon);
        }
        if (_settings.TourFlights && _settings.FlightSeconds > 0) BeginFlight(config, _settings.FlightSeconds);
        else Load(config);
    }

    /// <summary>The longest a tour interval of 0 waits for the sky to turn, and the wait when time is stopped.</summary>
    public static readonly TimeSpan LongestFullTurnStay = TimeSpan.FromHours(1), StoppedTimeStay = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long the tour stays on the current planet: the tour interval, or with an interval of 0, the real time the sky
    /// takes to turn once at the current time scale (see <see cref="FullTurnStay"/>).
    /// </summary>
    public TimeSpan TourStay => _settings.TourIntervalMinutes > 0
        ? TimeSpan.FromMinutes(_settings.TourIntervalMinutes)
        : FullTurnStay(Frame.SiderealDayDays, _settings.TimeScale);

    /// <summary>
    /// Real time for one full turn of the sky: a sidereal day of <paramref name="siderealDayDays"/> at
    /// <paramref name="timeScale"/> simulated seconds per real second, capped at <see cref="LongestFullTurnStay"/> so a
    /// slow spinner (or a tidally locked planet on a long orbit) can't hold the tour for days. With time stopped the
    /// sky never turns, so the stay is <see cref="StoppedTimeStay"/>.
    /// </summary>
    public static TimeSpan FullTurnStay(double siderealDayDays, double timeScale)
    {
        double scale = Math.Abs(timeScale);
        if (scale < 1e-9 || !double.IsFinite(siderealDayDays) || siderealDayDays <= 0) return StoppedTimeStay;
        double seconds = siderealDayDays * 86_400.0 / scale;
        return seconds >= LongestFullTurnStay.TotalSeconds ? LongestFullTurnStay : TimeSpan.FromSeconds(seconds);
    }

    /// <summary>
    /// Starts a flight from the current planet to <paramref name="planetName"/> (an imaginary or catalog planet, observer
    /// at the settings' latitude and longitude). Returns false if no planet has that name. Hosts call <see cref="Tick"/>
    /// to advance it; tools can set <see cref="TourFlight.Progress"/> directly to render any moment of it.
    /// </summary>
    public bool FlyTo(string planetName, double? durationSeconds = null)
    {
        if (ConfigFor(planetName, _settings.LatitudeDeg, _settings.LongitudeDeg) is not { } config) return false;
        BeginFlight(config, durationSeconds ?? (_settings.FlightSeconds > 0 ? _settings.FlightSeconds : 30));
        return true;
    }

    private void BeginFlight(PlanetConfig config, double seconds)
    {
        var from = new SkyScene(_settings, _clock, _tourList) { Sky = Sky, Frame = Frame, StarsById = StarsById, _epochDays = _epochDays };
        var to = new SkyScene(_settings, _clock, _tourList);
        to.Load(config);
        Flight = new TourFlight(from, to, Catalog.Value, _clock.Elapsed, seconds);
    }

    /// <summary>The flight is over: this scene becomes the arrival planet, and the tour interval starts from now.</summary>
    private void Arrive(TourFlight flight)
    {
        (Sky, Frame, StarsById, Siblings, Moons, _epochDays) =
            (flight.To.Sky, flight.To.Frame, flight.To.StarsById, flight.To.Siblings, flight.To.Moons, flight.To._epochDays);
        Flight = null;
        _lastHop = _clock.Elapsed;
    }

    /// <summary>A catalog planet's orbit and spin, with the user's overrides from settings applied.</summary>
    private PlanetConfig CatalogConfig(ExoplanetSystem planet, double latitudeDeg, double longitudeDeg)
    {
        var s = _settings;
        var catalog = PlanetConfig.FromCatalog(planet, latitudeDeg, longitudeDeg);

        double a = s.UseCatalogOrbit ? catalog.SemiMajorAxisAu : s.OrbitalRadiusAu;
        double period = s.UseCatalogOrbit ? catalog.OrbitalPeriodDays
            : s.OrbitalPeriodDays > 0 ? s.OrbitalPeriodDays
            : PlanetConfig.KeplerPeriodDays(a, planet.CentralMassSolar);

        bool locked = s.RotationMode switch
        {
            RotationMode.TidallyLocked => true,
            RotationMode.Free => false,
            _ => catalog.TidallyLocked,
        };

        return new PlanetConfig
        {
            Planet = planet,
            SemiMajorAxisAu = a,
            OrbitalPeriodDays = period,
            Eccentricity = s.UseCatalogOrbit ? catalog.Eccentricity : s.Eccentricity,
            InclinationDeg = s.UseCatalogOrbit ? catalog.InclinationDeg : s.InclinationDeg,
            AscendingNodeDeg = s.AscendingNodeDeg,
            ObliquityDeg = s.ObliquityDeg,
            ObliquityAzimuthDeg = s.ObliquityAzimuthDeg,
            TidallyLocked = locked,
            RotationPeriodHours = s.RotationPeriodHours == 0 ? 24 : s.RotationPeriodHours,
            LatitudeDeg = latitudeDeg,
            LongitudeDeg = longitudeDeg,
        };
    }

    private void Load(PlanetConfig config)
    {
        var s = _settings;
        Frame = new PlanetFrame(config);
        Sky = AlienSky.Build(config.Planet, Catalog.Value, s.LimitingMagnitude);
        StarsById = Sky.Stars.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
        Siblings = SiblingPlanet.FindSiblings(config, SiblingCandidates(config.Planet.HostName));
        Moons = MoonsFor(config);
        _epochDays = s.StartDays - _clock.Elapsed.TotalSeconds * s.TimeScale / 86_400.0;
    }

    /// <summary>Every planet, catalog or imaginary, around a host of this name. Catalog ones use catalog orbits.</summary>
    private IEnumerable<PlanetConfig> SiblingCandidates(string hostName)
    {
        foreach (var p in Planets.Value)
            if (p.HostName.Equals(hostName, StringComparison.OrdinalIgnoreCase))
                yield return PlanetConfig.FromCatalog(p);
        foreach (var mine in _settings.ImaginaryPlanets.Concat(_tourList))
            if (mine.ToConfig(Catalog.Value, 0, 0) is { } c) yield return c;
    }

    /// <summary>
    /// The moons of the planet underfoot, or standing on a moon, the other moons of the same planet: the candidate
    /// exomoons and the imaginary moons from settings and the tour list.
    /// </summary>
    private IReadOnlyList<MoonDefinition> MoonsFor(PlanetConfig config)
    {
        string planetName = config.MoonOf?.ParentName ?? config.Planet.PlanetName;
        // The planet's own orbit, which the imaginary moons' distances and periods are worked out from.
        var parent = config.MoonOf is null ? config : FindPlanet(planetName);
        var moons = new List<MoonDefinition>(KnownMoons.Of(planetName));
        if (parent is not null)
        {
            foreach (var mine in _settings.ImaginaryPlanets.Concat(_tourList))
                if (mine.IsMoon && mine.MoonOf.Trim().Equals(planetName, StringComparison.OrdinalIgnoreCase)
                    && mine.MoonDefinitionFor(parent) is { } moon)
                    moons.Add(moon);
        }
        return moons
            .Where(m => !m.Name.Equals(config.Planet.PlanetName, StringComparison.OrdinalIgnoreCase))
            .DistinctBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public double DistanceFromEarthLy => Sky.Planet.DistanceParsecs * Units.LightYearsPerParsec;

    public Vector3d HostPositionParsecs => Sky.Planet.HostPosition;
}

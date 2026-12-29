using System.Globalization;
using AlienSkies.Rendering;
using SkiaSharp;

// Usage: dotnet run --project tools/AlienSkies.Preview -- [--planet "TRAPPIST-1 e" | --star "Vega" [--name "Zorg"]] [--lat 30] [--lon 0]
//        [--days 0 | --year 2035.5] [--az 180] [--alt 25] [--fov 100] [--width 1600] [--height 900] [--density 1] [--out sky.png]
//        [--milkyway 1] [--milkyway-brightness 1] [--milkyway-style tint|detailed] [--siblings 1] [--info 1] [--ground 1] [--constellations 1] [--constellation-names 1] [--limit 6.5] [--color-boost 1.5]
//        [--day-stars 0.8] [--daylight 0.7] [--night-daylight 0.35 --clock 23:00] (dim daylight as during your night; off without --clock)
//        [--orbit-plane 1] [--drift-minutes 0] (where the drifting info text sits after that long)
//        [--bench 200] times frames instead of rendering one
//        [--to "Proxima Cen b" [--progress 0.5 | --frames 12] [--warp true]]
//        [--tour-list planets.csv] starts on the list's first planet (or --planet one of its planets) and reports skipped rows
//        [--starship 3.5 [--seed 1] | --starship-frames 12] renders the passing starship easter egg, seconds into its pass
//        [--look-at-neutron-star 1] turns the view to a neutron star or pulsar; [--beam-turn 4] seconds per pulsar beam turn, [--beam-clock 1.3] seconds on the beam clock
//        [--look-at-sun 1] turns the view to the planet's sun (the host star), e.g. to watch an eclipse
//        [--moon-of "eps Eri b" [--name "Pandora"] [--moon-distance 15] [--moon-tilt 0] [--radius 1]] stands on an imaginary moon of a planet
//        [--moons 1] [--look-at-parent 1] turns the view to the planet a moon circles (or with --planet, its first moon)
//        [--look-at-cluster 1] turns the view to the centre of the globular cluster the planet is inside (Omega Centauri)
//        [--look-at-galaxy "Milky Way"] turns the view to a galaxy, from a planet beyond the Milky Way's disc
//        [--look-at-black-hole 1] turns the view to the black hole of a planet that has one; [--ring 8] its ring size in degrees (0 = true size)
//        [--look-at-star "Mira"] turns the view to a star of the night sky; [--variable 0] keeps variable stars steady
//        [--next-flare 1.5] moves the clock on to the host's next flare at least that many magnitudes strong (flare stars only)
// --to renders a tour flight from the planet to another one: one frame at --progress (0 = lift-off, 1 = landing), or
// --frames evenly spaced frames written as <out>-00.png, <out>-01.png, ...
var opts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
for (int i = 0; i + 1 < args.Length; i += 2) opts[args[i].TrimStart('-')] = args[i + 1];

string Get(string key, string fallback) => opts.TryGetValue(key, out var v) ? v : fallback;
double D(string key, double fallback) => double.Parse(Get(key, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);

var settings = new SaverSettings
{
    TimeScale = 0, // freeze the clock so the frame is reproducible
    // Day 0 is J2000.0; --year picks a calendar date instead (it matters for binary orbits such as α Cen AB).
    StartDays = opts.ContainsKey("year")
        ? AlienSkies.Core.Astronomy.BinaryOrbit.DaysSinceJ2000(D("year", 2000)) + D("days", 0)
        : D("days", 0),
    LatitudeDeg = D("lat", 30),
    LongitudeDeg = D("lon", 0),
    ViewAzimuthDeg = D("az", 180),
    ViewAltitudeDeg = D("alt", 25),
    FieldOfViewDeg = D("fov", 100),
    ShowMilkyWay = D("milkyway", 1) != 0,
    MilkyWayBrightness = D("milkyway-brightness", 1),
    MilkyWayStyle = Enum.Parse<MilkyWayStyle>(Get("milkyway-style", "Tint"), ignoreCase: true),
    ShowSiblingPlanets = D("siblings", 1) != 0,
    ShowMoons = D("moons", 1) != 0,
    ShowInfo = D("info", 1) != 0,
    ShowGround = D("ground", 1) != 0,
    ShowConstellations = D("constellations", 1) != 0,
    ShowConstellationNames = D("constellation-names", 1) != 0,
    LimitingMagnitude = D("limit", 6.5),
    ColorBoost = D("color-boost", 1.5),
    StarsInDaylight = D("day-stars", 0.8),
    DaylightBrightness = D("daylight", 0.7),
    // The night dimming follows the wall clock, so it is off unless --clock asks for it (keeps frames reproducible).
    DimDaylightAtNight = opts.ContainsKey("clock"),
    NightDaylightBrightness = D("night-daylight", 0.35),
    ShowOrbitPlane = D("orbit-plane", 1) != 0,
    BlackHoleRingDeg = D("ring", 8),
    PulsarBeamSeconds = D("beam-turn", 4),
    ShowVariableStars = D("variable", 1) != 0,
};
if (opts.TryGetValue("planet", out var planet)) settings.PlanetName = planet;
if (opts.TryGetValue("star", out var star))   // imaginary planet around any catalog star
{
    var mine = new AlienSkies.Core.Astronomy.ImaginaryPlanet { HostStar = star, Name = Get("name", "") };
    settings.ImaginaryPlanets.Add(mine);
    settings.PlanetName = mine.DisplayName;
}

if (opts.TryGetValue("moon-of", out var parentPlanet))   // imaginary moon of any planet
{
    var moon = new AlienSkies.Core.Astronomy.ImaginaryPlanet
    {
        MoonOf = parentPlanet, Name = Get("name", ""), MoonDistancePlanetRadii = D("moon-distance", 0),
        MoonInclinationDeg = D("moon-tilt", 0), RadiusEarth = D("radius", 0),
    };
    settings.ImaginaryPlanets.Add(moon);
    settings.PlanetName = moon.DisplayName;
}

settings.FlightWarp = bool.Parse(Get("warp", "true"));
if (opts.TryGetValue("tour-list", out var tourList))
{
    settings.TourListFile = tourList;
    settings.TourMode = !opts.ContainsKey("planet");
    settings.TourRandomSpot = false; // stand at --lat and --lon, so the frame is reproducible
}

var size = new SKSizeI((int)D("width", 1600), (int)D("height", 900));
var scene = new SkyScene(settings);
foreach (var problem in scene.TourListProblems) Console.Error.WriteLine($"Tour list: {problem}");
if (opts.ContainsKey("next-flare"))
{
    if (scene.Sky.HostVariable is not { Star.Kind: AlienSkies.Core.Astronomy.VariableKind.Flare } flares)
    {
        Console.Error.WriteLine($"{scene.Sky.HostName} is no flare star.");
        return 1;
    }
    double strength = D("next-flare", 1.5);
    double? at = Enumerable.Range(0, 90 * 1440).Select(i => settings.StartDays + i / 1440.0)
        .Cast<double?>().FirstOrDefault(x => flares.At(x!.Value).DeltaMagnitude <= -strength);
    if (at is null)
    {
        Console.Error.WriteLine($"No flare of {strength} mag within 90 days.");
        return 1;
    }
    settings.StartDays = at.Value;
    scene = new SkyScene(settings);
    Console.WriteLine($"Flare at day {at:0.#####}: {flares.Star.Describe(flares.At(at.Value))}");
}
if (opts.TryGetValue("look-at-star", out var lookAt))
{
    double t = scene.TimeDays;
    if (scene.Sky.Stars.FirstOrDefault(x => string.Equals(x.Name, lookAt, StringComparison.OrdinalIgnoreCase) || x.Id == lookAt) is not { } target)
    {
        Console.Error.WriteLine($"No star called {lookAt} in this sky.");
        return 1;
    }
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(target.Direction);
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    var light = target.Variable?.At(t);
    Console.WriteLine($"{target.Name} at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, " +
        $"mag {target.ApparentMagnitude + (light?.DeltaMagnitude ?? 0):0.00}" + (target.Variable is { } v ? $" ({v.Star.Describe(light!.Value)})" : ""));
}
if (D("look-at-black-hole", 0) != 0)
{
    double t = scene.TimeDays;
    if (scene.Sky.BlackHoleFromPlanet(scene.Frame.PlanetOffsetAu(t), t) is not { } hole)
    {
        Console.Error.WriteLine($"{scene.Sky.Planet.PlanetName} has no black hole.");
        return 1;
    }
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(hole.Direction);
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"Black hole at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, {hole.DistanceAu:0.##} AU away");
}
if (D("look-at-sun", 0) != 0)
{
    double t = scene.TimeDays;
    var sun = scene.Sky.SunsFromPlanet(scene.Frame.PlanetOffsetAu(t), t)[0];
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(sun.Direction);
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"{sun.Name} at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, {sun.VisibleFraction:P0} of its disc showing");
}
if (D("look-at-neutron-star", 0) != 0)
{
    double t = scene.TimeDays;
    if (scene.Sky.NeutronStarFromPlanet(scene.Frame.PlanetOffsetAu(t), t) is not { } ns)
    {
        Console.Error.WriteLine($"{scene.Sky.Planet.PlanetName} has no neutron star.");
        return 1;
    }
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(ns.Direction);
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"Neutron star at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, {ns.DistanceAu:0.###} AU away");
}
if (D("look-at-parent", 0) != 0)
{
    double t = scene.TimeDays;
    var frame = scene.Frame;
    var target = frame.Config.MoonOf is not null
        ? frame.ParentOffsetAu(t)
        : scene.Moons.FirstOrDefault() is { } first ? frame.ParentOffsetAu(t) + first.OffsetAu(t, frame) : (AlienSkies.Core.Math.Vector3d?)null;
    if (target is not { } at)
    {
        Console.Error.WriteLine($"{scene.Sky.Planet.PlanetName} is not a moon and has no moons.");
        return 1;
    }
    var (alt, az) = frame.Horizon(t).ToHorizontal((at - frame.PlanetOffsetAu(t)).Normalized());
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"Looking at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°");
}
if (D("look-at-cluster", 0) != 0)
{
    double t = scene.TimeDays;
    if (scene.Sky.Cluster is not { } cluster || cluster.Offset.Length < 1e-6)
    {
        Console.Error.WriteLine($"{scene.Sky.Planet.PlanetName} isn't inside a globular cluster, away from its centre.");
        return 1;
    }
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(-cluster.Offset.Normalized());
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"{cluster.Cluster.Name}'s centre at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, {cluster.Offset.Length:0.#} pc away");
}
if (opts.TryGetValue("look-at-galaxy", out var galaxyName))
{
    double t = scene.TimeDays;
    if (scene.Sky.Galaxies?.Others.FirstOrDefault(g => g.Name.Contains(galaxyName, StringComparison.OrdinalIgnoreCase)) is not { } galaxy)
    {
        Console.Error.WriteLine($"No galaxy called {galaxyName} in the sky of {scene.Sky.Planet.PlanetName}.");
        return 1;
    }
    var away = galaxy.Centre - scene.HostPositionParsecs;
    var (alt, az) = scene.Frame.Horizon(t).ToHorizontal(away.Normalized());
    settings.ViewAzimuthDeg = az / AlienSkies.Core.Astronomy.Units.Deg;
    settings.ViewAltitudeDeg = alt / AlienSkies.Core.Astronomy.Units.Deg;
    Console.WriteLine($"{galaxy.Name} at azimuth {settings.ViewAzimuthDeg:0.#}°, altitude {settings.ViewAltitudeDeg:0.#}°, {away.Length / 1000:0.#} kpc away");
}
using var surface = SKSurface.Create(new SKImageInfo(size.Width, size.Height));
using var renderer = new SkyRenderer
{
    OverlayClockOffset = TimeSpan.FromMinutes(D("drift-minutes", 0)),
    LocalTimeOfDay = () => TimeSpan.Parse(Get("clock", "12:00"), CultureInfo.InvariantCulture),
    PulsarClockSeconds = () => D("beam-clock", 1.3),
};
string outPath = Get("out", "sky.png");

void Render(string path)
{
    renderer.Draw(surface.Canvas, size, scene, settings, 0, (float)D("density", 1));
    using var image = surface.Snapshot();
    using var data = image.Encode(SKEncodedImageFormat.Png, 90);
    using (var file = File.Create(path)) data.SaveTo(file);
    string what = scene.Flight is { } f
        ? $"flight {f.From.Sky.Planet.PlanetName} -> {f.To.Sky.Planet.PlanetName} at {f.Progress:0.00}, {f.Stage}"
        : $"{scene.Sky.Planet.PlanetName}, {scene.Sky.Stars.Count} stars";
    Console.WriteLine($"Wrote {Path.GetFullPath(path)}  ({what})");
}

if (opts.ContainsKey("starship") || opts.ContainsKey("starship-frames"))
{
    var ship = scene.LaunchStarship(new Random((int)D("seed", 1)));
    Console.WriteLine($"Starship {StarshipFlyby.ShipName}: cruises {ship.CruiseSeconds:0.0} s, then {StarshipFlyby.WarpSeconds} s of warp exit");
    int frames = (int)D("starship-frames", 0);
    if (frames <= 0) { ship.Age = D("starship", ship.CruiseSeconds / 2); Render(outPath); }
    else
    {
        string stem = Path.Combine(Path.GetDirectoryName(outPath) ?? "", Path.GetFileNameWithoutExtension(outPath));
        for (int i = 0; i < frames; i++)
        {
            ship.Age = ship.DurationSeconds * i / Math.Max(frames - 1, 1);
            Render($"{stem}-{i:00}.png");
        }
    }
}
else if (opts.TryGetValue("to", out var destination))
{
    if (!scene.FlyTo(destination)) { Console.Error.WriteLine($"No planet named \"{destination}\"."); return 1; }
    int frames = (int)D("frames", 0);
    if (frames <= 0)
    {
        scene.Flight!.Progress = D("progress", 0.5);
        Render(outPath);
    }
    else
    {
        string stem = Path.Combine(Path.GetDirectoryName(outPath) ?? "", Path.GetFileNameWithoutExtension(outPath));
        for (int i = 0; i < frames; i++)
        {
            scene.Flight!.Progress = frames == 1 ? 0.5 : i / (double)(frames - 1);
            Render($"{stem}-{i:00}.png");
        }
    }
}
else if (opts.TryGetValue("bench", out var benchFrames))
{
    // --bench N: time N frames with the view slowly panning (as the saver does), report ms per frame.
    int n = int.Parse(benchFrames, CultureInfo.InvariantCulture);
    for (int i = 0; i < 5; i++) renderer.Draw(surface.Canvas, size, scene, settings, i * 0.01, (float)D("density", 1));
    var times = new List<double>(n);
    for (int i = 0; i < n; i++)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        renderer.Draw(surface.Canvas, size, scene, settings, i * 0.01, (float)D("density", 1));
        surface.Flush();
        times.Add(sw.Elapsed.TotalMilliseconds);
    }
    times.Sort();
    Console.WriteLine($"{n} frames {size.Width}x{size.Height}: p50 {times[n / 2]:0.0} ms, p90 {times[n * 9 / 10]:0.0} ms");
    Render(outPath);
}
else
{
    Render(outPath);
}
return 0;

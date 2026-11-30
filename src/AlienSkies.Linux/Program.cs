using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using AlienSkies.Core.Catalog;
using AlienSkies.Mac;
using AlienSkies.Rendering;

namespace AlienSkies.Linux;

/// <summary>
/// Linux screen saver entry point. How it is started decides where it draws:
/// <list type="bullet">
/// <item>by XScreenSaver: into the window named by <c>$XSCREENSAVER_WINDOW</c> (or <c>-window-id</c>), one process per monitor;</item>
/// <item><c>-root</c>: into the root window (older XScreenSaver, xwinwrap-style desktop backgrounds);</item>
/// <item><c>-fullscreen</c>: its own full-screen windows on every monitor, quitting on any key, click or mouse move,
///   for idle tools such as xss-lock, xidlehook, xautolock or swayidle;</item>
/// <item>no option: an ordinary window, for trying it out.</item>
/// </list>
/// Single and double dashes both work (<c>-root</c>, <c>--root</c>). Run <c>alienskies -help</c> for the full list.
/// </summary>
internal static unsafe class Program
{
    private enum Mode { Window, FullScreen, Root, Embedded }

    internal static int LastXError;
    private static volatile bool _stop;

    private const string Usage = """
        Alien Skies: the night sky from a real exoplanet.

        Usage: alienskies [options]

        Where to draw
          (none)               a normal window (any key or the close button quits)
          -fullscreen          full screen on every monitor; any key, click or mouse move quits
          -root                draw on the root window
          -window-id ID        draw into an existing X window (decimal or 0x hex)
                               XScreenSaver sets $XSCREENSAVER_WINDOW, which is used automatically

        Settings (saved in ~/.config/AlienSkies/settings.json)
          -settings            create the settings file if needed, print its path and open it
          -list-settings       every setting with its current value and help
          -list-planets        every planet name you can use
          -set KEY=VALUE       override one setting for this run (repeatable), e.g. -set TourMode=true
          -planet NAME         same as -set PlanetName=NAME
          -tour / -no-tour     same as -set TourMode=true|false

        Display
          -frame-rate N        frames per second (default 30)
          -density X           drawing scale; default from Xft.dpi (2 on a 192 dpi screen)
          -display NAME        X display (default $DISPLAY)

        Testing
          -exit-after SECONDS  quit after this long
          -snapshot FILE.png   save the last frame drawn on the first screen

          -about               copyright, license and credits
          -version             version number
        """;

    private static int Main(string[] args)
    {
        // Search order on Linux: ~/.config/AlienSkies/data, <exe dir>/data, the full catalogs embedded in the executable,
        // then the samples embedded in AlienSkies.Core.
        CatalogLoader.PlatformSource = fileName =>
            typeof(Program).Assembly.GetManifestResourceStream("AlienSkies.Full." + fileName);

        try
        {
            return Run(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"alienskies: {ex.Message}");
            if (Environment.GetEnvironmentVariable("ALIENSKIES_DEBUG") is { Length: > 0 }) Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        Mode? mode = null;
        nuint windowId = 0;
        string? displayName = null, snapshot = null;
        double frameRate = 30, exitAfter = 0;
        float? density = null;
        var overrides = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string key = arg.TrimStart('-').ToLowerInvariant();
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{arg} needs a value.");

            switch (key)
            {
                case "h": case "help": case "?":
                    Console.WriteLine(Usage);
                    return 0;
                case "version":
                    Console.WriteLine(Version());
                    return 0;
                case "about":
                    Console.WriteLine(AboutInfo.Text());
                    return 0;
                case "settings":
                    return OpenSettings();
                case "list-settings":
                    ListSettings();
                    return 0;
                case "list-planets":
                    foreach (var name in CatalogLoader.LoadExoplanets().Select(p => p.PlanetName).Order(StringComparer.OrdinalIgnoreCase))
                        Console.WriteLine(name);
                    return 0;
                case "fullscreen": case "full-screen": mode = Mode.FullScreen; break;
                case "window": mode = Mode.Window; break;
                case "root": mode = Mode.Root; break;
                case "window-id":
                    windowId = ParseWindowId(Next()) ?? throw new ArgumentException("-window-id needs a window number.");
                    mode = Mode.Embedded;
                    break;
                case "display": displayName = Next(); break;
                case "frame-rate": frameRate = Math.Clamp(ParseDouble(arg, Next()), 1, 240); break;
                case "density": density = (float)Math.Clamp(ParseDouble(arg, Next()), 0.25, 8); break;
                case "exit-after": exitAfter = ParseDouble(arg, Next()); break;
                case "snapshot": snapshot = Next(); break;
                case "planet": overrides["PlanetName"] = Next(); break;
                case "tour": overrides["TourMode"] = true; break;
                case "no-tour": overrides["TourMode"] = false; break;
                case "set":
                    var pair = Next();
                    int eq = pair.IndexOf('=');
                    if (eq <= 0) throw new ArgumentException($"-set expects KEY=VALUE, not \"{pair}\".");
                    overrides[pair[..eq].Trim()] = ParseValue(pair[(eq + 1)..].Trim());
                    break;
                default:
                    // XScreenSaver and other launchers may pass options meant for other hacks; ignore them.
                    Console.Error.WriteLine($"alienskies: ignoring unknown option {arg} (see -help)");
                    break;
            }
        }

        // XScreenSaver 5 and 6 name the window to draw into in the environment. It is honoured unless the
        // command line explicitly asked for a window of our own.
        if (mode is null or Mode.Root &&
            ParseWindowId(Environment.GetEnvironmentVariable("XSCREENSAVER_WINDOW")) is { } envWindow)
        {
            windowId = envWindow;
            mode = Mode.Embedded;
        }

        var settings = SaverSettings.Load();
        if (overrides.Count > 0) SettingsSchema.Apply(settings, JsonSerializer.Serialize(overrides, OverridesJson.Default.DictionaryStringObject));

        return Show(mode ?? Mode.Window, windowId, displayName, settings, frameRate, density, exitAfter, snapshot);
    }

    private static int Show(Mode mode, nuint windowId, string? displayName, SaverSettings settings,
                            double frameRate, float? density, double exitAfter, string? snapshot)
    {
        nint display = X11.XOpenDisplay(displayName);
        if (display == 0)
            throw new InvalidOperationException(
                $"Cannot open X display \"{displayName ?? Environment.GetEnvironmentVariable("DISPLAY")}\". " +
                "Alien Skies needs X11 or XWayland (on Wayland, $DISPLAY must be set).");
        X11.XSetErrorHandler(&OnXError);

        int screen = X11.XDefaultScreen(display);
        nuint root = X11.XRootWindow(display, screen);
        var monitors = Monitors.List(display, root, screen);
        float scale = density ?? DefaultDensity(display);

        var windows = new List<SkyWindow>();
        nuint deleteAtom = X11.XInternAtom(display, "WM_DELETE_WINDOW", false);

        switch (mode)
        {
            case Mode.Embedded:
            case Mode.Root:
            {
                nuint target = mode == Mode.Root ? root : windowId;
                LastXError = 0;
                if (X11.XGetWindowAttributes(display, target, out var attr) == 0 || LastXError != 0)
                    throw new InvalidOperationException($"No X window 0x{target:x}.");
                X11.XSelectInput(display, target, (nint)X11.StructureNotifyMask);
                X11.XTranslateCoordinates(display, target, root, 0, 0, out int rx, out int ry, out _);
                windows.Add(new SkyWindow(display, target, owned: false)
                {
                    ScreenIndex = Monitors.IndexOf(monitors, rx, ry, attr.width, attr.height),
                    // XScreenSaver's settings dialog shows hacks in a small preview pane.
                    Preview = attr.width < 640 && mode == Mode.Embedded,
                });
                break;
            }
            case Mode.FullScreen:
            {
                nuint cursor = BlankCursor(display, root);
                for (int i = 0; i < monitors.Length; i++)
                {
                    var m = monitors[i];
                    var swa = new X11.XSetWindowAttributes
                    {
                        background_pixel = X11.XBlackPixel(display, screen),
                        override_redirect = 1,
                        event_mask = (nint)(X11.KeyPressMask | X11.ButtonPressMask | X11.PointerMotionMask |
                                            X11.StructureNotifyMask | X11.ExposureMask),
                        cursor = cursor,
                    };
                    nuint w = X11.XCreateWindow(display, root, m.X, m.Y, (uint)m.Width, (uint)m.Height, 0,
                        X11.XDefaultDepth(display, screen), X11.InputOutput, X11.XDefaultVisual(display, screen),
                        (nuint)(X11.CWBackPixel | X11.CWOverrideRedirect | X11.CWEventMask | X11.CWCursor), ref swa);
                    X11.XStoreName(display, w, "Alien Skies");
                    X11.XMapRaised(display, w);
                    windows.Add(new SkyWindow(display, w, owned: true) { ScreenIndex = i });
                }
                X11.XSync(display, false);
                // Override-redirect windows never get the focus, so take the keyboard to hear key presses.
                X11.XGrabKeyboard(display, windows[0].Window, false, 1, 1, 0);
                break;
            }
            default:
            {
                var swa = new X11.XSetWindowAttributes
                {
                    background_pixel = X11.XBlackPixel(display, screen),
                    event_mask = (nint)(X11.KeyPressMask | X11.StructureNotifyMask | X11.ExposureMask),
                };
                nuint w = X11.XCreateWindow(display, root, 0, 0, 1280, 720, 0,
                    X11.XDefaultDepth(display, screen), X11.InputOutput, X11.XDefaultVisual(display, screen),
                    (nuint)(X11.CWBackPixel | X11.CWEventMask), ref swa);
                X11.XStoreName(display, w, "Alien Skies");
                X11.XSetWMProtocols(display, w, &deleteAtom, 1);
                SetWmClass(display, w);
                X11.XMapRaised(display, w);
                windows.Add(new SkyWindow(display, w, owned: true) { ScreenIndex = 0 });
                break;
            }
        }

        // One process per monitor under XScreenSaver: the same seed keeps their tours on the same planets.
        int? seed = mode == Mode.Embedded ? (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30) : null;
        var scene = new SkyScene(settings, seed);

        using var term = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; _stop = true; });
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, c => { c.Cancel = true; _stop = true; });

        var clock = Stopwatch.StartNew();
        var frame = TimeSpan.FromSeconds(1 / frameRate);
        (int X, int Y)? pointerAnchor = null;
        string? finalSnapshot = null;

        while (!_stop)
        {
            var started = clock.Elapsed;

            while (X11.XPending(display) > 0)
            {
                X11.XNextEvent(display, out var ev);
                switch (ev.type)
                {
                    case X11.KeyPress when mode is Mode.FullScreen or Mode.Window:
                    case X11.ButtonPress when mode == Mode.FullScreen:
                    case X11.ClientMessage when (nuint)ev.client_data0 == deleteAtom:
                        _stop = true;
                        break;
                    case X11.MotionNotify when mode == Mode.FullScreen:
                        // Mapping the windows under the pointer produces motion events of its own; quit on a real move.
                        pointerAnchor ??= (ev.x_root, ev.y_root);
                        if (Math.Abs(ev.x_root - pointerAnchor.Value.X) + Math.Abs(ev.y_root - pointerAnchor.Value.Y) > 12)
                            _stop = true;
                        break;
                    case X11.DestroyNotify:
                        foreach (var w in windows.Where(w => w.Window == ev.window)) w.MarkGone();
                        break;
                }
            }
            if (_stop) break;

            if (exitAfter > 0 && clock.Elapsed.TotalSeconds >= exitAfter)
            {
                finalSnapshot = snapshot;
                _stop = true;
            }

            scene.Tick();
            bool any = false;
            for (int i = 0; i < windows.Count; i++)
                any |= windows[i].Render(scene, settings, scale, i == 0 ? finalSnapshot : null);
            if (!any && windows.All(w => w.Gone)) break;

            // Waiting for the server each frame keeps a slow X connection from queueing up frames.
            X11.XSync(display, false);

            var spare = frame - (clock.Elapsed - started);
            if (spare > TimeSpan.Zero && !_stop) Thread.Sleep(spare);
        }

        if (snapshot is not null && finalSnapshot is null && windows.FirstOrDefault() is { Gone: false } first)
            first.Render(scene, settings, scale, snapshot);

        foreach (var w in windows) w.Dispose();
        X11.XCloseDisplay(display);
        return 0;
    }

    [UnmanagedCallersOnly]
    private static int OnXError(nint display, nint errorEvent)
    {
        LastXError = X11.ErrorCode(errorEvent);
        return 0;
    }

    /// <summary>Xft.dpi / 96 (what GNOME, KDE and xrdb set for HiDPI), at least 1.</summary>
    private static float DefaultDensity(nint display)
    {
        var text = Marshal.PtrToStringUTF8(X11.XGetDefault(display, "Xft", "dpi"));
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dpi) && dpi > 0
            ? (float)Math.Clamp(dpi / 96.0, 1, 4)
            : 1f;
    }

    private static nuint BlankCursor(nint display, nuint root)
    {
        nuint pixmap = X11.XCreatePixmap(display, root, 1, 1, 1);
        var black = new X11.XColor();
        nuint cursor = X11.XCreatePixmapCursor(display, pixmap, pixmap, ref black, ref black, 0, 0);
        X11.XFreePixmap(display, pixmap);
        return cursor;
    }

    private static void SetWmClass(nint display, nuint window)
    {
        // WM_CLASS is two NUL-terminated strings: instance and class. Matches alienskies.desktop's StartupWMClass.
        var bytes = "alienskies\0AlienSkies\0"u8;
        fixed (byte* p = bytes)
            X11.XChangeProperty(display, window, X11.XInternAtom(display, "WM_CLASS", false),
                X11.XInternAtom(display, "STRING", false), 8, X11.PropModeReplace, p, bytes.Length);
    }

    private static int OpenSettings()
    {
        if (!File.Exists(SaverSettings.FilePath)) SaverSettings.Load().Save();
        Console.WriteLine(SaverSettings.FilePath);
        try
        {
            using var p = Process.Start(new ProcessStartInfo("xdg-open", [SaverSettings.FilePath]) { UseShellExecute = false });
        }
        catch
        {
            // No desktop opener (a server, or a minimal window manager): the path printed above is enough.
        }
        return 0;
    }

    private static void ListSettings()
    {
        var settings = SaverSettings.Load();
        string? group = null;
        foreach (var f in SettingsSchema.Fields(settings))
        {
            if (f.Group != group)
            {
                group = f.Group;
                Console.WriteLine();
                Console.WriteLine($"[{group}]");
            }
            var value = Convert.ToString(f.Property.GetValue(settings), CultureInfo.InvariantCulture);
            string kind = f.Kind == SettingsSchema.Kind.Choice && f.Property.PropertyType.IsEnum
                ? string.Join("|", f.Choices!)
                : f.Kind == SettingsSchema.Kind.Choice ? "name (see -list-planets)" : f.Kind.ToString().ToLowerInvariant();
            Console.WriteLine($"  {f.Property.Name} = {value}    ({f.Label}; {kind})");
            if (f.Help is not null) Console.WriteLine($"      {f.Help}");
        }
        Console.WriteLine();
        Console.WriteLine($"File: {SaverSettings.FilePath}");
    }

    private static object? ParseValue(string text) =>
        bool.TryParse(text, out var b) ? b
        : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d
        : text;

    private static double ParseDouble(string option, string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d)
            ? d
            : throw new ArgumentException($"{option} needs a number, not \"{text}\".");

    private static nuint? ParseWindowId(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        bool hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        return ulong.TryParse(hex ? text[2..] : text, hex ? NumberStyles.HexNumber : NumberStyles.Integer,
            CultureInfo.InvariantCulture, out var id) && id != 0 ? (nuint)id : null;
    }

    private static string Version() =>
        typeof(Program).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0]
        ?? "unknown";
}

/// <summary>Source-generated JSON for the -set overrides (NativeAOT cannot serialize object values by reflection).</summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(Dictionary<string, object?>))]
[System.Text.Json.Serialization.JsonSerializable(typeof(bool))]
[System.Text.Json.Serialization.JsonSerializable(typeof(double))]
[System.Text.Json.Serialization.JsonSerializable(typeof(string))]
internal sealed partial class OverridesJson : System.Text.Json.Serialization.JsonSerializerContext;

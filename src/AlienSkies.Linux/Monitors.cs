using System.Runtime.InteropServices;

namespace AlienSkies.Linux;

/// <summary>A monitor's rectangle in root-window coordinates.</summary>
internal readonly record struct Monitor(int X, int Y, int Width, int Height)
{
    public bool Contains(int x, int y) => x >= X && y >= Y && x < X + Width && y < Y + Height;
}

/// <summary>
/// The monitors of the X screen, left to right (then top to bottom), from XRandR 1.5 when libXrandr is installed.
/// Without it, or on a server without RandR, the whole screen counts as one monitor.
/// </summary>
internal static unsafe class Monitors
{
    // XRRMonitorInfo on LP64: Atom name; Bool primary, automatic; int noutput, x, y, width, height, mwidth, mheight; RROutput* outputs.
    private const int InfoSize = 56;

    public static Monitor[] List(nint display, nuint root, int screen)
    {
        var whole = new[] { new Monitor(0, 0, X11.XDisplayWidth(display, screen), X11.XDisplayHeight(display, screen)) };
        try
        {
            if (!NativeLibrary.TryLoad("libXrandr.so.2", out var lib)) return whole;
            if (!NativeLibrary.TryGetExport(lib, "XRRGetMonitors", out var get) ||
                !NativeLibrary.TryGetExport(lib, "XRRFreeMonitors", out var free)) return whole;

            int count;
            var info = ((delegate* unmanaged<nint, nuint, int, int*, nint>)get)(display, root, 1, &count);
            if (info == 0) return whole;
            var list = new List<Monitor>();
            for (int i = 0; i < count; i++)
            {
                var p = (byte*)info + i * InfoSize;
                int x = *(int*)(p + 20), y = *(int*)(p + 24), w = *(int*)(p + 28), h = *(int*)(p + 32);
                if (w > 0 && h > 0) list.Add(new Monitor(x, y, w, h));
            }
            ((delegate* unmanaged<nint, void>)free)(info);
            return list.Count == 0 ? whole : [.. list.OrderBy(m => m.X).ThenBy(m => m.Y)];
        }
        catch
        {
            return whole;
        }
    }

    /// <summary>Index of the monitor holding the centre of a rectangle, or 0.</summary>
    public static int IndexOf(Monitor[] monitors, int x, int y, int width, int height)
    {
        int cx = x + width / 2, cy = y + height / 2;
        for (int i = 0; i < monitors.Length; i++)
            if (monitors[i].Contains(cx, cy)) return i;
        return 0;
    }
}

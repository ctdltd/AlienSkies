using System.Runtime.InteropServices;

namespace AlienSkies.Linux;

/// <summary>
/// The few Xlib calls the saver needs, declared by hand so the program depends on nothing but libX11.so.6
/// (present on every X11 and XWayland desktop). Struct offsets are for LP64 Linux, where C long is pointer-sized.
/// </summary>
internal static unsafe partial class X11
{
    private const string Lib = "libX11.so.6";

    public const int ZPixmap = 2;
    public const int LSBFirst = 0;
    public const int InputOutput = 1;
    public const int PropModeReplace = 0;
    public const int IsViewable = 2;

    // Event masks
    public const long KeyPressMask = 1L << 0;
    public const long ButtonPressMask = 1L << 2;
    public const long PointerMotionMask = 1L << 6;
    public const long ExposureMask = 1L << 15;
    public const long StructureNotifyMask = 1L << 17;

    // Event types
    public const int KeyPress = 2;
    public const int ButtonPress = 4;
    public const int MotionNotify = 6;
    public const int DestroyNotify = 17;
    public const int ClientMessage = 33;

    // XSetWindowAttributes value mask
    public const ulong CWBackPixel = 1 << 1;
    public const ulong CWOverrideRedirect = 1 << 9;
    public const ulong CWEventMask = 1 << 11;
    public const ulong CWCursor = 1 << 14;

    [StructLayout(LayoutKind.Sequential)]
    public struct XWindowAttributes
    {
        public int x, y, width, height, border_width, depth;
        public nint visual;
        public nuint root;
        public int @class, bit_gravity, win_gravity, backing_store;
        public nuint backing_planes, backing_pixel;
        public int save_under;
        public nuint colormap;
        public int map_installed, map_state;
        public nint all_event_masks, your_event_mask, do_not_propagate_mask;
        public int override_redirect;
        public nint screen;
    }

    /// <summary>Xlib's Visual: only the masks are read.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Visual
    {
        public nint ext_data;
        public nuint visualid;
        public int @class;
        public nuint red_mask, green_mask, blue_mask;
        public int bits_per_rgb, map_entries;
    }

    /// <summary>The leading, fixed part of XImage (the function table that follows is never touched).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct XImage
    {
        public int width, height, xoffset, format;
        public nint data;
        public int byte_order, bitmap_unit, bitmap_bit_order, bitmap_pad, depth, bytes_per_line, bits_per_pixel;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XSetWindowAttributes
    {
        public nuint background_pixmap, background_pixel, border_pixmap, border_pixel;
        public int bit_gravity, win_gravity, backing_store;
        public nuint backing_planes, backing_pixel;
        public int save_under;
        public nint event_mask, do_not_propagate_mask;
        public int override_redirect;
        public nuint colormap, cursor;
    }

    /// <summary>XEvent is a union padded to 24 longs.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 192)]
    public struct XEvent
    {
        [FieldOffset(0)] public int type;
        [FieldOffset(32)] public nuint window;
        // XMotionEvent / XButtonEvent / XKeyEvent
        [FieldOffset(72)] public int x_root;
        [FieldOffset(76)] public int y_root;
        // XClientMessageEvent: data.l[0]
        [FieldOffset(56)] public nint client_data0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XColor
    {
        public nuint pixel;
        public ushort red, green, blue;
        public byte flags, pad;
    }

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint XOpenDisplay(string? name);
    [LibraryImport(Lib)] public static partial int XCloseDisplay(nint display);
    [LibraryImport(Lib)] public static partial int XDefaultScreen(nint display);
    [LibraryImport(Lib)] public static partial nuint XRootWindow(nint display, int screen);
    [LibraryImport(Lib)] public static partial nint XDefaultVisual(nint display, int screen);
    [LibraryImport(Lib)] public static partial int XDefaultDepth(nint display, int screen);
    [LibraryImport(Lib)] public static partial int XDisplayWidth(nint display, int screen);
    [LibraryImport(Lib)] public static partial int XDisplayHeight(nint display, int screen);
    [LibraryImport(Lib)] public static partial nuint XBlackPixel(nint display, int screen);

    [LibraryImport(Lib)] public static partial int XGetWindowAttributes(nint display, nuint window, out XWindowAttributes attributes);
    [LibraryImport(Lib)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool XTranslateCoordinates(nint display, nuint src, nuint dest, int x, int y, out int destX, out int destY, out nuint child);

    [LibraryImport(Lib)]
    public static partial nuint XCreateWindow(nint display, nuint parent, int x, int y, uint width, uint height, uint border,
        int depth, uint @class, nint visual, nuint valueMask, ref XSetWindowAttributes attributes);
    [LibraryImport(Lib)] public static partial int XDestroyWindow(nint display, nuint window);
    [LibraryImport(Lib)] public static partial int XMapRaised(nint display, nuint window);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial int XStoreName(nint display, nuint window, string name);
    [LibraryImport(Lib)] public static partial int XSelectInput(nint display, nuint window, nint mask);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nuint XInternAtom(nint display, string name, [MarshalAs(UnmanagedType.Bool)] bool onlyIfExists);
    [LibraryImport(Lib)] public static partial int XSetWMProtocols(nint display, nuint window, nuint* protocols, int count);
    [LibraryImport(Lib)]
    public static partial int XChangeProperty(nint display, nuint window, nuint property, nuint type, int format, int mode, void* data, int count);
    [LibraryImport(Lib)] public static partial int XSetInputFocus(nint display, nuint window, int revertTo, nuint time);
    [LibraryImport(Lib)]
    public static partial int XGrabKeyboard(nint display, nuint window, [MarshalAs(UnmanagedType.Bool)] bool ownerEvents, int pointerMode, int keyboardMode, nuint time);

    [LibraryImport(Lib)] public static partial nuint XCreatePixmap(nint display, nuint drawable, uint width, uint height, uint depth);
    [LibraryImport(Lib)] public static partial int XFreePixmap(nint display, nuint pixmap);
    [LibraryImport(Lib)]
    public static partial nuint XCreatePixmapCursor(nint display, nuint source, nuint mask, ref XColor fg, ref XColor bg, uint x, uint y);

    [LibraryImport(Lib)] public static partial nint XCreateGC(nint display, nuint drawable, nuint valueMask, nint values);
    [LibraryImport(Lib)] public static partial int XFreeGC(nint display, nint gc);
    [LibraryImport(Lib)]
    public static partial nint XCreateImage(nint display, nint visual, uint depth, int format, int offset, nint data,
        uint width, uint height, int bitmapPad, int bytesPerLine);
    [LibraryImport(Lib)]
    public static partial int XPutImage(nint display, nuint drawable, nint gc, nint image, int srcX, int srcY, int destX, int destY, uint width, uint height);
    [LibraryImport(Lib)] public static partial int XFree(nint data);

    [LibraryImport(Lib)] public static partial int XPending(nint display);
    [LibraryImport(Lib)] public static partial int XNextEvent(nint display, out XEvent ev);
    [LibraryImport(Lib)] public static partial int XFlush(nint display);
    [LibraryImport(Lib)] public static partial int XSync(nint display, [MarshalAs(UnmanagedType.Bool)] bool discard);
    [LibraryImport(Lib)] public static partial int XConnectionNumber(nint display);

    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] public static partial nint XGetDefault(nint display, string program, string option);

    [LibraryImport(Lib)] public static partial nint XSetErrorHandler(delegate* unmanaged<nint, nint, int> handler);

    /// <summary>XErrorEvent: error_code is the byte at offset 32 on LP64.</summary>
    public static byte ErrorCode(nint errorEvent) => Marshal.ReadByte(errorEvent, 32);

    public const byte BadWindow = 3;
    public const byte BadDrawable = 9;
}

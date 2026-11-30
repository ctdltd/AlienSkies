using System.Runtime.InteropServices;
using AlienSkies.Rendering;
using SkiaSharp;

namespace AlienSkies.Linux;

/// <summary>
/// One X11 window the sky is drawn into: either one we created (full screen or windowed) or one somebody else
/// owns (the window XScreenSaver hands its hacks, the root window, or a preview pane). Each frame is rendered by
/// Skia into a client-side buffer and sent with XPutImage, which works on every X server and on XWayland.
/// </summary>
internal sealed unsafe class SkyWindow : IDisposable
{
    private readonly nint _display;
    private readonly nint _gc;
    private readonly SkyRenderer _renderer = new();
    private nint _image;
    private nint _pixels;
    private int _width, _height, _stride;
    private SKColorType _colorType;

    public nuint Window { get; }
    public bool Owned { get; }
    public int ScreenIndex { get; set; }
    public bool Preview { get; set; }

    /// <summary>Set once the window has gone (destroyed by its owner).</summary>
    public bool Gone { get; private set; }

    public SkyWindow(nint display, nuint window, bool owned)
    {
        _display = display;
        Window = window;
        Owned = owned;
        _gc = X11.XCreateGC(display, window, 0, 0);
    }

    /// <summary>Draws one frame. Returns false when the window no longer exists.</summary>
    public bool Render(SkyScene scene, SaverSettings settings, float density, string? snapshotPath)
    {
        if (Gone) return false;
        Program.LastXError = 0;
        if (X11.XGetWindowAttributes(_display, Window, out var attr) == 0 || Program.LastXError != 0)
        {
            Gone = true;
            return false;
        }
        if (attr.map_state != X11.IsViewable || attr.width <= 0 || attr.height <= 0) return true;

        if (attr.width != _width || attr.height != _height || _image == 0) Allocate(attr);

        var info = new SKImageInfo(_width, _height, _colorType, SKAlphaType.Premul);
        using (var surface = SKSurface.Create(info, _pixels, _stride)
                             ?? throw new InvalidOperationException("Could not wrap the frame buffer in a Skia surface."))
        {
            double offset = settings.PanoramaAcrossMonitors && !Preview ? ScreenIndex * settings.FieldOfViewDeg : 0;
            _renderer.Draw(surface.Canvas, new SKSizeI(_width, _height), scene, settings, offset, Preview ? 0.5f : density);
            surface.Canvas.Flush();
            if (snapshotPath is not null) Save(surface, snapshotPath);
        }

        X11.XPutImage(_display, Window, _gc, _image, 0, 0, 0, 0, (uint)_width, (uint)_height);
        return true;
    }

    private void Allocate(X11.XWindowAttributes attr)
    {
        FreeImage();
        var visual = *(X11.Visual*)attr.visual;
        if (attr.depth < 24)
            throw new NotSupportedException($"Alien Skies needs a 24- or 32-bit TrueColor display; this window is {attr.depth}-bit.");
        // Pixels are written in memory order B,G,R,A (Bgra8888) when red is the high byte of a little-endian word, else R,G,B,A.
        _colorType = visual.red_mask == 0xff0000 ? SKColorType.Bgra8888
                   : visual.red_mask == 0x0000ff ? SKColorType.Rgba8888
                   : throw new NotSupportedException($"Unsupported visual (red mask 0x{visual.red_mask:x}).");

        _width = attr.width;
        _height = attr.height;
        _stride = _width * 4;
        _pixels = (nint)NativeMemory.AllocZeroed((nuint)(_stride * _height));
        _image = X11.XCreateImage(_display, attr.visual, (uint)attr.depth, X11.ZPixmap, 0, _pixels,
            (uint)_width, (uint)_height, 32, _stride);
        if (_image == 0) throw new InvalidOperationException("XCreateImage failed.");
        var img = (X11.XImage*)_image;
        if (img->bits_per_pixel != 32)
            throw new NotSupportedException($"Unsupported pixel format ({img->bits_per_pixel} bits per pixel).");
        img->byte_order = X11.LSBFirst; // our buffer is little-endian; Xlib swaps for a big-endian server
    }

    private static void Save(SKSurface surface, string path)
    {
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        using var file = File.Create(path);
        data.SaveTo(file);
    }

    private void FreeImage()
    {
        if (_image != 0)
        {
            ((X11.XImage*)_image)->data = 0; // the pixels are ours; XFree only releases the XImage header
            X11.XFree(_image);
            _image = 0;
        }
        if (_pixels != 0)
        {
            NativeMemory.Free((void*)_pixels);
            _pixels = 0;
        }
    }

    public void MarkGone() => Gone = true;

    public void Dispose()
    {
        FreeImage();
        _renderer.Dispose();
        if (!Gone)
        {
            X11.XFreeGC(_display, _gc);
            if (Owned) X11.XDestroyWindow(_display, Window);
        }
    }
}

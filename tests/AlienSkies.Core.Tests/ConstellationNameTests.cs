using AlienSkies.Rendering;
using SkiaSharp;

namespace AlienSkies.Core.Tests;

public class ConstellationNameTests
{
    private static SaverSettings Settings(bool lines, bool names) => new()
    {
        TimeScale = 0,
        PlanetName = "alf Cen A (hypothetical Earth)",
        ViewAzimuthDeg = 0, ViewAltitudeDeg = 35,
        ShowInfo = false, ShowMilkyWay = false, ShowSiblingPlanets = false,
        ShowConstellations = lines, ShowConstellationNames = names,
    };

    private static byte[] Pixels(SaverSettings s)
    {
        var size = new SKSizeI(640, 360);
        using var surface = SKSurface.Create(new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkyRenderer();
        renderer.Draw(surface.Canvas, size, new SkyScene(s), s, 0);
        using var img = surface.Snapshot();
        using var pixmap = img.PeekPixels();
        return pixmap.GetPixelSpan().ToArray();
    }

    private static int Differing(byte[] a, byte[] b)
    {
        int n = 0;
        for (int i = 0; i < a.Length; i += 4)
            if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2]) n++;
        return n;
    }

    [Fact]
    public void NamesAreOnByDefault() => Assert.True(new SaverSettings().ShowConstellationNames);

    [Fact]
    public void Names_AreDrawnWithTheFigures()
    {
        int changed = Differing(Pixels(Settings(true, false)), Pixels(Settings(true, true)));
        Assert.True(changed > 200, $"names changed only {changed} pixels");
    }

    // Names (and the Sun pointer) used to clamp with a minimum above the maximum on canvases too small to hold them,
    // which threw ArgumentException. A tiny canvas, like a small widget preview, must just draw.
    [Theory]
    [InlineData(100, 100)]
    [InlineData(40, 40)]
    [InlineData(8, 8)]
    public void TinyCanvas_DrawsWithoutThrowing(int width, int height)
    {
        var s = Settings(true, true);
        s.ShowInfo = true;
        var size = new SKSizeI(width, height);
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var renderer = new SkyRenderer();
        renderer.Draw(surface.Canvas, size, new SkyScene(s), s, 0);
    }

    [Fact]
    public void Names_NeedTheFigures() =>
        Assert.Equal(0, Differing(Pixels(Settings(false, false)), Pixels(Settings(false, true))));
}

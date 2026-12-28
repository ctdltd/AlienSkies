using SkiaSharp;

namespace AlienSkies.Rendering;

/// <summary>
/// Constellation names. While the figures are drawn, every on-screen star of each figure is collected; afterwards each
/// constellation with at least two such stars gets its name at their centroid, so a figure cut by the screen edge is
/// named where you can see it. Names go on after the stars, keeping clear of star and planet labels; figures showing more
/// stars claim their spot first, and a name with no free spot at or just above or below its centroid is left out.
/// </summary>
public sealed partial class SkyRenderer
{
    private readonly Dictionary<string, List<SKPoint>> _figureStars = new();
    private readonly List<SKRect> _placedNames = new();
    private readonly List<(string Name, SKPoint At, int Count)> _nameCandidates = new();

    private void BeginConstellationNames()
    {
        foreach (var list in _figureStars.Values) list.Clear();
    }

    /// <summary>Records a figure star at screen point <paramref name="p"/> if it is on screen.</summary>
    private void AddFigureStar(string constellation, SKPoint p, SKSizeI size)
    {
        if (p.X < 0 || p.Y < 0 || p.X > size.Width || p.Y > size.Height) return;
        if (!_figureStars.TryGetValue(constellation, out var list)) _figureStars[constellation] = list = new List<SKPoint>(16);
        // A star joins several segments of its figure; count it once.
        foreach (var q in list)
            if (Math.Abs(q.X - p.X) < 0.5f && Math.Abs(q.Y - p.Y) < 0.5f) return;
        list.Add(p);
    }

    private void DrawConstellationNames(SKCanvas canvas, SKSizeI size, SKColor color, float density)
    {
        _nameCandidates.Clear();
        foreach (var (name, list) in _figureStars)
        {
            if (list.Count < 2) continue;
            float x = 0, y = 0;
            foreach (var p in list) { x += p.X; y += p.Y; }
            _nameCandidates.Add((name, new SKPoint(x / list.Count, y / list.Count), list.Count));
        }
        if (_nameCandidates.Count == 0) return;
        _nameCandidates.Sort((a, b) => b.Count != a.Count ? b.Count.CompareTo(a.Count) : string.CompareOrdinal(a.Name, b.Name));

        using var font = new SKFont(_typeface, 11 * density);
        _fill.Color = color;
        float pad = 3 * density;
        float h = font.Size;
        foreach (var (name, at, _) in _nameCandidates)
        {
            string text = name.ToUpperInvariant();
            float w = font.MeasureText(text);
            // A name wider or taller than the canvas can't be kept whole on screen (and would make the
            // clamps below throw, since their minimum would exceed their maximum), so leave it out.
            if (w + 2 * pad > size.Width || h + 2 * pad > size.Height) continue;
            // The centroid first; if a star or planet label (or another name) is there, just above or below it.
            foreach (float dy in (ReadOnlySpan<float>)[0, -1.6f, 1.6f])
            {
                // Keep the whole name on screen.
                float cx = Math.Clamp(at.X, w / 2 + pad, size.Width - w / 2 - pad);
                float cy = Math.Clamp(at.Y + dy * h, h + pad, size.Height - pad);
                var box = new SKRect(cx - w / 2 - pad, cy - h / 2 - pad, cx + w / 2 + pad, cy + h / 2 + pad);
                if (Clashes(box)) continue;
                _placedNames.Add(box);
                canvas.DrawText(text, cx, cy + h * 0.35f, SKTextAlign.Center, font, _fill);
                break;
            }
        }
    }

    private bool Clashes(SKRect box)
    {
        foreach (var r in _placedNames)
            if (r.IntersectsWith(box)) return true;
        return false;
    }

    /// <summary>Marks a left-aligned label drawn at baseline (<paramref name="x"/>, <paramref name="y"/>) so constellation names keep off it.</summary>
    private void ReserveLabel(string text, float x, float y, SKFont font) =>
        _placedNames.Add(new SKRect(x, y - font.Size, x + font.MeasureText(text), y + font.Size * 0.3f));
}

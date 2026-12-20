using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// Where to look for our Sun from another system: which constellation figure it sits among (the figures re-projected onto
/// this sky, so the "Cassiopeia" seen from α Centauri is the warped one drawn there) and how it ranks among the night-sky stars.
/// </summary>
public static class SolGuide
{
    /// <summary>How far from a figure's nearest line the Sun can be and still count as "in" that constellation.</summary>
    public const double FigureReachDeg = 10;

    /// <summary>Fainter than this, the Sun needs binoculars or a telescope.</summary>
    public const double NakedEyeMagnitude = 6.5;

    /// <summary>
    /// The constellation whose figure lines pass closest to <paramref name="direction"/>, if one comes within
    /// <paramref name="reachDeg"/>; null when the Sun is out among stars no figure uses.
    /// </summary>
    /// <param name="stars">This sky's stars by id; segments with a star missing are skipped.</param>
    public static string? NearestFigure(Vector3d direction,
                                        IReadOnlyList<(string Constellation, string FromId, string ToId)> lines,
                                        IReadOnlyDictionary<string, VisibleStar> stars,
                                        double reachDeg = FigureReachDeg)
    {
        string? best = null;
        double bestRad = reachDeg * Units.Deg;
        foreach (var (constellation, a, b) in lines)
        {
            if (!stars.TryGetValue(a, out var sa) || !stars.TryGetValue(b, out var sb)) continue;
            double d = ArcDistance(direction, sa.Direction, sb.Direction);
            if (d < bestRad) (best, bestRad) = (constellation, d);
        }
        return best;
    }

    /// <summary>
    /// 1 when the Sun is the brightest star in the night sky here, 2 when one star outshines it, and so on.
    /// The system's own suns are not night-sky stars and are not in <paramref name="stars"/>.
    /// </summary>
    public static int BrightnessRank(IEnumerable<VisibleStar> stars, VisibleStar sol)
    {
        int brighter = 0;
        foreach (var s in stars)
            if (!s.IsSol && s.ApparentMagnitude < sol.ApparentMagnitude) brighter++;
        return brighter + 1;
    }

    /// <summary>"1st", "2nd", "23rd", "111th".</summary>
    public static string Ordinal(int n)
    {
        int tens = n % 100;
        string suffix = tens is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
        return $"{n:#,0}{suffix}";
    }

    /// <summary>Angle (radians) from unit vector <paramref name="p"/> to the shorter great-circle arc from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static double ArcDistance(Vector3d p, Vector3d a, Vector3d b)
    {
        var n = Vector3d.Cross(a, b);
        double len = n.Length;
        if (len > 1e-12)
        {
            n /= len;
            // Foot of the perpendicular from p onto the great circle; it counts only if it falls between a and b.
            var foot = p - n * Vector3d.Dot(p, n);
            if (foot.Length > 1e-12 &&
                Vector3d.Dot(Vector3d.Cross(a, foot), n) >= 0 && Vector3d.Dot(Vector3d.Cross(foot, b), n) >= 0)
                return System.Math.Abs(System.Math.Asin(System.Math.Clamp(Vector3d.Dot(p, n), -1, 1)));
        }
        return System.Math.Min(Angle(p, a), Angle(p, b));
    }

    private static double Angle(Vector3d u, Vector3d v) => System.Math.Acos(System.Math.Clamp(Vector3d.Dot(u, v), -1, 1));
}

using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A galaxy of the Local Group as a simple model: an exponential disc with spiral arms (or a bar and patches), a round
/// bulge and a thin dust layer, placed and tilted as it really is. From outside it is drawn as a picture lying in its
/// disc plane; a planet inside one gets made-up stars (<see cref="GalaxyStars"/>) and the glow of the rest
/// (<see cref="GalaxyGlow"/>). Sizes, light and tilt are measured; the exact course of the arms is drawn to look right.
/// </summary>
/// <param name="DistanceParsecs">Distance of the centre from the Sun.</param>
/// <param name="Pole">Unit normal of the disc (ICRS): the side it turns anticlockwise seen from, so arms trail the other way.</param>
/// <param name="AbsoluteV">Integrated absolute V magnitude.</param>
/// <param name="BulgeFraction">Share of the light in the bulge.</param>
/// <param name="DiscScaleParsecs">Exponential scale length of the disc.</param>
/// <param name="Youth">How many bright main-sequence stars there are per old star, against the Sun's neighbourhood (a judgement
/// from how fast the galaxy makes stars).</param>
public sealed record Galaxy(
    string Name, double RaDeg, double DecDeg, double DistanceParsecs, Vector3d Pole,
    double AbsoluteV, double BulgeFraction, double BulgeRadiusParsecs, double DiscScaleParsecs, double Youth)
{
    /// <summary>Number of spiral arms (0 for an irregular galaxy) and how steeply they open.</summary>
    public int Arms { get; init; }
    public double PitchDeg { get; init; } = 12;
    /// <summary>0 = smooth disc, 1 = strong arms.</summary>
    public double ArmContrast { get; init; }
    /// <summary>How patchy the disc is, 0 to 1.</summary>
    public double Clumpiness { get; init; } = 0.4;
    /// <summary>Half length of a central bar (0 for none), and its angle in the disc from <see cref="AxisX"/>.</summary>
    public double BarParsecs { get; init; }
    public double BarAngleDeg { get; init; }
    /// <summary>Radius of a bright ring of young stars (0 for none).</summary>
    public double RingParsecs { get; init; }

    /// <summary>Scale heights of the disc's light and of its dust.</summary>
    public const double LightHeight = 250, DustHeight = 100;

    /// <summary>
    /// The Milky Way from outside: 8.18 kpc to the centre, scale length 2.6 kpc, and enough light to give the measured
    /// 24 L☉/pc² at the Sun (Flynn et al. 2006). The bar's near end lies 28° from the line
    /// between the centre and the Sun, on the side of galactic longitude 0 to 90° (Bland-Hawthorn &amp; Gerhard 2016).
    /// </summary>
    public static readonly Galaxy MilkyWay = new("Milky Way", 266.41683, -29.00781, 8178,
        Galactic.ToIcrs(-Vector3d.UnitZ), -21.2, 0.15, 900, 2600, 1)
        { Arms = 4, PitchDeg = 12, ArmContrast = 0.75, Clumpiness = 0.45, BarParsecs = 4500, BarAngleDeg = 28 };

    /// <summary>Distance 49.6 kpc (Pietrzyński et al. 2019); tilt 34.7°, line of nodes 129.9°, scale 1.5 kpc (van der Marel et al. 2002).</summary>
    public static readonly Galaxy LargeMagellanicCloud = new("Large Magellanic Cloud", 80.894, -69.756, 49_590,
        PoleFrom(80.894, -69.756, 34.7, 309.9, 39.9), -18.4, 0.02, 500, 1500, 2.5)
        { Arms = 1, PitchDeg = 18, ArmContrast = 0.45, Clumpiness = 0.8, BarParsecs = 1600, BarAngleDeg = -20 };

    /// <summary>Distance 62.4 kpc (Graczyk et al. 2020). An irregular stretched along our line of sight; a tilted disc stands in for it.</summary>
    public static readonly Galaxy SmallMagellanicCloud = new("Small Magellanic Cloud", 13.187, -72.829, 62_440,
        PoleFrom(13.187, -72.829, 55, 45, 135), -16.8, 0, 300, 1000, 2)
        { Clumpiness = 0.9, BarParsecs = 1200 };

    /// <summary>Distance 776 kpc; tilt 77°, near side north-west; scale 5.3 kpc and bulge 1.0 kpc, a quarter of the light (Courteau et al. 2011).</summary>
    public static readonly Galaxy Andromeda = new("Andromeda Galaxy", 10.6847, 41.2691, 776_000,
        PoleFrom(10.6847, 41.2691, 77, 38, 308), -21.5, 0.25, 1000, 5300, 0.5)
        { Arms = 2, PitchDeg = 8, ArmContrast = 0.55, Clumpiness = 0.35, RingParsecs = 10_500 };

    /// <summary>Distance 840 kpc, M_V −19.3, southern half receding, tilt about 54° (Kam et al. 2017); near side taken so the arms trail.</summary>
    public static readonly Galaxy Triangulum = new("Triangulum Galaxy", 23.4621, 30.6602, 840_000,
        PoleFrom(23.4621, 30.6602, 54, 202, 292), -19.3, 0.02, 300, 1800, 1.6)
        { Arms = 2, PitchDeg = 28, ArmContrast = 0.6, Clumpiness = 0.7 };

    public static IReadOnlyList<Galaxy> Known { get; } =
        [MilkyWay, LargeMagellanicCloud, SmallMagellanicCloud, Andromeda, Triangulum];

    /// <summary>
    /// The disc's spin axis from how it is seen from Earth: its tilt (0 = face-on), the position angle of the end of the long
    /// axis that is receding, and the position angle of the near side. Gas crosses the near side heading for the receding end.
    /// </summary>
    public static Vector3d PoleFrom(double raDeg, double decDeg, double tiltDeg, double recedingPaDeg, double nearPaDeg)
    {
        var (los, north, east) = Equatorial.SkyPlaneBasis(raDeg, decDeg);
        Vector3d OnSky(double pa) => north * System.Math.Cos(pa * Units.Deg) + east * System.Math.Sin(pa * Units.Deg);
        var near = OnSky(nearPaDeg) * System.Math.Cos(tiltDeg * Units.Deg) - los * System.Math.Sin(tiltDeg * Units.Deg);
        return Vector3d.Cross(near, OnSky(recedingPaDeg)).Normalized();
    }

    /// <summary>Heliocentric ICRS position of the centre, in parsecs.</summary>
    public Vector3d Centre => Equatorial.ToCartesian(RaDeg, DecDeg, DistanceParsecs);

    /// <summary>In-plane axis: the direction from the centre toward the Sun, laid into the disc.</summary>
    public Vector3d AxisX
    {
        get
        {
            var toSun = -Centre;
            return (toSun - Pole * Vector3d.Dot(toSun, Pole)).Normalized();
        }
    }

    /// <summary>The other in-plane axis, 90° anticlockwise from <see cref="AxisX"/> seen from the pole.</summary>
    public Vector3d AxisY => Vector3d.Cross(Pole, AxisX);

    public double LuminositySolar => System.Math.Pow(10, -0.4 * (AbsoluteV - Units.SunAbsoluteV));

    /// <summary>Where the picture of the disc ends.</summary>
    public double EdgeParsecs => 5.5 * DiscScaleParsecs;

    /// <summary>A heliocentric position in this galaxy's own frame (x and y in the disc, z along the pole), parsecs.</summary>
    public Vector3d ToDisc(Vector3d heliocentric)
    {
        var rel = heliocentric - Centre;
        return new Vector3d(Vector3d.Dot(rel, AxisX), Vector3d.Dot(rel, AxisY), Vector3d.Dot(rel, Pole));
    }

    /// <summary>How far outside the disc a position is (parsecs): 0 inside it, else the height above it or the distance past its edge.</summary>
    public double Outside(Vector3d heliocentric)
    {
        var p = ToDisc(heliocentric);
        double height = System.Math.Max(0, System.Math.Abs(p.Z) - ThicknessParsecs);
        double beyond = System.Math.Max(0, System.Math.Sqrt(p.X * p.X + p.Y * p.Y) - EdgeParsecs);
        return System.Math.Sqrt(height * height + beyond * beyond);
    }

    /// <summary>Hosts within this height of the disc count as inside the galaxy.</summary>
    public const double ThicknessParsecs = 3000;

    /// <summary>The smooth disc's light in L☉/pc² seen face-on, <paramref name="r"/> parsecs from the centre.</summary>
    public double DiscLight(double r) =>
        LuminositySolar * (1 - BulgeFraction) / (2 * System.Math.PI * DiscScaleParsecs * DiscScaleParsecs) * System.Math.Exp(-r / DiscScaleParsecs);

    /// <summary>The bulge's light per cubic parsec (a Plummer sphere) at <paramref name="r"/> parsecs from the centre.</summary>
    public double BulgeLight(double r)
    {
        double a = BulgeRadiusParsecs;
        return 3 * LuminositySolar * BulgeFraction / (4 * System.Math.PI * a * a * a) * System.Math.Pow(1 + r * r / (a * a), -2.5);
    }

    /// <summary>
    /// The disc with its arms, bar, ring and patches at a point of the disc plane: light in L☉/pc², warmth (0 = blue arms,
    /// 1 = old yellow stars) and dust (1 = as thick as near the Sun).
    /// </summary>
    public (double Light, double Warmth, double Dust) Disc(double x, double y)
    {
        double r = System.Math.Sqrt(x * x + y * y), scale = DiscScaleParsecs;
        double phi = System.Math.Atan2(y, x);
        double light = DiscLight(r);
        var q = new Vector3d(x / scale, y / scale, 0.37 * DiscScaleParsecs / 1000);
        double coarse = MilkyWayModel.Fbm(q * 3.1, 4), fine = MilkyWayModel.Fbm(q * 13 + new Vector3d(5, 2, 9), 4);
        double clumps = 1 + Clumpiness * (1.6 * (coarse - 0.5) + 2.2 * (fine - 0.5));
        double warmth = 0.25 + 0.6 * System.Math.Exp(-r / (0.8 * scale)), dustLane = 0;

        double arms = 1;
        if (Arms > 0)
        {
            double start = System.Math.Max(BarParsecs, 0.4 * scale);
            double inArms = SmoothStep(0.5 * start, 1.2 * start, r);
            // Trailing: the pole's side sees the disc turn anticlockwise, so arms wind clockwise going out.
            double phase = Arms * (phi - BarAngleDeg * Units.Deg + System.Math.Log(System.Math.Max(r, 1) / start) / System.Math.Tan(PitchDeg * Units.Deg))
                           + 3.5 * (coarse - 0.5) + 1.2 * (fine - 0.5);
            double crest = Peak(phase);
            double knots = SmoothStep(0.55, 0.8, fine); // star-forming clouds strung along the arms
            arms = 1 + ArmContrast * inArms * (2.1 * crest * (1 + 1.5 * knots) - 0.75);
            warmth -= 0.45 * inArms * ArmContrast * crest;
            dustLane = inArms * Peak(phase - 0.75); // dust on the arms' inner edge
        }
        if (RingParsecs > 0)
        {
            double ring = System.Math.Exp(-0.5 * System.Math.Pow((r - RingParsecs) / (0.11 * RingParsecs), 2));
            arms += 0.8 * ring;
            warmth -= 0.25 * ring;
            dustLane = System.Math.Max(dustLane, 0.6 * System.Math.Exp(-0.5 * System.Math.Pow((r - 0.88 * RingParsecs) / (0.05 * RingParsecs), 2)));
        }
        light *= System.Math.Max(0.08, arms * clumps) * (1 - 0.55 * dustLane * (0.4 + fine));

        if (BarParsecs > 0)
        {
            double c = System.Math.Cos(BarAngleDeg * Units.Deg), s = System.Math.Sin(BarAngleDeg * Units.Deg);
            double u = (x * c + y * s) / BarParsecs, v = (-x * s + y * c) / (0.3 * BarParsecs);
            double bar = System.Math.Exp(-0.5 * (System.Math.Pow(u * u, 2) * 2 + v * v));
            light += 0.9 * DiscLight(0.5 * BarParsecs) * bar * (0.7 + 0.6 * fine);
            warmth += (0.75 - warmth) * bar * (Youth > 1.5 ? 0.3 : 0.8);
        }
        double dust = DiscLight(r) / 24 * System.Math.Clamp(0.3 + 1.6 * dustLane + 1.6 * (fine - 0.3), 0.1, 3) / System.Math.Sqrt(System.Math.Max(1, Youth));
        return (light, System.Math.Clamp(warmth, 0, 1), System.Math.Min(dust, 6));
    }

    /// <summary>1 on the crest of an arm, falling to 0 between arms; narrower than a cosine. Mean about 0.35.</summary>
    private static double Peak(double phase)
    {
        double c = 0.5 + 0.5 * System.Math.Cos(phase);
        return c * c * (0.6 + 0.4 * c);
    }

    private static double SmoothStep(double e0, double e1, double x)
    {
        double t = System.Math.Clamp((x - e0) / (e1 - e0), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>
    /// How strongly a patch of surface brightness is drawn, 0 to 1, from its light in L☉/pc² along the sight line. Stretched
    /// (the 0.6 power) so the outer arms show, as in the Milky Way band drawn from Earth's neighbourhood; fades out near
    /// 25.3 V mag/arcsec².
    /// </summary>
    public static double Glow(double light)
    {
        const double at20 = 365, faintest = 2.8; // L☉/pc² of 20 and 25.3 mag/arcsec²
        return 0.55 * System.Math.Max(0, System.Math.Pow(System.Math.Max(light, 0) / at20, 0.6) - System.Math.Pow(faintest / at20, 0.6));
    }
}

/// <summary>
/// The sky of a planet far outside the Milky Way's disc: which galaxy it is in, if any, and the galaxies it sees from
/// outside, the Milky Way among them.
/// </summary>
public sealed class GalaxySky
{
    /// <summary>The galaxy the planet is in; null out in the halo, between galaxies.</summary>
    public Galaxy? Inside { get; }

    /// <summary>Host position, heliocentric ICRS parsecs.</summary>
    public Vector3d Position { get; }

    /// <summary>Galaxies seen from outside, farthest first.</summary>
    public IReadOnlyList<Galaxy> Others { get; }

    /// <summary>The made-up stars of the galaxy the planet is in, faint first; empty between galaxies.</summary>
    public IReadOnlyList<VisibleStar> Stars { get; }

    private readonly Lazy<GalaxyGlow?> _glow;

    /// <summary>The unresolved light of the galaxy the planet is in; worked out on first use (a few tenths of a second).</summary>
    public GalaxyGlow? Glow => _glow.Value;

    private GalaxySky(Galaxy? inside, Vector3d position, IReadOnlyList<VisibleStar> stars)
    {
        Inside = inside;
        Position = position;
        Stars = stars;
        Others = Galaxy.Known.Where(g => g != inside).OrderByDescending(g => (g.Centre - position).Length).ToList();
        _glow = new Lazy<GalaxyGlow?>(() => inside is null ? null : new GalaxyGlow(inside, position));
    }

    /// <summary>The galaxies around a host outside the Milky Way's disc, or null for one within it (nearly every star there is).</summary>
    public static GalaxySky? For(Vector3d host, double limitingMagnitude = 6.5)
    {
        if (host.Length < 3000 || Galaxy.MilkyWay.Outside(host) <= 0) return null;
        var inside = Galaxy.Known.FirstOrDefault(g => g.Outside(host) <= 0);
        return new GalaxySky(inside, host, inside is null ? [] : GalaxyStars.Build(inside, host, limitingMagnitude));
    }
}

/// <summary>
/// Made-up naked-eye stars round a planet in another galaxy. Their numbers follow the Sun's neighbourhood (Bahcall and
/// Soneira's 1980 luminosity function, scale heights and giant share), scaled by how bright the galaxy's disc is at the
/// planet and by its share of young stars. The same recipe at the Sun's own place gives about as many naked-eye stars as
/// Earth has, which is how it was checked.
/// </summary>
public static class GalaxyStars
{
    /// <summary>Id prefix of the made-up stars (<see cref="VisibleStar.Id"/>).</summary>
    public const string IdPrefix = "galaxy:";

    /// <summary>At most this many are kept, the brightest.</summary>
    public const int StarBudget = 12_000;

    /// <summary>Extinction in the mid-plane near the Sun, V magnitudes per parsec.</summary>
    private const double DustPerParsec = 0.0008;

    /// <summary>Stars per cubic parsec per magnitude near the Sun.</summary>
    public static double LuminosityFunction(double absV)
    {
        const double n = 4.03e-3, mStar = 1.28, alpha = 0.74, beta = 0.04, inverseDelta = 3.40;
        double x = System.Math.Min(absV, 15) - mStar;
        return n * System.Math.Pow(10, beta * x) / System.Math.Pow(1 + System.Math.Pow(10, -(alpha - beta) / inverseDelta * x), inverseDelta);
    }

    /// <summary>Share of stars of this brightness that are on the main sequence rather than giants.</summary>
    private static double MainSequenceShare(double absV) =>
        absV >= 3.7 ? 1 : System.Math.Min(1, 0.44 * System.Math.Exp(1.5e-4 * System.Math.Pow(System.Math.Max(0, absV + 8), 3.5)));

    public static IReadOnlyList<VisibleStar> Build(Galaxy galaxy, Vector3d host, double limitingMagnitude = 6.5, int budget = StarBudget)
    {
        var at = galaxy.ToDisc(host);
        double r0 = System.Math.Sqrt(at.X * at.X + at.Y * at.Y);
        // Against the Sun's neighbourhood, whose disc shines 24 L☉/pc² (Flynn et al. 2006).
        double crowding = galaxy.DiscLight(r0) / 24;
        double dust = DustPerParsec * crowding / System.Math.Sqrt(System.Math.Max(1, galaxy.Youth));
        var (ax, ay, az) = (galaxy.AxisX, galaxy.AxisY, galaxy.Pole);
        var rng = new Random(Seed(galaxy, at));
        var stars = new List<VisibleStar>();

        const double step = 0.25;
        for (double absV = -7; absV < 15; absV += step)
        {
            double reach = System.Math.Pow(10, (limitingMagnitude - absV + 5) / 5);
            double dwarfs = MainSequenceShare(absV);
            foreach (bool giant in (ReadOnlySpan<bool>)[false, true])
            {
                double share = giant ? 1 - dwarfs : dwarfs;
                if (share <= 0) continue;
                double youth = !giant && absV < 1 ? galaxy.Youth : 1;
                double height = giant ? 250 : System.Math.Clamp(90 + (absV - 2.3) * 87.5, 90, 325);
                // The disc is densest toward the centre: draw at the highest density in reach, then thin out.
                double inward = System.Math.Exp(System.Math.Min(reach, r0) / galaxy.DiscScaleParsecs);
                double mean = LuminosityFunction(absV + step / 2) * step * share * youth * crowding * inward * 4 / 3 * System.Math.PI * reach * reach * reach;
                int n = ClusterSky.Poisson(rng, mean);
                for (int i = 0; i < n; i++)
                {
                    double d = reach * System.Math.Cbrt(rng.NextDouble());
                    double cos = 2 * rng.NextDouble() - 1, phi = 2 * System.Math.PI * rng.NextDouble(), sin = System.Math.Sqrt(1 - cos * cos);
                    var dir = new Vector3d(sin * System.Math.Cos(phi), sin * System.Math.Sin(phi), cos);
                    var p = at + dir * d;
                    double r = System.Math.Sqrt(p.X * p.X + p.Y * p.Y);
                    double density = System.Math.Exp((r0 - r) / galaxy.DiscScaleParsecs - System.Math.Abs(p.Z) / height) / inward;
                    if (rng.NextDouble() > density || d < 0.3) continue; // none on top of the planet's own sun

                    double m0 = absV + rng.NextDouble() * step;
                    double dimming = dust * DustPath(at.Z, dir.Z, d);
                    double m = Units.ApparentMagnitude(m0, d) + dimming;
                    if (m > limitingMagnitude) continue;
                    double bv = (giant ? GiantColor(m0, rng) : DwarfColor(m0)) + (rng.NextDouble() - 0.5) * 0.12 + dimming / 3.1;
                    stars.Add(new VisibleStar("", null, ax * dir.X + ay * dir.Y + az * dir.Z, d, m, bv));
                }
            }
        }
        stars.Sort((a, b) => b.ApparentMagnitude.CompareTo(a.ApparentMagnitude));
        if (stars.Count > budget) stars.RemoveRange(0, stars.Count - budget);
        for (int i = 0; i < stars.Count; i++) stars[i] = stars[i] with { Id = IdPrefix + i };
        return stars;
    }

    /// <summary>Length of the sight line inside the dust, as parsecs of mid-plane dust.</summary>
    private static double DustPath(double z, double dz, double d)
    {
        const double h = Galaxy.DustHeight;
        const int steps = 8;
        double sum = 0;
        for (int i = 0; i < steps; i++) sum += System.Math.Exp(-System.Math.Abs(z + dz * d * (i + 0.5) / steps) / h);
        return sum * d / steps;
    }

    private static double DwarfColor(double absV) => Interpolate(absV,
        [-6, -4, -2, -1, 0, 1.1, 2, 2.6, 3.4, 4.4, 5.1, 5.9, 7.3, 8.9, 11.2, 15],
        [-0.32, -0.30, -0.22, -0.16, -0.08, 0.0, 0.17, 0.3, 0.44, 0.59, 0.68, 0.82, 1.15, 1.42, 1.54, 1.9]);

    /// <summary>Giants are orange, redder the brighter they are; half the brightest are blue or white supergiants.</summary>
    private static double GiantColor(double absV, Random rng)
    {
        if (absV < -3 && rng.NextDouble() < 0.6) return -0.15 + 0.7 * rng.NextDouble() * rng.NextDouble();
        return Interpolate(absV, [-5, -2, 0, 1, 3, 3.7], [1.8, 1.6, 1.3, 1.02, 0.95, 0.8]) + (rng.NextDouble() - 0.5) * 0.2;
    }

    private static double Interpolate(double x, ReadOnlySpan<double> xs, ReadOnlySpan<double> ys)
    {
        if (x <= xs[0]) return ys[0];
        for (int i = 1; i < xs.Length; i++)
            if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
        return ys[^1];
    }

    private static int Seed(Galaxy galaxy, Vector3d at)
    {
        unchecked
        {
            int h = 17;
            foreach (char ch in galaxy.Name) h = h * 31 + ch;
            h = h * 31 + (int)System.Math.Round(at.X * 10);
            h = h * 31 + (int)System.Math.Round(at.Y * 10);
            return h * 31 + (int)System.Math.Round(at.Z * 10);
        }
    }
}

/// <summary>
/// A galaxy's own band seen from a planet inside it, as its Milky Way: the disc, bulge and dust added up along every
/// sight line into a map in the galaxy's own coordinates.
/// </summary>
public sealed class GalaxyGlow
{
    private const int Columns = 480, Rows = 240, Steps = 44, Plan = 400;
    private readonly float[] _level = new float[Columns * Rows], _warmth = new float[Columns * Rows];
    private readonly Vector3d _x, _y, _z;

    public GalaxyGlow(Galaxy galaxy, Vector3d host)
    {
        (_x, _y, _z) = (galaxy.AxisX, galaxy.AxisY, galaxy.Pole);
        var at = galaxy.ToDisc(host);
        double far = at.Length + galaxy.EdgeParsecs;
        const double near = 20;
        double ratio = System.Math.Pow(far / near, 1.0 / Steps);
        // The sight lines cross the disc millions of times, so its arms and patches are worked out once on a grid.
        var plan = new (float Light, float Warmth, float Dust)[Plan * Plan];
        double cell = 2 * galaxy.EdgeParsecs / Plan;
        Parallel.For(0, Plan, j =>
        {
            for (int i = 0; i < Plan; i++)
            {
                var (l, w, k) = galaxy.Disc((i + 0.5) * cell - galaxy.EdgeParsecs, (j + 0.5) * cell - galaxy.EdgeParsecs);
                plan[j * Plan + i] = ((float)l, (float)w, (float)k);
            }
        });
        Parallel.For(0, Rows, row =>
        {
            double lat = (0.5 - (row + 0.5) / Rows) * System.Math.PI;
            for (int col = 0; col < Columns; col++)
            {
                double lon = (col + 0.5) / Columns * 2 * System.Math.PI;
                var dir = new Vector3d(System.Math.Cos(lat) * System.Math.Cos(lon), System.Math.Cos(lat) * System.Math.Sin(lon), System.Math.Sin(lat));
                double light = 0, warm = 0, dimming = 0, s0 = 0, s1 = near;
                for (int i = 0; i <= Steps; i++, s0 = s1, s1 *= ratio)
                {
                    double ds = s1 - s0;
                    var p = at + dir * (0.5 * (s0 + s1));
                    double height = System.Math.Abs(p.Z), r = p.Length;
                    double disc = 0, discWarmth = 0, dust = 0;
                    int px = (int)((p.X + galaxy.EdgeParsecs) / cell), py = (int)((p.Y + galaxy.EdgeParsecs) / cell);
                    if (height < 8 * Galaxy.LightHeight && px >= 0 && py >= 0 && px < Plan && py < Plan)
                    {
                        var (l, w, k) = plan[py * Plan + px];
                        disc = l / (2 * Galaxy.LightHeight) * System.Math.Exp(-height / Galaxy.LightHeight);
                        discWarmth = w;
                        dust = k * 0.0008 * System.Math.Exp(-height / Galaxy.DustHeight);
                    }
                    double bulge = galaxy.BulgeLight(r);
                    dimming += 0.5 * dust * ds;
                    double seen = System.Math.Pow(10, -0.4 * dimming) * ds;
                    dimming += 0.5 * dust * ds;
                    light += (disc + bulge) * seen;
                    warm += (disc * discWarmth + bulge) * seen;
                }
                int o = row * Columns + col;
                _level[o] = (float)Galaxy.Glow(light);
                _warmth[o] = (float)(light > 0 ? warm / light : 0);
            }
        });
    }

    /// <summary>How strongly to draw the glow toward an ICRS direction (<see cref="Galaxy.Glow"/>), and its warmth.</summary>
    public (double Level, double Warmth) Sample(Vector3d direction)
    {
        double z = System.Math.Clamp(Vector3d.Dot(direction, _z), -1, 1);
        double lon = System.Math.Atan2(Vector3d.Dot(direction, _y), Vector3d.Dot(direction, _x));
        double cx = (lon / (2 * System.Math.PI) + 1) * Columns - 0.5, cy = (0.5 - System.Math.Asin(z) / System.Math.PI) * Rows - 0.5;
        int x0 = (int)System.Math.Floor(cx), y0 = (int)System.Math.Floor(cy);
        double fx = cx - x0, fy = cy - y0;
        int xa = x0 % Columns, xb = (x0 + 1) % Columns, ya = System.Math.Clamp(y0, 0, Rows - 1) * Columns, yb = System.Math.Clamp(y0 + 1, 0, Rows - 1) * Columns;
        double Mix(float[] v) => (v[ya + xa] * (1 - fx) + v[ya + xb] * fx) * (1 - fy) + (v[yb + xa] * (1 - fx) + v[yb + xb] * fx) * fy;
        return (Mix(_level), Mix(_warmth));
    }
}

using AlienSkies.Core.Catalog;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A globular cluster: millions of old stars packed into a ball a few dozen parsecs across. None of its stars are in
/// the star catalog (they are 9th magnitude and fainter from Earth, and thousands of parsecs away), so a planet inside
/// one gets a made-up population (<see cref="ClusterSky"/>): stars drawn at random from a Plummer sphere with the
/// cluster's size and brightness, and from the luminosity function of an old, metal-poor population. Their positions
/// are invented; how many there are, how bright and what colour is not.
/// </summary>
/// <param name="Name">Name shown in the overlay.</param>
/// <param name="Aliases">Other names a tour list or settings may use.</param>
/// <param name="DistanceParsecs">Distance of the cluster's centre from the Sun.</param>
/// <param name="PlummerRadiusParsecs">Plummer scale radius, which is also the radius holding half the light seen in
/// projection (the cluster's half-light radius).</param>
/// <param name="TidalRadiusParsecs">Where the cluster ends; a host farther than this from the centre isn't inside it.</param>
/// <param name="AbsoluteV">Integrated absolute V magnitude of the whole cluster.</param>
public sealed record GlobularCluster(
    string Name, string[] Aliases, double RaDeg, double DecDeg, double DistanceParsecs,
    double PlummerRadiusParsecs, double TidalRadiusParsecs, double AbsoluteV)
{
    /// <summary>
    /// ω Centauri (NGC 5139), the Milky Way's biggest globular cluster: about 10 million stars, 3.5 million solar
    /// masses. Centre and integrated magnitude from Harris (1996, 2010 edition), distance 5.43 kpc from Baumgardt &amp;
    /// Vasiliev (2021), half-light radius 5.0′ (7.9 pc) and tidal radius 48′ (76 pc).
    /// </summary>
    public static readonly GlobularCluster OmegaCentauri = new(
        "Omega Centauri", ["ω Centauri", "ω Cen", "omega Cen", "NGC 5139"], 201.69683, -47.47958, 5430,
        PlummerRadiusParsecs: 7.9, TidalRadiusParsecs: 76, AbsoluteV: -10.26);

    /// <summary>Clusters a planet can be inside.</summary>
    public static IReadOnlyList<GlobularCluster> Known { get; } = [OmegaCentauri];

    /// <summary>The cluster whose tidal radius holds <paramref name="system"/>'s host, or null.</summary>
    public static GlobularCluster? For(ExoplanetSystem system) =>
        Known.FirstOrDefault(c => (system.HostPosition - c.Centre).Length < c.TidalRadiusParsecs);

    /// <summary>Heliocentric ICRS position of the centre, in parsecs.</summary>
    public Vector3d Centre => Equatorial.ToCartesian(RaDeg, DecDeg, DistanceParsecs);

    /// <summary>Total V-band light in solar luminosities (ω Cen: about 1.1 million).</summary>
    public double LuminositySolar => System.Math.Pow(10, -0.4 * (AbsoluteV - Units.SunAbsoluteV));

    /// <summary>Share of the cluster's stars per cubic parsec at <paramref name="r"/> parsecs from the centre.</summary>
    public double DensityFraction(double r)
    {
        double a = PlummerRadiusParsecs;
        return 3 / (4 * System.Math.PI * a * a * a) * System.Math.Pow(1 + r * r / (a * a), -2.5);
    }

    /// <summary>
    /// The light of the whole cluster along one line of sight from <paramref name="offset"/> (parsecs from the
    /// centre) toward <paramref name="direction"/> (unit vector), as a surface brightness in V mag/arcsec². From the
    /// centre of ω Cen it is about 17.8 everywhere, forty times a dark sky on Earth (about 21.8): moonlit-sky bright.
    /// The column of a Plummer sphere has a closed form.
    /// </summary>
    public double SurfaceBrightness(Vector3d offset, Vector3d direction)
    {
        double a = PlummerRadiusParsecs;
        double w0 = Vector3d.Dot(offset, direction);
        double b2 = System.Math.Max(0, Vector3d.Dot(offset, offset) - w0 * w0);
        double c2 = a * a + b2;
        double rho0 = 3 * LuminositySolar / (4 * System.Math.PI * a * a * a);
        double g0 = w0 * (2 * w0 * w0 + 3 * c2) / (3 * c2 * c2 * System.Math.Pow(c2 + w0 * w0, 1.5));
        double column = rho0 * System.Math.Pow(a, 5) * (2 / (3 * c2 * c2) - g0); // L☉ per pc² of sight line
        return Units.SunAbsoluteV - 2.5 * System.Math.Log10(System.Math.Max(column, 1e-30) * SunAt10PcPerArcsec2);
    }

    /// <summary>
    /// Turns a column of light (L☉/pc², integrated along a sight line) into flux per square arcsecond, in units of
    /// the Sun seen from 10 pc: 100 × (one arcsecond in steradians).
    /// </summary>
    internal const double SunAt10PcPerArcsec2 = 100 * 2.350_443e-11;

    /// <summary>
    /// The faintest star the eye picks out against a sky of surface brightness <paramref name="mu"/> (V mag/arcsec²),
    /// after Schaefer's (1990) formula: about 6.5 under a dark sky, 3.8 against the glow from ω Cen's core.
    /// </summary>
    public static double NakedEyeLimit(double mu) => 7.93 - 5 * System.Math.Log10(System.Math.Pow(10, 4.316 - mu / 5) + 1);

    /// <summary>
    /// The least the cluster's glow lowers the naked-eye limit anywhere in the sky seen from <paramref name="offset"/>
    /// (parsecs from the centre): the drop toward the faintest part of the glow, in magnitudes.
    /// </summary>
    public double LeastLimitDrop(Vector3d offset, int probes = 300)
    {
        double faintest = double.MinValue;
        for (int k = 0; k < probes; k++) faintest = System.Math.Max(faintest, SurfaceBrightness(offset, Fibonacci(k, probes)));
        return System.Math.Max(0, NakedEyeLimit(DarkSky) - NakedEyeLimit(faintest));
    }

    /// <summary>The k-th of n directions spread evenly over the sphere (a Fibonacci lattice).</summary>
    internal static Vector3d Fibonacci(int k, int n)
    {
        double z = 1 - (k + 0.5) * 2.0 / n, r = System.Math.Sqrt(1 - z * z);
        double phi = k * System.Math.PI * (3 - System.Math.Sqrt(5));
        return new Vector3d(r * System.Math.Cos(phi), r * System.Math.Sin(phi), z);
    }

    /// <summary>A dark sky's surface brightness on Earth, mag/arcsec².</summary>
    public const double DarkSky = 21.8;
}

/// <summary>
/// The view from a planet inside a <see cref="GlobularCluster"/>: the brightest of its stars as individual points
/// (<see cref="Stars"/>, made up but drawn from the cluster's real numbers), and the glow of all the rest
/// (<see cref="UnresolvedSurfaceBrightness"/>). From ω Cen's core over a million stars would pass the naked-eye
/// limit, far too many to draw, so only the brightest <see cref="StarBudget"/> are points.
/// </summary>
public sealed class ClusterSky
{
    /// <summary>How many cluster stars are drawn as points (phones draw every one each frame).</summary>
    public const int StarBudget = 12_000;

    /// <summary>Id prefix of the made-up stars (<see cref="VisibleStar.Id"/>).</summary>
    public const string IdPrefix = "cluster:";

    /// <summary>Cluster stars closer than this (about 2,000 AU) are left out, so none sits on top of the planet's sun.</summary>
    public const double NearestParsecs = 0.01;

    public GlobularCluster Cluster { get; }

    /// <summary>Where the host star is, relative to the cluster's centre (parsecs, ICRS-aligned).</summary>
    public Vector3d Offset { get; }

    /// <summary>The cluster stars drawn as points, faint first.</summary>
    public IReadOnlyList<VisibleStar> Stars { get; }

    /// <summary>Share of the cluster's light at the planet that comes from stars too faint or too many to draw.</summary>
    public double UnresolvedFraction { get; }

    /// <summary>Faintest apparent magnitude of the stars drawn (before the glow hides the faintest of them).</summary>
    public double CutMagnitude { get; }

    /// <summary>The cluster's whole light along a direction, V mag/arcsec².</summary>
    public double SurfaceBrightness(Vector3d direction) => Cluster.SurfaceBrightness(Offset, direction);

    /// <summary>The glow left once the drawn stars are taken out, V mag/arcsec².</summary>
    public double UnresolvedSurfaceBrightness(Vector3d direction) =>
        SurfaceBrightness(direction) - 2.5 * System.Math.Log10(UnresolvedFraction);

    /// <summary>
    /// How much the glow toward a direction lowers the faintest star the eye can see there, in magnitudes (0 under a
    /// dark sky; about 2.7 looking anywhere from ω Cen's core).
    /// </summary>
    public double LimitDrop(Vector3d direction) =>
        System.Math.Max(0, GlobularCluster.NakedEyeLimit(GlobularCluster.DarkSky) - GlobularCluster.NakedEyeLimit(SurfaceBrightness(direction)));

    /// <summary>
    /// The least the glow lowers the naked-eye limit anywhere in the sky (looking away from the core), in magnitudes.
    /// The renderer takes it off the limiting magnitude, so star sizes follow what the eye can still see here.
    /// </summary>
    public double LeastLimitDrop { get; private init; }

    private ClusterSky(GlobularCluster cluster, Vector3d offset, IReadOnlyList<VisibleStar> stars, double unresolved, double cut)
    {
        Cluster = cluster;
        Offset = offset;
        Stars = stars;
        UnresolvedFraction = unresolved;
        CutMagnitude = cut;
    }

    /// <summary>
    /// Makes up the cluster's stars as seen from <paramref name="hostPosition"/> (heliocentric, parsecs). The same host
    /// always gets the same stars. Each star is drawn only where it beats the naked-eye limit against the glow.
    /// </summary>
    /// <param name="limitingMagnitude">The faintest star shown under a dark sky (the "Limiting magnitude" setting).</param>
    public static ClusterSky Build(GlobularCluster cluster, Vector3d hostPosition, double limitingMagnitude = 6.5,
                                   int budget = StarBudget)
    {
        var offset = hostPosition - cluster.Centre;
        var shells = new Shells(cluster, offset);
        var lf = LuminosityFunction.For(cluster);

        // The brightest stars from here: find the cut magnitude where the expected count fills the budget. The glow
        // takes at least the drop of the darkest direction off the limit everywhere.
        double leastDrop = System.Math.Max(0, GlobularCluster.NakedEyeLimit(GlobularCluster.DarkSky) - GlobularCluster.NakedEyeLimit(shells.FaintestGlow));
        double maxCut = limitingMagnitude - leastDrop;
        double Expected(double m)
        {
            double n = 0;
            for (int i = 0; i < lf.Count; i++) n += lf.Number[i] * shells.Within(MaxDistance(m, lf.AbsV[i]));
            return n;
        }
        double cut = maxCut;
        if (Expected(maxCut) > budget)
        {
            double lo = -20, hi = maxCut;
            for (int k = 0; k < 50; k++)
            {
                double mid = 0.5 * (lo + hi);
                if (Expected(mid) > budget) hi = mid; else lo = mid;
            }
            cut = lo;
        }

        var rng = new Random(Seed(cluster, offset));
        var view = new ClusterSky(cluster, offset, [], 1, cut);
        var stars = new List<VisibleStar>();
        double drawnFlux = 0;
        for (int i = 0; i < lf.Count; i++)
        {
            double dMax = MaxDistance(cut, lf.AbsV[i]);
            double mean = lf.Number[i] * shells.Within(dMax);
            int n = Poisson(rng, mean);
            for (int j = 0; j < n; j++)
            {
                var (dir, s) = shells.Sample(rng, dMax);
                double absV = lf.AbsV[i] + (rng.NextDouble() - 0.5) * LuminosityFunction.Step;
                double m = Units.ApparentMagnitude(absV, s);
                if (m > limitingMagnitude - view.LimitDrop(dir)) continue; // lost in the glow
                double bv = lf.ColorBV[i] + (rng.NextDouble() - 0.5) * 0.06;
                stars.Add(new VisibleStar($"{IdPrefix}{stars.Count}", null, dir, s, m, bv));
                drawnFlux += System.Math.Pow(10, -0.4 * (m - Units.SunAbsoluteV));
            }
        }
        stars.Sort((a, b) => b.ApparentMagnitude.CompareTo(a.ApparentMagnitude));

        // What is left of the cluster's light once the drawn stars are taken out shines as a glow.
        double unresolved = System.Math.Clamp(1 - drawnFlux / shells.TotalFlux, 0.05, 1);
        return new ClusterSky(cluster, offset, stars, unresolved, cut) { LeastLimitDrop = leastDrop };
    }

    /// <summary>Farthest a star of absolute magnitude <paramref name="absV"/> can be and still look as bright as <paramref name="m"/>.</summary>
    private static double MaxDistance(double m, double absV) => System.Math.Pow(10, (m - absV + 5) / 5);

    private static int Seed(GlobularCluster cluster, Vector3d offset)
    {
        unchecked
        {
            int h = 17;
            foreach (char ch in cluster.Name) h = h * 31 + ch;
            h = h * 31 + (int)System.Math.Round(offset.X * 1000);
            h = h * 31 + (int)System.Math.Round(offset.Y * 1000);
            h = h * 31 + (int)System.Math.Round(offset.Z * 1000);
            return h;
        }
    }

    internal static int Poisson(Random rng, double mean)
    {
        if (mean <= 0) return 0;
        if (mean > 40)
        {
            // Normal approximation (Box-Muller) for large means.
            double u1 = 1 - rng.NextDouble(), u2 = rng.NextDouble();
            double z = System.Math.Sqrt(-2 * System.Math.Log(u1)) * System.Math.Cos(2 * System.Math.PI * u2);
            return System.Math.Max(0, (int)System.Math.Round(mean + z * System.Math.Sqrt(mean)));
        }
        double limit = System.Math.Exp(-mean), p = 1;
        int k = 0;
        do { k++; p *= rng.NextDouble(); } while (p > limit);
        return k - 1;
    }

    /// <summary>
    /// The cluster's stars counted in spheres around the observer: for distance s, the share of all its stars closer
    /// than s, tabulated on a log grid from <see cref="NearestParsecs"/> outward, with per-shell angular tables for
    /// drawing positions.
    /// </summary>
    private sealed class Shells
    {
        private const int Radii = 240, Angles = 96, SubSamples = 4, SkyProbes = 1_200;
        private const double ArcsecSteradians = 2.350_443e-11;
        private readonly GlobularCluster _cluster;
        private readonly Vector3d _offset, _axis, _u, _v;
        private readonly double[] _s = new double[Radii], _cum = new double[Radii];
        private readonly double[][] _angleCum = new double[Radii][];

        /// <summary>Expected flux of the whole cluster at the observer, in units of the Sun seen from 10 pc.</summary>
        public double TotalFlux { get; }

        /// <summary>The faintest the cluster's glow gets in any direction, mag/arcsec².</summary>
        public double FaintestGlow { get; }

        public Shells(GlobularCluster cluster, Vector3d offset)
        {
            _cluster = cluster;
            _offset = offset;
            double R = offset.Length;
            _axis = R > 1e-9 ? offset / R : Vector3d.UnitZ;
            _u = Vector3d.Cross(_axis, System.Math.Abs(_axis.Z) < 0.9 ? Vector3d.UnitZ : Vector3d.UnitX).Normalized();
            _v = Vector3d.Cross(_axis, _u);

            double sMin = ClusterSky.NearestParsecs, sMax = R + 40 * cluster.PlummerRadiusParsecs;
            double step = System.Math.Log(sMax / sMin) / (Radii - 1);
            double prevShell = 0;
            for (int i = 0; i < Radii; i++)
            {
                double s = sMin * System.Math.Exp(i * step);
                _s[i] = s;
                // Angular table: cumulative density over cos(angle from the outward axis), midpoint rule.
                var ang = new double[Angles];
                double sum = 0;
                for (int k = 0; k < Angles; k++)
                {
                    double binSum = 0;
                    for (int q = 0; q < SubSamples; q++)
                        binSum += Density(R, s, -1 + (k + (q + 0.5) / SubSamples) * 2.0 / Angles);
                    sum += binSum / SubSamples;
                    ang[k] = sum;
                }
                _angleCum[i] = ang;
                double shell = 4 * System.Math.PI * s * s * (sum / Angles); // share of stars per parsec of distance
                // Trapezoid in log s: ds = s d(ln s).
                _cum[i] = i == 0 ? 0 : _cum[i - 1] + 0.5 * (prevShell * _s[i - 1] + shell * s) * step;
                prevShell = shell;
            }

            double flux = 0, faintest = double.MinValue;
            for (int k = 0; k < SkyProbes; k++)
            {
                var dir = GlobularCluster.Fibonacci(k, SkyProbes);
                double mu = cluster.SurfaceBrightness(offset, dir);
                faintest = System.Math.Max(faintest, mu);
                // Flux per arcsec² to per steradian, times this probe's share of the sky.
                flux += System.Math.Pow(10, -0.4 * (mu - Units.SunAbsoluteV)) / ArcsecSteradians * 4 * System.Math.PI / SkyProbes;
            }
            TotalFlux = flux;
            FaintestGlow = faintest;
        }

        /// <summary>Share of the cluster's stars between <see cref="ClusterSky.NearestParsecs"/> and <paramref name="d"/> parsecs of the observer.</summary>
        public double Within(double d)
        {
            if (d <= _s[0]) return 0;
            if (d >= _s[^1]) return _cum[^1];
            double x = System.Math.Log(d / _s[0]) / System.Math.Log(_s[1] / _s[0]);
            int i = (int)x;
            double f = x - i;
            return _cum[i] + (_cum[i + 1] - _cum[i]) * f;
        }

        /// <summary>A random star position within <paramref name="dMax"/> of the observer, following the cluster's density.</summary>
        public (Vector3d Direction, double Distance) Sample(Random rng, double dMax)
        {
            double target = rng.NextDouble() * Within(dMax);
            int i = Array.BinarySearch(_cum, target);
            if (i < 0) i = ~i;
            i = System.Math.Clamp(i, 1, Radii - 1);
            double f = (_cum[i] - _cum[i - 1]) > 0 ? (target - _cum[i - 1]) / (_cum[i] - _cum[i - 1]) : 0;
            double s = _s[i - 1] * System.Math.Pow(_s[i] / _s[i - 1], f);
            s = System.Math.Min(s, dMax);

            var ang = _angleCum[System.Math.Abs(_s[i] - s) < System.Math.Abs(s - _s[i - 1]) ? i : i - 1];
            double t = rng.NextDouble() * ang[^1];
            int k = Array.BinarySearch(ang, t);
            if (k < 0) k = ~k;
            k = System.Math.Clamp(k, 0, Angles - 1);
            // Within the bin, density falls as μ rises (farther from the centre), so its low edge is the most likely:
            // rejection sampling keeps a cluster's core from turning into a flat disc the size of a bin.
            double R = _offset.Length, lowEdge = -1 + k * 2.0 / Angles, peak = Density(R, s, lowEdge), mu;
            do mu = lowEdge + rng.NextDouble() * 2.0 / Angles;
            while (rng.NextDouble() * peak > Density(R, s, mu));
            mu = System.Math.Clamp(mu, -1, 1);
            double phi = rng.NextDouble() * 2 * System.Math.PI, sin = System.Math.Sqrt(1 - mu * mu);
            var dir = _axis * mu + _u * (sin * System.Math.Cos(phi)) + _v * (sin * System.Math.Sin(phi));
            return (dir, s);
        }

        /// <summary>Density at distance <paramref name="s"/> from an observer <paramref name="R"/> from the centre, μ the cosine of the angle from straight outward.</summary>
        private double Density(double R, double s, double mu) =>
            _cluster.DensityFraction(System.Math.Sqrt(System.Math.Max(0, R * R + s * s + 2 * R * s * mu)));
    }

    /// <summary>
    /// How many stars of each absolute magnitude and colour an old (12 Gyr), metal-poor cluster holds, in 0.1-mag
    /// steps. The evolved stars follow the fuel-consumption theorem (Renzini &amp; Buzzoni 1986: about 2×10⁻¹¹ stars per
    /// solar luminosity per year leave the main sequence; each phase holds that rate times its lifetime). For ω Cen
    /// that gives about 3,000 horizontal-branch stars, mostly blue, as observed. The main sequence follows a flattened
    /// mass function (dN/dm ∝ m⁻¹, 0.1 to 0.8 M☉) scaled so the whole cluster has its measured brightness.
    /// </summary>
    private sealed class LuminosityFunction
    {
        public const double Step = 0.1;
        public readonly List<double> AbsV = [], ColorBV = [], Number = [];
        public int Count => AbsV.Count;

        private static LuminosityFunction? _perMillion;

        /// <summary>The cluster's own: the shape per million L☉, scaled to its brightness.</summary>
        public static LuminosityFunction For(GlobularCluster cluster)
        {
            var shape = _perMillion ??= Build();
            var lf = new LuminosityFunction();
            double scale = cluster.LuminositySolar / 1e6;
            for (int i = 0; i < shape.Count; i++)
            {
                lf.AbsV.Add(shape.AbsV[i]);
                lf.ColorBV.Add(shape.ColorBV[i]);
                lf.Number.Add(shape.Number[i] * scale);
            }
            return lf;
        }

        private void Add(double absV, double bv, double n)
        {
            if (n <= 0) return;
            AbsV.Add(absV);
            ColorBV.Add(bv);
            Number.Add(n);
        }

        private double Light => Enumerable.Range(0, Count).Sum(i => Number[i] * System.Math.Pow(10, -0.4 * (AbsV[i] - Units.SunAbsoluteV)));

        /// <summary>Spreads <paramref name="total"/> stars over [<paramref name="bright"/>, <paramref name="faint"/>] with dN/dM ∝ 10^(<paramref name="slope"/> M).</summary>
        private void Phase(double bright, double faint, double total, double slope, Func<double, double> bv)
        {
            int bins = System.Math.Max(1, (int)System.Math.Round((faint - bright) / Step));
            var w = new double[bins];
            for (int i = 0; i < bins; i++) w[i] = System.Math.Pow(10, slope * (bright + (i + 0.5) * Step));
            double sum = w.Sum();
            for (int i = 0; i < bins; i++)
            {
                double m = bright + (i + 0.5) * (faint - bright) / bins;
                Add(m, bv(m), total * w[i] / sum);
            }
        }

        private static double Interp(double x, double[] xs, double[] ys)
        {
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
                if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
            return ys[^1];
        }

        private static LuminosityFunction Build()
        {
            var lf = new LuminosityFunction();
            // Stars leaving the main sequence per year, per million L☉ of V light (bolometric about 1.4× V).
            const double rate = 2e-11 * 1.4e6;
            // Red giant branch: tip at M_V −2.4 (B−V 1.5), HB level +0.5 (0.95), base +3.0 (0.8); dN/dM ∝ 10^(0.3 M).
            // 40 Myr above the HB level sets its normalisation; the lower branch follows the same slope.
            double rgbBv(double m) => m < 0.5 ? Interp(m, [-2.4, 0.5], [1.5, 0.95]) : Interp(m, [0.5, 3.0], [0.95, 0.8]);
            double upper = rate * 4e7;
            double k = upper / ((System.Math.Pow(10, 0.3 * 0.5) - System.Math.Pow(10, 0.3 * -2.4)) / (0.3 * System.Math.Log(10)));
            double lower = k * (System.Math.Pow(10, 0.3 * 3.0) - System.Math.Pow(10, 0.3 * 0.5)) / (0.3 * System.Math.Log(10));
            lf.Phase(-2.4, 0.5, upper, 0.3, rgbBv);
            lf.Phase(0.5, 3.0, lower, 0.3, rgbBv);
            // Asymptotic giant branch, 15 Myr.
            lf.Phase(-2.0, 0.0, rate * 1.5e7, 0, m => Interp(m, [-2.0, 0.0], [1.3, 1.0]));
            // Horizontal branch, 100 Myr: ω Cen's is mostly blue, with a long extreme-blue tail fainter in V.
            double hb = rate * 1e8;
            lf.Phase(0.3, 1.3, 0.55 * hb, 0, m => Interp(m, [0.3, 1.3], [0.2, -0.08]));
            lf.Phase(0.4, 0.7, 0.20 * hb, 0, _ => 0.65);
            lf.Phase(2.0, 4.0, 0.25 * hb, 0, _ => -0.22);
            // Subgiant branch, about 500 Myr, from the base of the giant branch to the turn-off.
            lf.Phase(3.0, 3.9, rate * 5e8, 0, m => Interp(m, [3.0, 3.9], [0.8, 0.5]));

            // Main sequence of a metal-poor population ([Fe/H] ≈ −1.5): mass to M_V and B−V.
            double[] mass = [0.10, 0.15, 0.20, 0.25, 0.30, 0.35, 0.40, 0.45, 0.50, 0.55, 0.60, 0.65, 0.70, 0.75, 0.80];
            double[] absV = [14.5, 13.0, 12.0, 11.2, 10.4, 9.7, 9.0, 8.3, 7.7, 7.1, 6.5, 5.9, 5.3, 4.6, 3.9];
            double[] bvs = [1.70, 1.62, 1.55, 1.48, 1.40, 1.30, 1.20, 1.10, 1.00, 0.90, 0.80, 0.70, 0.60, 0.52, 0.45];
            var ms = new LuminosityFunction();
            const int massSteps = 140;
            for (int i = 0; i < massSteps; i++)
            {
                double m0 = 0.1 + i * 0.7 / massSteps, m1 = m0 + 0.7 / massSteps, mid = 0.5 * (m0 + m1);
                ms.Add(Interp(mid, mass, absV), Interp(mid, mass, bvs), System.Math.Log(m1 / m0)); // ∫ m⁻¹ dm
            }
            double msScale = System.Math.Max(0, 1e6 - lf.Light) / ms.Light;
            for (int i = 0; i < ms.Count; i++) lf.Add(ms.AbsV[i], ms.ColorBV[i], ms.Number[i] * msScale);
            return lf;
        }
    }
}

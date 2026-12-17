using AlienSkies.Core.Astronomy;
using AlienSkies.Core.Math;

namespace AlienSkies.Core.Catalog;

/// <summary>
/// One planet row from the exoplanet catalog (NASA Exoplanet Archive pscomppars schema, trimmed).
/// Nullable fields are frequently unknown in the archive.
/// </summary>
public sealed record ExoplanetSystem(
    string PlanetName,
    string HostName,
    double RaDeg,
    double DecDeg,
    double DistanceParsecs,
    double? HostApparentV,
    double? HostRadiusSolar,
    double? HostMassSolar,
    double? SemiMajorAxisAu,
    double? OrbitalPeriodDays,
    double? InclinationDeg,
    double? Eccentricity,
    double? HostColorBV = null,
    bool IsImaginary = false,
    double? PlanetRadiusEarth = null)
{
    /// <summary>
    /// A made-up planet around any catalog star. The host's mass, radius and luminosity are estimated from its
    /// magnitude and colour (<see cref="StellarEstimates"/>), and the planet is placed where it gets Earth's
    /// sunlight, on a circular orbit whose period follows from Kepler's third law.
    /// </summary>
    public static ExoplanetSystem Imaginary(Star host, string? planetName = null)
    {
        var (ra, dec, d) = Equatorial.FromCartesian(host.Position);
        string hostName = host.Name ?? $"HIP {host.Id}";
        // Where the catalog blends the host with a close companion, use the host's own light.
        var multiple = KnownMultiples.For(hostName);
        double absV = multiple?.HostAbsoluteV ?? host.AbsoluteMagnitude, bv = multiple?.HostColorBV ?? host.ColorBV;
        var est = StellarEstimates.Estimate(absV, bv);
        double mass = est.MassSolar;
        double a = StellarEstimates.EarthEquivalentDistanceAu(est.LuminositySolar);
        return new ExoplanetSystem(
            string.IsNullOrWhiteSpace(planetName) ? $"{hostName} (imaginary)" : planetName.Trim(),
            hostName, ra, dec, d,
            HostApparentV: Units.ApparentMagnitude(absV, d),
            HostRadiusSolar: est.RadiusSolar,
            HostMassSolar: mass,
            SemiMajorAxisAu: a,
            OrbitalPeriodDays: PlanetConfig.KeplerPeriodDays(a, mass),
            InclinationDeg: null,
            Eccentricity: 0,
            HostColorBV: bv,
            IsImaginary: true);
    }

    public Vector3d HostPosition => Equatorial.ToCartesian(RaDeg, DecDeg, DistanceParsecs);

    /// <summary>Absolute V of the host; falls back to solar if the archive has no V magnitude.</summary>
    public double HostAbsoluteV =>
        HostApparentV is double v ? Units.AbsoluteMagnitude(v, DistanceParsecs) : Units.SunAbsoluteV;

    /// <summary>
    /// Mass the planet orbits: both stars for a circumbinary planet (<see cref="KnownBinaries"/>), star and black hole for one
    /// around a black hole binary (<see cref="BlackHoles"/>), otherwise the
    /// host's archive mass, or the Sun's when the archive has none.
    /// </summary>
    public double CentralMassSolar =>
        KnownBinaries.CircumbinaryFor(HostName)?.TotalMassSolar ?? BlackHoles.For(this)?.TotalMassSolar ?? HostMassSolar ?? 1.0;

    /// <summary>
    /// The host's catalog B−V when known (imaginary planets around catalog stars). The exoplanet archive has
    /// no host colour, so otherwise estimate it from absolute magnitude along the main sequence
    /// (Sun: M 4.8 → 0.65; red dwarfs like TRAPPIST-1: M ≈ 18 → very red). Giants will come out too blue.
    /// </summary>
    public double HostColorBVOrEstimate =>
        HostColorBV ?? System.Math.Clamp(0.65 + 0.11 * (HostAbsoluteV - Units.SunAbsoluteV), -0.3, 2.0);

    public override string ToString() => PlanetName;
}

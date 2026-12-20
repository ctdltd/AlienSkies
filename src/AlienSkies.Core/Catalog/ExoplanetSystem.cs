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
    /// Set for an imaginary planet whose invented host is a neutron star of no listed kind (a tour list's
    /// <c>spectral_type</c> "neutron star" or "pulsar"); listed ones and "PSR ..." hosts are recognised anyway
    /// (<see cref="NeutronStars"/>).
    /// </summary>
    public bool HostIsNeutronStar { get; init; }

    /// <summary>Set for an imaginary planet whose host is a tour list's invented brown dwarf (<see cref="BrownDwarfs"/>).</summary>
    public bool HostIsBrownDwarf { get; init; }

    /// <summary>
    /// A made-up planet around any catalog star. The host's mass, radius and luminosity are estimated from its
    /// magnitude and colour (<see cref="StellarEstimates"/>), and the planet is placed where it gets Earth's
    /// sunlight, on a circular orbit whose period follows from Kepler's third law.
    /// </summary>
    public static ExoplanetSystem Imaginary(Star host, string? planetName = null)
    {
        var (ra, dec, d) = Equatorial.FromCartesian(host.Position);
        string hostName = host.Name ?? $"HIP {host.Id}";
        if (host.Id.StartsWith(NeutronStarIdPrefix, StringComparison.Ordinal)) return ImaginaryAroundNeutronStar(host, hostName, planetName);
        if (host.Id.StartsWith(BrownDwarfs.IdPrefix, StringComparison.Ordinal)) return ImaginaryAroundBrownDwarf(host, hostName, planetName);
        // Where the catalog blends the host with a close companion, use the host's own light.
        var multiple = KnownMultiples.For(hostName);
        double absV = multiple?.HostAbsoluteV ?? host.AbsoluteMagnitude, bv = multiple?.HostColorBV ?? host.ColorBV;
        var est = StellarEstimates.Estimate(absV, bv);
        double mass = est.MassSolar;
        double lum = est.LuminositySolar;
        // An X-ray binary's disk can outshine its star (Scorpius X-1's, fifty times over): count its light too.
        if (NeutronStars.Known.FirstOrDefault(n => n.IsBinary && n.Matches(hostName, ra, dec)) is { } ns)
            lum += System.Math.Pow(10, -0.4 * (ns.AbsoluteV - Units.SunAbsoluteV));
        double a = StellarEstimates.EarthEquivalentDistanceAu(lum);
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

    /// <summary>Id prefix of a tour list's invented neutron star (<see cref="Star.Id"/>).</summary>
    public const string NeutronStarIdPrefix = "neutron:";

    /// <summary>
    /// A made-up planet round a neutron star. Its light is far too faint to set a comfortable distance by, so the planet
    /// circles at 1 AU unless the tour list says otherwise.
    /// </summary>
    private static ExoplanetSystem ImaginaryAroundNeutronStar(Star host, string hostName, string? planetName)
    {
        var (ra, dec, d) = Equatorial.FromCartesian(host.Position);
        var probe = new ExoplanetSystem("", hostName, ra, dec, d, null, null, null, null, null, null, null) { HostIsNeutronStar = true };
        var ns = NeutronStars.For(probe)!;
        const double a = 1.0;
        double mass = ns.MassSolar;
        return probe with
        {
            PlanetName = string.IsNullOrWhiteSpace(planetName) ? $"{hostName} (imaginary)" : planetName.Trim(),
            HostApparentV = Units.ApparentMagnitude(ns.AbsoluteV, d),
            HostRadiusSolar = ns.RadiusSolar,
            HostMassSolar = mass,
            SemiMajorAxisAu = a,
            OrbitalPeriodDays = PlanetConfig.KeplerPeriodDays(a, mass),
            Eccentricity = 0,
            HostColorBV = ns.ColorBV,
            IsImaginary = true,
        };
    }

    /// <summary>
    /// A made-up planet round a tour list's brown dwarf: where it gets Earth's sunlight (counting the infrared, which is
    /// nearly all of it), a few thousandths of an AU out, or just outside the Roche limit round the coolest ones.
    /// </summary>
    private static ExoplanetSystem ImaginaryAroundBrownDwarf(Star host, string hostName, string? planetName)
    {
        var (ra, dec, d) = Equatorial.FromCartesian(host.Position);
        var bd = BrownDwarfs.ForInvented(host);
        double a = bd.DefaultOrbitAu;
        return new ExoplanetSystem(
            string.IsNullOrWhiteSpace(planetName) ? $"{hostName} (imaginary)" : planetName.Trim(),
            hostName, ra, dec, d,
            HostApparentV: Units.ApparentMagnitude(bd.AbsoluteV, d),
            HostRadiusSolar: bd.RadiusSolar,
            HostMassSolar: bd.MassSolar,
            SemiMajorAxisAu: a,
            OrbitalPeriodDays: PlanetConfig.KeplerPeriodDays(a, bd.MassSolar),
            InclinationDeg: null,
            Eccentricity: 0,
            HostColorBV: bd.ColorBV,
            IsImaginary: true) { HostIsBrownDwarf = true };
    }

    public Vector3d HostPosition => Equatorial.ToCartesian(RaDeg, DecDeg, DistanceParsecs);

    /// <summary>
    /// Absolute V of the host: a neutron star's own (<see cref="NeutronStars"/>; the archive's magnitudes for pulsar
    /// hosts belong to other stars nearby), else from the archive's V magnitude, else a brown dwarf host's
    /// (<see cref="BrownDwarfs"/>; most have no V magnitude), else solar.
    /// </summary>
    public double HostAbsoluteV =>
        NeutronStars.HostFor(this)?.AbsoluteV
        ?? (HostApparentV is double v ? Units.AbsoluteMagnitude(v, DistanceParsecs)
            : BrownDwarfs.HostFor(this)?.AbsoluteV ?? Units.SunAbsoluteV);

    /// <summary>
    /// Mass the planet orbits: both stars for a circumbinary planet (<see cref="KnownBinaries"/>), star and black hole for one
    /// around a black hole binary (<see cref="BlackHoles"/>) or a neutron star one (<see cref="NeutronStars"/>), otherwise the
    /// host's archive mass, or the Sun's when the archive has none.
    /// </summary>
    public double CentralMassSolar =>
        KnownBinaries.CircumbinaryFor(HostName)?.TotalMassSolar ?? BlackHoles.For(this)?.TotalMassSolar
        ?? NeutronStars.BinaryFor(this)?.TotalMassSolar ?? HostMassSolar ?? NeutronStars.HostFor(this)?.MassSolar ?? 1.0;

    /// <summary>
    /// The host's catalog B−V when known (imaginary planets around catalog stars). The exoplanet archive has
    /// no host colour, so otherwise estimate it from absolute magnitude along the main sequence
    /// (Sun: M 4.8 → 0.65; red dwarfs like TRAPPIST-1: M ≈ 18 → very red). Giants will come out too blue.
    /// A brown dwarf host gets the colour of its temperature (<see cref="BrownDwarf.ColorBV"/>).
    /// </summary>
    public double HostColorBVOrEstimate =>
        HostColorBV ?? BrownDwarfs.HostFor(this)?.ColorBV ?? System.Math.Clamp(0.65 + 0.11 * (HostAbsoluteV - Units.SunAbsoluteV), -0.3, 2.0);

    public override string ToString() => PlanetName;
}

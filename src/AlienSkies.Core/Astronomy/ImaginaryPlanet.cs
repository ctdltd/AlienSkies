using System.ComponentModel;
using System.Text.Json.Serialization;
using AlienSkies.Core.Catalog;

namespace AlienSkies.Core.Astronomy;

/// <summary>
/// A user-made planet around any catalog star, saved in settings. Each one carries its own orbit and spin;
/// zeros mean "work it out from the star". Edited in the Windows PropertyGrid's collection editor and in the
/// Android settings screen, both generated from these attributes.
/// </summary>
public sealed class ImaginaryPlanet
{
    // Windows only: the PropertyGrid drop-down (named by string so this project needs no WinForms reference).
    [Editor("AlienSkies.Screensaver.Settings.PickListEditor, AlienSkies", "System.Drawing.Design.UITypeEditor, System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a")]
    [Category("Planet"), DisplayName("Host star"), TypeConverter(typeof(StarNameConverter))]
    [Description("Any catalog star, by name (or \"HIP 12345\" on Windows).")]
    public string HostStar { get; set; } = "Tau Ceti";

    [Category("Planet"), DisplayName("Name")]
    [Description("Shown in the Planet list and the info overlay. Blank = \"<star> (imaginary)\".")]
    public string Name { get; set; } = "";

    [Category("Planet"), DisplayName("Size (Earth radii)")]
    [Description("How big it is, which sets how bright it looks from its neighbours. 0 = Earth's size.")]
    public double RadiusEarth { get; set; }

    [Category("Moon"), DisplayName("Moon of")]
    [Description("Blank = an ordinary planet round its Host star. A planet's name instead (from the catalog, such as eps Eri b, or another of your imaginary planets) makes this a moon of that planet: the planet hangs huge in the sky with its phases, passes in front of the sun, and Host star and the Orbit settings are ignored.")]
    public string MoonOf { get; set; } = "";

    [Category("Moon"), DisplayName("Moon distance (planet radii)")]
    [Description("How far the moon circles from its planet's centre. 0 = 15 radii, Ganymede's distance from Jupiter, or closer when the star would pull a moon that far out away.")]
    public double MoonDistancePlanetRadii { get; set; }

    [Category("Moon"), DisplayName("Moon orbit tilt (°)")]
    [Description("Tilt of the moon's orbit to its planet's orbit. 0 = the planet passes in front of the sun every moon orbit; a few degrees makes those eclipses seasonal.")]
    public double MoonInclinationDeg { get; set; }

    [Category("Orbit"), DisplayName("Orbital radius (AU)")]
    [Description("0 = where it gets the same starlight Earth gets from the Sun.")]
    public double OrbitalRadiusAu { get; set; }

    [Category("Orbit"), DisplayName("Orbital period (days)")]
    [Description("0 = from Kepler's third law and the star's estimated mass (recommended).")]
    public double OrbitalPeriodDays { get; set; }

    [Category("Orbit"), DisplayName("Eccentricity")]
    public double Eccentricity { get; set; }

    [Category("Orbit"), DisplayName("Inclination (°)")]
    [Description("Measured from Earth: 0 = face-on to us, 90 = edge-on, which puts our Sun in its zodiac.")]
    public double InclinationDeg { get; set; } = 90;

    [Category("Spin"), DisplayName("Rotation")]
    public RotationMode RotationMode { get; set; } = RotationMode.Auto;

    [Category("Spin"), DisplayName("Rotation period (hours)")]
    [Description("Day length when not tidally locked. Negative = retrograde.")]
    public double RotationPeriodHours { get; set; } = 24;

    [Category("Spin"), DisplayName("Axial tilt (°)")]
    [Description("Earth is 23.44°.")]
    public double ObliquityDeg { get; set; } = 23.44;

    /// <summary>The name used in the Planet list, the overlay and lookups.</summary>
    [Browsable(false), JsonIgnore]
    public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name.Trim()
        : IsMoon ? $"{MoonOf.Trim()} moon (imaginary)" : $"{HostStar.Trim()} (imaginary)";

    /// <summary>True when this is a moon of another planet rather than a planet of its own.</summary>
    [Browsable(false), JsonIgnore]
    public bool IsMoon => !string.IsNullOrWhiteSpace(MoonOf);

    public override string ToString() => DisplayName;

    /// <summary>
    /// A host star that isn't in the catalog, made up by a tour list (<see cref="TourList"/>); null for planets around
    /// catalog stars. Not a settings property, so it is never saved or shown in a settings screen.
    /// </summary>
    [Browsable(false), JsonIgnore]
    public Star? InventedStar => _inventedStar;
    private Star? _inventedStar;

    /// <summary>Gives this planet a host star of its own instead of one from the catalog.</summary>
    public ImaginaryPlanet WithInventedStar(Star star)
    {
        _inventedStar = star;
        return this;
    }

    /// <summary>The planet as a system, or null when the host star isn't in the catalog (and wasn't invented).</summary>
    public ExoplanetSystem? ToSystem(IEnumerable<Star> catalog) =>
        (InventedStar ?? Star.Find(catalog, HostStar)) is { } host ? ExoplanetSystem.Imaginary(host, DisplayName) : null;

    /// <summary>
    /// Full orbit and spin for an observer at the given spot, or null when the host star isn't in the catalog. A moon
    /// needs <paramref name="findPlanet"/> to look its planet up (by name, catalog or imaginary, returning that planet's
    /// own config), and is null without it or when the planet isn't found.
    /// </summary>
    public PlanetConfig? ToConfig(IEnumerable<Star> catalog, double latitudeDeg, double longitudeDeg,
                                  Func<string, PlanetConfig?>? findPlanet = null)
    {
        if (IsMoon) return MoonConfig(findPlanet, latitudeDeg, longitudeDeg);
        if (ToSystem(catalog) is not { } system) return null;
        // Around a black hole binary the planet circles star and hole together, so it needs both masses and an
        // orbit wide enough to stay clear of the pair (Gaia BH1's star at 1.4 AU would otherwise sweep through it).
        // The same goes for a neutron star with an ordinary partner (an X-ray binary such as Vela X-1).
        var blackHole = BlackHoles.For(system);
        // So does a known pair of ordinary stars (KnownBinaries), such as the long-eclipse binary ε Aurigae.
        var neutronStar = blackHole is null ? NeutronStars.BinaryFor(system) : null;
        var pair = KnownBinaries.CircumbinaryFor(system.HostName);
        double mass = pair?.TotalMassSolar ?? blackHole?.TotalMassSolar ?? neutronStar?.TotalMassSolar ?? system.HostMassSolar ?? 1.0;
        double a = OrbitalRadiusAu > 0 ? OrbitalRadiusAu : system.SemiMajorAxisAu ?? 1.0;
        a = System.Math.Max(a, pair?.StableOrbitAu ?? blackHole?.StableOrbitAu ?? neutronStar?.StableOrbitAu ?? 0);
        double period = OrbitalPeriodDays > 0 ? OrbitalPeriodDays : PlanetConfig.KeplerPeriodDays(a, mass);
        bool locked = RotationMode switch
        {
            RotationMode.TidallyLocked => true,
            RotationMode.Free => false,
            _ => a < 0.1,
        };
        return new PlanetConfig
        {
            Planet = system with { SemiMajorAxisAu = a, OrbitalPeriodDays = period, PlanetRadiusEarth = SizeOrNull },
            SemiMajorAxisAu = a,
            OrbitalPeriodDays = period,
            Eccentricity = System.Math.Clamp(Eccentricity, 0, 0.99),
            InclinationDeg = InclinationDeg,
            ObliquityDeg = ObliquityDeg,
            TidallyLocked = locked,
            RotationPeriodHours = RotationPeriodHours == 0 ? 24 : RotationPeriodHours,
            LatitudeDeg = latitudeDeg,
            LongitudeDeg = longitudeDeg,
        };
    }

    private double? SizeOrNull => RadiusEarth > 0 ? RadiusEarth : null;

    /// <summary>
    /// This moon's orbit round <paramref name="parent"/> (the planet's own config, orbiting its star), or null when it
    /// isn't a moon.
    /// </summary>
    public MoonDefinition? MoonDefinitionFor(PlanetConfig parent)
    {
        if (!IsMoon) return null;
        // Where a candidate exomoon's paper fitted the planet's size, use that, so both moons see the same planet.
        double parentRadius = KnownMoons.Of(parent.Planet.PlanetName).FirstOrDefault()?.ParentRadiusEarth
                              ?? (parent.Planet.PlanetRadiusEarth is > 0 and var r ? r : 1.0);
        double parentMass = MoonDefinition.EstimateMassEarth(parentRadius);
        double distance = MoonDistancePlanetRadii > 0
            ? MoonDistancePlanetRadii * parentRadius * MoonDefinition.EarthRadiusKm / MoonDefinition.KmPerAu
            : MoonDefinition.DefaultDistanceAu(parentRadius,
                MoonDefinition.HillRadiusAu(parent.SemiMajorAxisAu, parent.Eccentricity, parentMass, parent.Planet.CentralMassSolar));
        return new MoonDefinition(DisplayName, parent.Planet.PlanetName, parentRadius, RadiusEarth > 0 ? RadiusEarth : 1.0,
                                  distance, MoonDefinition.PeriodFor(distance, parentMass),
                                  System.Math.Clamp(MoonInclinationDeg, -90, 90));
    }

    private PlanetConfig? MoonConfig(Func<string, PlanetConfig?>? findPlanet, double latitudeDeg, double longitudeDeg)
    {
        // Moons of moons aren't supported: the planet must circle a star.
        if (findPlanet?.Invoke(MoonOf.Trim()) is not { MoonOf: null } parent) return null;
        var moon = MoonDefinitionFor(parent)!;
        bool locked = RotationMode != RotationMode.Free; // big moons are locked to their planets, as all of ours are
        return MoonConfigFor(parent, moon, latitudeDeg, longitudeDeg, isImaginary: true, locked,
                             RotationPeriodHours == 0 ? 24 : RotationPeriodHours, ObliquityDeg);
    }

    /// <summary>
    /// Standing on <paramref name="moon"/> of <paramref name="parent"/>: the parent's orbit round the star, the moon's
    /// round the planet. A locked moon gets no axial tilt (real ones have almost none, and a tilt would swing the planet
    /// up and down its sky every orbit).
    /// </summary>
    public static PlanetConfig MoonConfigFor(PlanetConfig parent, MoonDefinition moon, double latitudeDeg, double longitudeDeg,
                                             bool isImaginary, bool locked = true, double rotationHours = 24, double obliquityDeg = 0) =>
        new()
        {
            Planet = parent.Planet with { PlanetName = moon.Name, PlanetRadiusEarth = moon.RadiusEarth, IsImaginary = isImaginary },
            SemiMajorAxisAu = parent.SemiMajorAxisAu,
            OrbitalPeriodDays = parent.OrbitalPeriodDays,
            Eccentricity = parent.Eccentricity,
            InclinationDeg = parent.InclinationDeg,
            AscendingNodeDeg = parent.AscendingNodeDeg,
            ArgumentOfPeriapsisDeg = parent.ArgumentOfPeriapsisDeg,
            ObliquityDeg = locked ? 0 : obliquityDeg,
            TidallyLocked = locked,
            RotationPeriodHours = rotationHours,
            LatitudeDeg = latitudeDeg,
            LongitudeDeg = longitudeDeg,
            MoonOf = moon,
        };
}

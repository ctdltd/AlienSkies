namespace AlienSkies.Core.Astronomy;

/// <summary>
/// One companion sun of a <see cref="MultipleHost"/>. Either a star the catalog lacks, placed at its separation and
/// position angle from the host (as seen from Earth), or a catalog star (<paramref name="CatalogId"/>), placed where
/// the catalog puts it. Both circle the host face-on, like any companion without a measured orbit.
/// </summary>
/// <param name="AbsoluteV">Absolute V magnitude; for a catalog member, null keeps the catalog's.</param>
/// <param name="RadiusSolar">Radius when it isn't a main-sequence star (white dwarfs are Earth-sized).</param>
/// <param name="MassSolar">Mass when the estimate from its light would be wrong (brown dwarfs).</param>
public sealed record MultipleMember(string Name, double? AbsoluteV, double ColorBV, double SeparationArcsec = 0,
                                   double PositionAngleDeg = 0, double? RadiusSolar = null, string? CatalogId = null,
                                   double? MassSolar = null);

/// <summary>
/// A star with companions the star catalog can't link up on its own: they're missing from it (too faint, or lost in
/// the glare of a brighter star), blended into one catalog entry with the host, or too far apart in the catalog's
/// noisy parallaxes. Matched by the planet's host name: "HIP n" or a proper name for an imaginary planet, the
/// archive's host name for a real one.
/// </summary>
/// <param name="HostAbsoluteV">The host's own light, when its catalog entry blends it with a close companion.</param>
/// <param name="Hides">Catalog entries the members stand in for, kept out of the sky so nothing is drawn twice.</param>
public sealed record MultipleHost(string[] HostNames, MultipleMember[] Companions, string[] Hides,
                                  double? HostAbsoluteV = null, double? HostColorBV = null);

/// <summary>
/// Triple systems whose third sun the catalogs miss. Positions are from double-star measurements, rounded; the
/// pairs' own orbits aren't modelled. Absolute magnitudes use the catalog parallax so each sun is as bright as the
/// rest of the system.
/// </summary>
public static class KnownMultiples
{
    // 40 Eridani (Keid), 16.3 ly: an orange dwarf with a white dwarf and a red dwarf 400 AU away, themselves 35 AU
    // apart. Hipparcos measured only A. B: V 9.52, 0.014 R☉. C: V 11.17. A–B 83″ at PA 104°, B–C 8.8″.
    private static readonly MultipleMember[] Eri40 =
    [
        new("40 Eridani B", 11.03, 0.03, 83.4, 104, RadiusSolar: 0.014),
        new("40 Eridani C", 12.68, 1.67, 78.8, 98.7, RadiusSolar: 0.31),
    ];

    // 36 Ophiuchi, 19.4 ly: two orange dwarfs ~30 AU apart (one Hipparcos entry, HIP 84405) and a third, HIP 84478,
    // 700″ (4,300 AU) away. A V 5.08, B V 5.11, A–B 5.0″ at PA 145°.
    private static readonly MultipleMember[] Oph36FromA =
    [
        new("36 Ophiuchi B", 6.24, 0.86, 5.0, 145),
        new("36 Ophiuchi C", null, 1.13, CatalogId: "84478"),
    ];

    // GJ 667, 22.3 ly: a close orange pair (one Hipparcos entry, HIP 84709; 12 AU apart on a 42-year orbit) and the
    // red dwarf GJ 667 C, with its planets, 230 AU away. A V 6.29, B V 7.24, C V 10.22. A–B 1.8″, A–C 32.4″.
    private static readonly MultipleMember[] Gj667FromA =
    [
        new("GJ 667 B", 8.07, 1.15, 1.8, 250),
        new("GJ 667 C", 11.05, 1.57, 32.4, 63),
    ];

    // Brown dwarf partners (BrownDwarfs), with their own light, size and mass.
    private static MultipleMember Dwarf(string name, double separationArcsec, double positionAngleDeg)
    {
        var bd = BrownDwarfs.For(name, double.NaN, double.NaN) ?? throw new InvalidOperationException($"{name} isn't in BrownDwarfs.");
        return new(bd.Name, bd.AbsoluteV, bd.ColorBV, separationArcsec, positionAngleDeg, bd.RadiusSolar, MassSolar: bd.MassSolar);
    }

    private static readonly MultipleHost[] Hosts =
    [
        // ---- brown dwarfs ----
        // Luhman 16 AB, 6.5 ly: 3.5 AU apart on a 27-year orbit, about 1.5″ apart seen from here in the 2010s.
        new(["Luhman 16 A", "Luhman 16A"], [Dwarf("Luhman 16 B", 1.5, 135)], []),
        new(["Luhman 16 B", "Luhman 16B"], [Dwarf("Luhman 16 A", 1.5, 315)], []),
        // ε Indi Ba and Bb, 2.4 AU (0.7″) apart, and their orange sun ε Indi A (HIP 108870) 1 460 AU away. The tour
        // places Ba at its offset from A in the catalog's epoch (402″ at PA 88°), so A's catalog position is used as is.
        new(["Epsilon Indi Ba", "eps Indi Ba", "ε Indi Ba"],
            [Dwarf("Epsilon Indi Bb", 0.7, 140), new("Epsilon Indi A", null, 1.06, CatalogId: "108870")], ["108870"]),
        new(["Epsilon Indi Bb", "eps Indi Bb", "ε Indi Bb"],
            [Dwarf("Epsilon Indi Ba", 0.7, 320), new("Epsilon Indi A", null, 1.06, CatalogId: "108870")], ["108870"]),
        // Gliese 229 B, 7.8″ (45 AU) from its red dwarf Gliese 229 A (HIP 29295).
        new(["Gliese 229 B", "GJ 229 B", "Gl 229 B"], [new("Gliese 229 A", null, 1.49, CatalogId: "29295")], ["29295"]),
        // SCR 1845−6357: an M8.5 red dwarf (V 17.4, not in Hipparcos) with its T6 brown dwarf 1.17″ (4.5 AU) away.
        new(["SCR 1845-6357 B", "SCR J1845-6357 B"], [new("SCR 1845-6357 A", 19.15, 2.10, 1.17, 350, RadiusSolar: 0.11)], []),

        // ---- stars ----
        new(["HIP 19849", "40 Eridani A", "40 Eri A", "omicron2 Eridani", "Keid"], Eri40, ["19849"]),
        new(["HIP 84405", "36 Ophiuchi A", "36 Oph A"], Oph36FromA, ["84478"], HostAbsoluteV: 6.21, HostColorBV: 0.85),
        new(["HIP 84478", "36 Ophiuchi C", "36 Oph C"],
        [
            new("36 Ophiuchi A", 6.21, 0.85, CatalogId: "84405"),
            new("36 Ophiuchi B", 6.24, 0.86, CatalogId: "84405", SeparationArcsec: 5.0, PositionAngleDeg: 145),
        ], ["84405"]),
        new(["HIP 84709", "GJ 667 A", "GJ 667"], Gj667FromA, [], HostAbsoluteV: 7.12, HostColorBV: 1.03),
        new(["GJ 667 C"],
        [
            new("GJ 667 A", 7.12, 1.03, 32.4, 243),
            new("GJ 667 B", 8.07, 1.15, 34.2, 243.4),
        ], ["84709"]),
    ];

    /// <summary>The table entry for a planet's host name, or null.</summary>
    public static MultipleHost? For(string? hostName)
    {
        var name = hostName?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        return Hosts.FirstOrDefault(h => h.HostNames.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)));
    }

    public static IReadOnlyList<MultipleHost> All => Hosts;
}

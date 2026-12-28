# Design notes

## Architecture

```
AlienSkies.Core        net10.0          astronomy only: catalogs, coordinates, orbit and spin, sky re-projection
   ▲
AlienSkies.Rendering   net10.0          SkyScene (time, tour hops), SaverSettings, SkyRenderer (SkiaSharp)
   ▲
   ├── AlienSkies.Screensaver   net10.0-windows   WinForms .scr host
   ├── AlienSkies.Android       net10.0-android   screen saver, live wallpaper, settings app
   ├── AlienSkies.Mac           net10.0 (AOT)     NativeAOT dylib behind an Objective-C ScreenSaverView
   ├── AlienSkies.Linux         net10.0 (AOT)     X11 program: XScreenSaver hack or full screen
   └── tools/AlienSkies.Preview net10.0           renders one frame to PNG, any OS
```

Every host does the same three things: build a `SaverSettings`, wrap it in a `SkyScene`, and each frame hand an `SKCanvas` to `SkyRenderer.Draw`. The renderer knows nothing about the platform beyond a canvas size and a display density (for scaling star sizes, lines and text), so a drawing change shows up identically on every host and can be checked with the Preview tool.

**Windows.** `SkiaSharp.Views.WindowsForms` only ships for .NET Framework, so `SkiaPanel` is a minimal replacement: Skia draws straight into the pixels of a premultiplied-ARGB `System.Drawing.Bitmap`, which WinForms blits to the window. A 33 ms timer drives about 30 frames per second. The `.scr` is a single-file `dotnet publish` of this project, renamed (`publish.ps1`).

**Android.** Three entry points share one `AppSetup.EnsureInitialized`, which plugs the APK's `Assets/data` folder into `CatalogLoader.PlatformSource`:

* `AlienSkiesDream` is a `DreamService` (the system screen saver). It shows a `SkyView`, an `SKCanvasView` that redraws on the display's vsync through `Choreographer`, throttled to about 30 fps.
* `AlienSkiesWallpaper` is the live wallpaper. It draws on the wallpaper `SurfaceHolder` at about 15 fps, only while visible, and spreads 90° of azimuth across the launcher's home-screen pages. Its `WallpaperService.Engine` is a Java shim; see the Android note under known simplifications.
* `WallpaperSwitch` is behind the *Turn off live wallpaper* button. It remembers the live wallpaper Alien Skies replaced and can reset to the phone's default. Android gives apps no access to a previous picture, and none to the previous live wallpaper on Android 13, where a running engine is also the only sign that Alien Skies is on.
* `SettingsActivity` is the launcher icon, with `PreviewActivity` for a full-screen preview.

**Settings.** `SaverSettings` is a plain class whose properties carry `Category`, `DisplayName` and `Description` attributes. Windows shows it in a `PropertyGrid`; Android builds its settings screen from the same attributes by reflection, hiding the Windows-only multi-monitor panning option. Both save it as JSON, so a new setting appears on both platforms without UI code. The Android project roots `AlienSkies.Core` and `AlienSkies.Rendering` for the trimmer, because that reflection and `System.Text.Json` would otherwise lose properties in a Release build.

**Catalogs.** `CatalogLoader` looks in `<ApplicationData>/AlienSkies/data`, then a `data` folder beside the executable, then the host's `PlatformSource` (Android assets), and finally the small sample embedded in `AlienSkies.Core`.

## Pipeline

1. **Catalog → heliocentric Cartesian (once per catalog load).** RA, Dec, and parallax become an ICRS position in parsecs. Apparent V plus parallax gives absolute magnitude.
2. **Re-centre on the host star (once per planet).** For each star, `rel = star − host`. The direction is `rel/|rel|`, and the new apparent magnitude is `M + 5 log10(|rel|) − 5`. Stars fainter than the limiting magnitude are dropped. Sol is added explicitly so it can be marked.
3. **Planet orbit and spin (every frame).** Only the observer's horizon basis changes between frames. Stellar directions stay fixed because a planetary orbit of a few AU is negligible against parsec distances. That keeps per-frame cost to one dot-product pass over the visible stars.

Every vector stays in ICRS-aligned axes, so no rotation matrices pile up.

### Companion stars (second suns)

Catalog stars within max(0.02 pc, 0.5% of the host distance) of the host position are members of the host's own system. The nearest one is the host itself. The others become `CompanionStar`s instead of fixed stars, and each one moves along a binary orbit (`BinaryOrbit`):

* **Measured orbits** come from `KnownBinaries`, keyed by catalog id. α Cen B uses Pourbaix & Boyajian (2016): P = 79.91 yr, a = 17.66″ (23.6 AU at the catalog parallax), e = 0.524, i = 79.3°, Ω = 205.1°, ω = 232.3°, periastron 1875.66 + n·P. The tests check it against the sample catalog (B 17.8″ from A at PA 216° in 1991.25), against the ~4″ the pair closed to in 2016, and against Kepler's third law with 2.04 M☉.
* **Unmeasured pairs** get a stand-in: a circular orbit, face-on to Earth, with the catalog's projected separation as its radius and the period Kepler's third law gives for both stars' estimated masses. The pair's parallaxes are no better than the cross-match slop, so the line-of-sight offset is discarded; face-on keeps the pair exactly as far apart as the catalog shows them at every moment, and the companion sits at its catalog position at the catalog epoch (J1991.25).
* Elements use the visual-binary (Thiele–Innes) convention, measured on Earth's sky like the planets' elements: x north, y east, z away from Earth; the ascending node is where the secondary recedes.
* Every frame the companion is re-aimed from the planet's position (`offset(t) − planetOffset(t)`), so it shows both its own orbital motion and a few degrees of parallax from the planet's year.
* The disc size is measured where known and otherwise estimated along the main sequence (R ∝ L^0.2). Daylight comes from whichever sun is brightest above the horizon, so a companion alone in the sky gives a twilight glow.

The simulation clock's day 0 is **J2000.0** for binary orbits; `--year` in the Preview tool converts a calendar date. From the α Cen A sample, Toliman sweeps from 36 AU (1995, magnitude −18) in to 11.2 AU at periastron in 2035 (magnitude −20.5, ten times brighter, and visibly a disc):

![Sunset in 2035, with Toliman at periastron beside alf Cen A](images/alpha-cen-two-suns.png)

![Toliman alone in the sky in 2026, after alf Cen A has set](images/alpha-cen-toliman-night.png)

Reproduce with `dotnet run --project tools/AlienSkies.Preview -- --planet "alf Cen A (hypothetical Earth)" --days 12955.352 --az 255 --alt 10` and `--days 9700 --az 238 --alt 25`.

### Circumbinary planets (two suns, one orbit)

Some planets orbit both stars of a close pair: Kepler-16 b, Kepler-47 c, TOI-1338 b. The exoplanet archive flags them but doesn't describe the pair, so `KnownBinaries` carries each pair's masses, radii, colours, V-band light split and orbit from the discovery papers. When a planet's host name matches (`Kepler-16` or `Kepler-16 AB`):

* The planet's orbit is around the pair's **barycentre**, and Kepler's third law uses both masses (`ExoplanetSystem.CentralMassSolar`): 0.89 M☉ gives Kepler-16 b's measured 228.8 days, where star A alone would give 260.
* Star A sits at `−M_B/M · r(t)` and star B at `+M_A/M · r(t)` from the barycentre, where `r(t)` is the relative orbit. `AlienSky.HostOffsetAu(t)` and the companion's `OffsetAu(t)` give both.
* The archive's `sy_vmag` is the pair's combined light; it is split between the stars by their light fractions, so the two add back up to the catalog magnitude.
* Transit-found pairs and planets are both nearly edge-on to us, and the unmeasurable ascending nodes default to 0° for both, so they come out as nearly coplanar as measured (Kepler-16: within 0.3°). That means **the suns eclipse each other** as seen from the planet, at every conjunction.

`AlienSky.SunsFromPlanet(planetOffset, t)` returns every sun as seen from the planet, host first. Where a nearer disc overlaps a farther one, the farther sun is dimmed by the covered share of its disc (uniform discs, no limb darkening), and the renderer draws nearer suns on top, with a cool star crossing a hotter one drawn dark.

![Double sunset on Kepler-16 b](images/kepler16-double-sunset.png)

![Kepler-16 B crossing the face of Kepler-16 A, seen from the planet](images/kepler16-eclipse.png)

Reproduce with `--planet "Kepler-16 b" --days 10.775 --az 264 --alt 9 --fov 60` and `--days 7.57 --az 205 --alt 57.5 --fov 6 --width 800 --height 450`.

**Long-eclipse pairs.** `KnownBinaries` also lists five wide eclipsing binaries for imaginary planets: ε Aurigae, VV Cephei, 31 Cygni, ζ Aurigae and γ Persei. They carry aliases (`HIP 23416`, `Saclateni`, …) so a tour row naming the catalog star picks up the pair, with the catalog's combined light split by the light fractions. Times of periastron are set so the eclipse seen from Earth falls on its observed date; where ω isn't measured it is 90° (eclipse at periastron). An imaginary planet round any known pair now orbits both masses and is pushed out to the stable radius, like black hole binaries. ε Aurigae's eclipsing body is a dust disk round a hidden B star, 7.6 AU long and about 1 AU thick; it is drawn as a dark round disc 90 R☉ in radius, which hides about half the F star as the real eclipse does. A planet in the pair's orbit plane (tour `inclination` = the pair's) sees an eclipse once per turn of the pair. Preview: `--star "HIP 23416" --days 5964 --look-at-sun 1 --fov 3 --ground 0`.

## How big suns look

A sun's disc is drawn at its true angular size, 2 R★ / distance, from the star's radius and the planet's current place on its orbit, so it swells and shrinks round an eccentric one. At equal total starlight the width goes as (5772 K / T)²: 0.53° for our Sun from Earth, about 2° for a 3,000 K red dwarf. The radius has a floor of 1 density-independent pixel (`MinSunRadius`), which at 100° across a 1080 × 2400 phone (density 2.75) is a sun about 0.3° wide. The glow is sized from at least 3 (`MinSunGlowBase`), so small suns still stand out. Archive hosts with no measured radius are given the Sun's.

## Conventions

* **Inclination and ascending node** use exoplanet-archive conventions, measured against the plane of *Earth's* sky. Inclination 0° is face-on to us and 90° is edge-on. That is why the default is 90° rather than 0°: almost every planet with a well-measured inclination was found by transit, so it is nearly edge-on. A consequence is that **our Sun lies close to that planet's ecliptic**, so Sol passes through their zodiac. With an inclination of 0°, Sol would instead sit at their ecliptic pole.
* **The ascending node** is almost never known. It defaults to 0° and only rotates the orbit about our line of sight.
* **Spin:** obliquity tilts the spin pole away from the orbit normal, toward a direction given by "tilt direction" (measured in the orbit plane from the node). With obliquity 0, the planet's celestial pole is its ecliptic pole.
* **Tidal locking:** the rotation period equals the orbital period, phased so that longitude 0 faces the star. Eccentric orbits therefore show real optical libration; the tests see about 0.6° for TRAPPIST-1 e.
* **Azimuth** is measured from the planet's north through east.

## Milky Way and sibling planets

**Milky Way.** `MilkyWayModel` (Core) is a hand-built map of the band as seen from Earth, in galactic coordinates: a disc brighter toward the centre, the bulge and bright star clouds, the Great Rift, the Coalsack and the Ophiuchus clouds, the Magellanic Clouds, and 3-D value noise for clumps. The renderer paints it once into a 1024×340 equirectangular texture. A 3° mesh in the *viewer's* galactic coordinates carries, at each vertex, the texture coordinate of the patch Earth sees in that direction (`Galactic.EarthDirectionOf`): the band's light is treated as lying 1.5 kpc away, so a viewer at position **x** looking along **u** sees what Earth sees along **x** + 1.5 kpc·**u**. For every star within a few tens of parsecs that is the identity to under a degree, which is the honest answer; a planet 500 pc above the plane sees the band drop about 19° below the galactic equator. Viewers beyond 900 pc are clamped to that distance. Each frame re-projects the mesh into a small offscreen surface (about 0.3° per pixel) that is then stretched over the screen, because Skia's CPU rasteriser fills textured triangles slowly.

**Sibling planets.** Every other planet with the same host name (catalog or imaginary) is a `SiblingPlanet` on its own Keplerian orbit. Unknown inclinations take the viewer's, and all share the viewer's ascending node, because planets in one system are close to coplanar. The archive has no orbital phases, so each sibling starts at a fixed fraction of its orbit derived from its name. Brightness is reflected starlight with a Lambert phase law: m = m★(1 AU) − 2.5 log₁₀(p R² Φ(α) / (r² Δ²)), with geometric albedo p = 0.3 (0.5 for planets over 6 R⊕) and the radius from the archive's `pl_rade` (1 R⊕ when missing). Checked against Jupiter at opposition (−2.7) and Venus near greatest brilliancy (−4.5). A sibling whose disc spans more than a few pixels is drawn with its phase, lit on the side facing the star.

## Moons

`MoonDefinition` (Core) is a moon on a circular orbit round a planet, tilted `InclinationDeg` from the planet's orbit plane about the planet's ascending node, and prograde. `KnownMoons` holds the two candidate exomoons with the papers' fits: Kepler-1625 b I (Teachey & Kipping 2018: about 4 R⊕, 40 planet radii out, a 4 M♃ planet of 11.4 R⊕, tilt taken as 42°) and Kepler-1708 b I (Kipping et al. 2022: 2.61 R⊕, 11.7 planet radii, 9° tilt, planet 9.96 R⊕, mass under 4.6 M♃, one assumed). Periods come from Kepler's third law round the planet.

An imaginary planet with **Moon of** set is a moon instead. Its planet is looked up by name (catalog, or an imaginary planet that isn't itself a moon), and the viewer's `PlanetConfig` keeps the planet's orbit round the star with the moon's orbit in `MoonOf`, so `PlanetFrame.PlanetOffsetAu` = planet + moon offset and everything that works from the viewer's position (suns, siblings, black holes, flights) follows. `ParentOffsetAu` is the planet itself. A locked moon (the default; *Rotation: Free* unlocks it) spins once per moon orbit with longitude 0 facing the planet and no axial tilt, so the planet stays fixed in its sky while the sun crosses once per orbit. The catalog has no planet masses, so the planet's is estimated from its radius (rocky M ∝ R^3.7, Neptunes 2.7 R^1.3, a Jupiter mass from 10 R⊕ up). The default distance is 15 planet radii (Ganymede), pulled in to a third of the Hill radius for close-in giants and never under 3 radii (Roche).

Drawing: brightness and phase use the same reflected-light model as sibling planets (`SiblingPlanet.ObserveBody`). The planet a moon circles is drawn after the suns as a globe: base colour and per-planet cloud bands across its equator (taken to lie in its orbit plane), clipped to the lit part, a limb-darkening gradient, and an unlit side that hides the stars (sky-coloured by day, dull red for a giant within 0.1 AU of its star). Where it overlaps a sun's disc that sun is dimmed by the covered fraction (`AlienSky.CoveredFraction`), so the sky darkens during the eclipse, and a thin ring of sunlight edges the planet. Moons over 10 px wide get the same globe treatment (bands above 2 R⊕, dark patches below); smaller ones are phased discs or points. Cost is a few path fills per frame, unmeasurable against the Milky Way.

## Black holes

`BlackHoles` (Core) lists stellar black holes with a visible companion and a measured orbit: Gaia BH1, BH2, BH3, Cygnus X-1, V616 Mon, XTE J1118+480, V404 Cyg, GRO J1655-40 and GRS 1915+105. A planet's host is matched by name or alias, or by position within 0.1° (so an invented tour-list star at the right RA/Dec works). The pair then becomes a circumbinary host whose secondary is the hole: it is no sun and adds no light, but it swings round the barycentre opposite the star. Imaginary planets around one orbit both masses and are pushed out to 1.2× the Holman & Wiegert (1999) critical radius (6 AU for Gaia BH1, about 90 AU for Gaia BH3).

**Lens.** A point-mass lens with the sky at infinity: a ray seen at angle θ from the hole comes from β = θ − θE²/θ, with θE = √(4GM/c²D). Lensing conserves surface brightness, so the region round the hole (4 θE) is drawn again unlensed into an offscreen bitmap (Milky Way, ecliptic, figures, stars, and any sun farther away than the hole) and every pixel is resampled from its source position, bilinear, through a map built once per ring size. The deflection fades to zero over the outer half of the region so it joins the untouched sky. Regions wider than 520 px are worked at reduced resolution. The shadow is the photon sphere's, 3√3 GM/c² over the distance.

From any stable orbit θE is a few arcseconds (Gaia BH1 from 6 AU: 0.86′), so by default the ring is drawn 8° across, with the shadow at 0.42 θE, and the overlay prints the enlargement.

**Accretion disk.** X-ray binaries get a disk in the binary's orbit plane, its real outer size 0.7 of the hole's Roche lobe (Eggleton 1983) unless the enlarged drawing is larger (2 θE), opened to at least 8° from edge-on. It is a Gouraud-shaded triangle mesh, white-hot inside and orange at the rim, brighter on the side moving towards the viewer. The near half is drawn as is, over the shadow. The far half is drawn through the lens point by point, with θE scaled by √(depth behind the hole / half the disk size) so the bending vanishes where the disk passes level with the hole; both images are drawn, which lifts the far side into a halo over and under the shadow, as in renderings seen from close by.

## Neutron stars and pulsars

`NeutronStars` (Core) lists pulsars with planets (PSR B1257+12, J1719−1438, J2322−2650, B0329+54, B1620−26), famous lone neutron stars given imaginary planets (Crab, Vela, Geminga, RX J1856.5−3754), twelve magnetars (`Magnetar`, spins of 1 to 11 s, a 4 million K surface or, for 4U 0142+61, its measured optical light; the overlay calls them magnetars and their beams turn at real speed, since all are slower than the default 4 s) and X-ray binaries with a measured orbit (Gaia NS1, PSR B1259−63, Vela X-1, X Persei, Cen X-3, Her X-1, PSR J1023+0038, Sco X-1, Cyg X-2). They are matched by name or alias, or by position within 0.02° (tighter than black holes, so a catalog star near a lone pulsar isn't taken for one). Any other host named "PSR …", and a tour list's invented star of type `pulsar`, `magnetar` or `neutron star` not in the table, is a typical one (1.4 M☉, 12 km, 300 000 K, no known spin).

**Light.** A neutron star's own light is a black body of radius R at temperature T, scaled from the Sun at 550 nm: M_V = 4.83 − 5 log₁₀(R/R☉) − 2.5 log₁₀(B(T)/B(5772 K)). 12 km at 120 000 K (old millisecond pulsars, after PSR J0437−4715's ultraviolet glow) gives M_V ≈ 22; RX J1856.5−3754 at 600 000 K, ≈ 20 (measured 20.2). The Crab (M_V 3.7, magnetospheric), Vela and Geminga use their measured magnitudes, and disk-fed X-ray binaries the light of their disk (Sco X-1 about −0.7). B−V is −0.4, the bluest the colour scale has. So PSR B1257+12 seen from planet c is a point of magnitude −11.6, about the full Moon: no daylight. The archive's V magnitudes for pulsar hosts belong to other stars and are ignored.

**Pulsar hosts** are drawn as a sun of the neutron star's size (a few pixels, the minimum) and colour. Imaginary planets default to 1 AU.

**X-ray binaries** work like black hole binaries: the ordinary star is the sun and the planet circles both, at least 1.2× the Holman & Wiegert critical radius out; the neutron star is a companion sun of its own tiny size and brightness, on the measured orbit. An imaginary planet's Earth-equivalent distance counts the disk's light too (Sco X-1's planet sits at 13 AU rather than 2.6).

**Beams.** Radio and X-ray beams are invisible and a millisecond pulsar turns hundreds of times a second, so they are drawn as faint additive light turning once every `PulsarBeamSeconds` (4 s; the real period if slower; 0 = off), and the overlay states the slow-down. The spin axis leans 20° from the orbit's axis (the planet's own, or the binary's) and each beam sits 70° from it, so a beam passes close to the planet as it turns; within 15° of pointing at it the star flashes. Each beam is a cone 5° in half-width out to four times the planet's distance, drawn as a three-vertex-wide Gouraud strip (dark edges, bright middle) fading outwards. About 3 ms per 1080p frame on a desktop CPU when a beam crosses much of the screen.

**Disks** reuse the black hole's disk mesh, in the binary's orbit plane, added as light (so they brighten a day sky), at least 5° in radius (the real ones are a few tenths of a degree from a stable orbit; the overlay states the factor) and opened at least 25° from edge-on.

## Brown dwarfs

`BrownDwarfs` (Core) holds the field sequence from M6 to Y4: temperatures and radii from Pecaut & Mamajek (2013, 2022 table), M_V from the same table down to L4 (22.3) and beyond it extended with a V-band bolometric correction growing from 7.5 to about 11 as sodium and potassium absorption deepens (L5 22.9, T0 25.0, T5 26.3, T8 28.8, Y0 31.5; ±1 mag), and typical masses for a field dwarf a few billion years old. It also lists named ones: nearby ones for the tour (Luhman 16 A and B, WISE 0855−0714, ε Indi Ba and Bb, Gliese 229 B drawn as one with both halves' light, SCR 1845−6357 B, UGPS J0722−0540, 2MASS J0415−0935, WISE 1828+2650, LP 944−20, Teide 1, W1935) and the planet catalog's brown dwarf hosts (2M1207 A, 2MASS J0441+2301, Oph 11, FU Tau, USco CTIO 108, 2MASS J0249−0557 A, CFBDSIR 1458, WISE 1217+16 A, DENIS J0823−49), each with a measured temperature and, for young swollen ones, radius; M_V is the sequence's at that temperature, brightened by the larger surface. They match by name or alias first, then by position within 0.001° (Gliese 229 B is 7.8″ from Gliese 229 A). Any other catalog host under 0.075 M☉ with no V magnitude (most microlensing finds) is a typical old one of its mass (after Burrows et al. 1997: 40 Jupiter masses ≈ 750 K); before this they fell back to the Sun's brightness.

**Colour.** B−V means little for a brown dwarf, so it carries the B−V a black body of its temperature would have (inverse of the Ballesteros formula) and `StarColor` continues past B−V 2.0 in steps of 0.5 to 9.5 (930 K), where a black body is redder than sRGB can show and stays pure red. Catalog stars redder than B−V 2.0 (about 300 carbon stars and Miras) now come out redder too, instead of stopping at 3 170 K orange.

**Disc.** A sun's disc is drawn at full colour as long as its light per unit area is at least about three full Moons'; below that (only brown dwarfs get there), the disc and its glow dim with the fourth root of the surface brightness and are paled less towards white. A T dwarf's face is a dull red, WISE 0855−0714's a near-black disc with a faint red rim of glow.

**Orbits.** Imaginary planets go where they get Earth's total sunlight (L = R²T⁴), a few thousandths of an AU out, but at least 1.1× the fluid Roche limit for an Earth-density planet (2.44 R (ρ/ρ⊕)^⅓, about six brown dwarf radii); the coolest Y dwarfs can't warm a planet that survives. Partners come from `KnownMultiples`: Luhman 16's other half, ε Indi Bb and ε Indi A (catalog), Gliese 229 A (catalog), SCR 1845−6357 A. The overlay adds a line with the type, mass, size, temperature and how little of the light is visible.
## Globular clusters

`GlobularClusters` (Core) holds ω Centauri: centre and integrated M_V −10.26 from Harris (2010 edition), distance 5.43 kpc (Baumgardt & Vasiliev 2021), a Plummer sphere whose scale radius is the 7.9 pc half-light radius, and a 76 pc tidal radius. A host inside the tidal radius (a tour list's invented star, at the cluster's RA/Dec and distance or a little off) gets a `ClusterSky`, because none of the cluster's stars are in the catalog.

**Population.** An old (12 Gyr), metal-poor luminosity function in 0.1-mag bins. Evolved stars follow the fuel-consumption theorem: about 2×10⁻¹¹ stars per L☉ per year leave the main sequence, so each phase holds that rate times its lifetime (upper giant branch 40 Myr, AGB 15 Myr, horizontal branch 100 Myr, subgiants 500 Myr; the giant branch's slope dN/dM ∝ 10^0.3M carries it down to its base). For ω Cen that gives about 3,000 horizontal-branch stars, 55% blue, 20% red and 25% an extreme-blue tail fainter in V, as observed. The main sequence is a flattened mass function (dN/dm ∝ m⁻¹, 0.1 to 0.8 M☉) through a metal-poor mass–M_V–B−V table, scaled so the whole cluster has its measured light.

**Which stars.** From the core over a million stars would pass the naked-eye limit, so only the brightest `StarBudget` (12,000) are made. For each bin, the farthest a star can be and still reach magnitude m is known, and the share of the cluster within that distance of the observer comes from a table of the Plummer density averaged over spheres round the observer (log-spaced radii, 96 angular bins each). A bisection finds the magnitude where the expected count fills the budget; then each bin draws a Poisson number of stars, each placed by the radial table, then the angular one, then rejection sampling inside the angular bin (density falls monotonically across it), so the core stays a smooth peak rather than a disc the size of a bin. Stars nearer than 0.01 pc (2,000 AU) are left out. The seed comes from the cluster and the host's position, so a planet always gets the same sky.

**Glow.** The rest of the light shines as a glow. The light along a sight line through a Plummer sphere has a closed form, ρ₀a⁵∫(c²+w²)^−5/2 dw with c² = a² + b², turned into V mag/arcsec²; from ω Cen's core it is about 17.8 everywhere, forty times a dark sky on Earth. The drawn stars' share of the total flux (from a Fibonacci-lattice sum of the same integral) is taken off, uniformly, and the glow is computed per pixel on a bitmap about 160 px across and stretched like the Milky Way, as a pale yellow-white (B−V 0.75) on a log scale. The glow also brightens the sky the eye sees against: Schaefer's (1990) naked-eye limit, 7.93 − 5 log₁₀(10^(4.316 − μ/5) + 1), drops from 6.5 under a dark sky to about 3.8 at the core, so a star is only made where it beats that limit in its own direction, and the renderer lowers the limiting magnitude by the least drop anywhere in the sky, which sizes the star dots to match. Stars brighter than −3 (none in Earth's sky, but hundreds from the core) get a soft halo.

**Flights** carry each end's cluster stars as flight stars, and draw the glow from wherever the ship is within three tidal radii, so arriving at the cluster shows it grow from a fuzzy ball into the whole sky.

About +4 ms (glow and upscale) plus the stars themselves per 1080p frame on a desktop CPU: 12 ms a frame from the core against 4 ms for an ordinary sky. Not yet timed on a phone.
## Other galaxies

`Galaxies` (Core) models five Local Group galaxies: the Milky Way, both Magellanic Clouds, Andromeda and Triangulum. Each is an exponential disc plus a Plummer bulge and a 100 pc dust layer, with its measured distance, luminosity, scale length, tilt and direction of spin. `GalaxySky.For` applies to a host over 3 kpc above or below the Milky Way's mid-plane, or past 5.5 scale lengths; every catalog planet and ω Cen stay on the ordinary path. A host far out in the halo (S5-HVS1 in the runaway stars tour) crosses that line and sees the disc from outside.

**Structure.** `Galaxy.Disc` gives light, warmth and dust at a point of the disc: trailing logarithmic arms, a bar, Andromeda's 10 kpc ring, and noise. Which side the arms wind follows from the receding end and the near side (`PoleFrom`). Triangulum's near side is taken to be the one that makes its arms trail. The course of the arms is not a map.

**Seen from outside**, a galaxy is one 768-pixel face-on picture lying in its disc plane. A flat picture seen by a flat-screen camera is a perspective matrix, so a single `DrawImage` is right from any distance and angle, in flight too; the round bulge is a radial gradient on top. Pictures wider than a fifth of the screen go through a 640-pixel offscreen surface: at full resolution Skia took about 75 ms a 1080p frame, this way the whole frame takes about 13 ms (19 ms inside the Large Magellanic Cloud, with 12,000 stars and its own glow).

**Brightness.** Surface brightness is drawn as its 0.6 power, so arms the eye would barely catch show up, as in the Milky Way band. *Milky Way brightness* and *Show the Milky Way* apply to all of it.

**Nearby stars** follow the Sun's neighbourhood: Bahcall and Soneira's (1980) luminosity function, giant share and scale heights, scaled by the disc's light at the planet and a judged factor for young stars. At the Sun's own place the recipe gives 521, 5,341 and 9,386 stars to magnitudes 4, 6 and 6.5; the full catalog has 518, 5,037 and 8,866. At most the brightest 12,000 are kept. The galaxy's own band (`GalaxyGlow`) adds up disc, bulge and dust along each sight line into a 480 × 240 map, once per planet.

## Variable stars

`VariableStars` (Core) lists about thirty well-known variables and gives each a model light curve by kind (`VariableKind`): eclipsing (Algol, β Lyrae, ε Aurigae), pulsating (Mira, χ Cygni, R Leonis, R Hydrae, R Doradus, δ Cephei, η Aquilae, ζ Geminorum, Polaris, RR Lyrae), semi-regular (Betelgeuse, Antares), irregular (γ Cassiopeiae, P Cygni, η Carinae), dipping (Tabby's Star), soot fades (R Coronae Borealis) and flares (Proxima Centauri, UV Ceti, Wolf 359, TRAPPIST-1, AU Mic, YZ Ceti, EV Lac, YZ CMi, EQ Peg, Barnard's Star). Any other red dwarf (B−V ≥ 1.4, M_V ≥ 8.5) flares at a modest rate. Periods, ranges and epochs come from the GCVS and AAVSO, so maxima and eclipses fall on their real dates as seen from Earth (R Hya, R Dor and Antares have approximate phases).

**Curves.** Pulsators fall smoothly over (1 − rise) of the cycle and climb back over the rest (Cepheids rise in a quarter, Miras in about 0.4), reddening toward minimum (`ColorSwing`). Eclipses are rounded V shapes, ε Aurigae's flat-bottomed. Semi-regulars are two sines plus slow noise; irregulars are smooth value noise. Flares, dips and soot fades are random events drawn from a SplitMix64 hash of the star's name and a time slot, so every monitor's process and every run see the same ones: flares come in hour slots with N(&gt;A) ∝ A^−1.3 (Proxima: 8 a day of 0.1 mag, about one of 1 mag every two days, capped at 4 mag), a fast rise and a two-part exponential decay of 3 minutes × (A/0.1)^0.6, and their light is blue-white (B−V shifted by −1.6 × the flare's share). Tabby's dips are 0.5 to 22% deep and 0.4 to 4.4 days wide; R CrB fades 3 to 7 mag over 15 to 40 days and recovers over months.

**Viewpoint.** A curve is defined on Earth's clock. `VariableStars.View` shifts it by the difference in light travel time ((d_viewer − d_Earth) × 1191.5 days per pc), and scales eclipse depth by the angle between the viewer's and Earth's lines of sight to the pair, down to 0 at `ViewToleranceDeg` (Algol 16°, ε Aur 3°): only viewers near the orbit plane see eclipses. Pulsations and flares look the same from anywhere.

**Night sky.** `AlienSky.Build` attaches a `VariableView` to each variable `VisibleStar` and keeps catalog stars that are fainter than the limit but can brighten past it (`MaxBrightening`: χ Cygni and R Leonis at maximum, a red dwarf in a flare). `ApparentMagnitude` stays the catalog level; the renderer adds the light curve each frame. Labels go by the catalog level, so a flare doesn't flash a name on and off.

**Suns.** `AlienSky.HostVariable` is the host's curve as its planet sees it (light-time shifted to the star itself); companions carry their own (40 Eridani C and GJ 667 C are red dwarfs and flare). Eclipsing hosts are left out: Algol is in `KnownBinaries` as a pair (Baron et al. 2012; Algol C left out), so its planet sees the subgiant cross the B star itself, and ε Aurigae already was. `SunsFromPlanet` folds the light into each sun's magnitude and colour, which drives daylight, and reports `Variation`, the flux ratio, which swells the glow and whitens the disc in a flare and darkens it as a star fades. A planet's Earth-equivalent distance uses the catalog (mean) light, so a Mira's planet freezes in deep twilight near minimum: in visible light Mira drops 200-fold, though its total output changes far less. The info line says what the host is doing ("Proxima Centauri is flaring: 3.4× its usual light", "Mira pulsates every 331.96 days: now 12% of its brightest").

**Pace.** Everything runs on the simulated clock (`TimeScale`, 600× by default), so a strong flare lasts a few seconds on screen and Mira's cycle about 13 hours. `ShowVariableStars` turns it all off. Preview: `--next-flare 1.5` jumps to the host's next flare that strong, `--look-at-star Mira` turns to a night-sky star, `--variable 0` keeps stars steady.

## Known simplifications (TODO)

* Proper motion and radial velocity are not yet propagated. That matters for nearby systems and for a "simultaneous" sky.
* Interstellar extinction is ignored. Each star's absolute magnitude is taken from its dimmed apparent V, so it already carries the dust between Earth and the star. Stars seen from a host closer to them than we are therefore look slightly too faint, and no dust is added along the new line of sight. Inside about 100 pc (the Local Bubble) both effects are under 0.1 mag.
* **The sky is incomplete for distant hosts.** Hipparcos only holds stars that are bright from Earth (complete to about V 8), so the host's own neighbours go missing. Re-viewing Hipparcos-based HYG data, the naked-eye count (V ≤ 6.5) is 8,589 from Earth, 8,496 from 48 pc, 6,585 from 178 pc (Kepler-186), 1,953 from 550 pc (Kepler-452) and none from a microlensing host several kpc away, where a real sky would hold thousands. Beyond about 300 pc most of the remaining stars also have parallaxes too noisy to place well. A deeper Gaia catalog (`--gaia-limit`) helps out to a few hundred pc.
* Only α Cen AB has a measured binary orbit so far; other catalog companions circle face-on at their projected separation. Circumbinary systems are limited to those in `KnownBinaries` (Kepler-16, Kepler-47, TOI-1338 and the five long-eclipse pairs); others in a full archive build are treated as single stars.
* Black holes are Schwarzschild (no spin) thin lenses with the sky at infinity, and the lens and disk are enlarged by default. The disk's far-side bending is a picture, not a ray trace. Black holes are not shown during flights.
* Binary and planet orbits are fixed Kepler ellipses. Real circumbinary planets precess and their orbits wobble with the pair, which this ignores.
* The host star itself stays at the centre of an S-type planet's orbit: the planet's motion with its host around the binary barycentre doesn't change what it sees.
* Globular cluster stars are made up: real numbers, invented places. The cluster is a round Plummer sphere (ω Cen is slightly flattened and has a flatter core), the glow's colour and the drawn-star share are the same in every direction, and only stars that would be naked-eye objects are made. Field stars seen from 5 kpc are as sparse as for any distant host.
* If the host itself is missing from the star catalog, its nearest companion is taken for the host.
* Host luminosity comes from the archive's `sy_vmag`, which is the *system* magnitude and slightly too bright for multiples (except circumbinary hosts, where it is split between the two stars).
* Star colours are black-body sRGB colours (D65 white) at the temperature B−V implies, saturated 1.5× by default (the "Star colour boost" setting; 1 = true colour). B−V is a poor thermometer for the hottest stars, which saturate to the same pale blue anyway. Gaia stars get B−V from BP−RP through a curve calibrated, at catalog build time, on the Hipparcos stars that have both colours.
* Hipparcos stars with no usable parallax take Gaia DR3's when it is significant; otherwise they are dropped. Gaia stars that are already in Hipparcos are skipped, so the two catalogs don't double up.
* The SkiaSharp renderer draws on the CPU. It should handle tens of thousands of visible stars, but a GPU path (Skia's GL backend) is the next step if a full Gaia catalog is used.
* Host-star colour isn't in the exoplanet archive. It comes from the catalog star at the host position when one matches the host's brightness within 1 mag; otherwise it is estimated from absolute magnitude along the main sequence, and giant hosts come out too blue.
* Android: `WallpaperService.Engine` is a Java inner class, and the .NET for Android 10 wrapper generator emits an invalid constructor for C# subclasses of inner classes. The Engine therefore lives in a small Java shim (`src/AlienSkies.Android/Java/SkyWallpaperService.java`) that forwards callbacks to C#.

## Roadmap ideas

**Sky realism**
* Sibling planets visible as "wanderers" (done; see "Milky Way and sibling planets" above)
* Moons, user-defined (done; see "Moons" below)
* Atmospheric extinction and airmass dimming near the horizon, plus sky colour from host temperature (red-dwarf daylight)
* Milky Way band (done as a hand-built model; a Gaia density map would be more faithful)
* Proper-motion epoch slider: the sky from here, 100,000 years from now

**Teaching overlays**
* Earth's constellations, distorted (done: all 88 from Stellarium's modern sky culture; 7 figure stars with no usable Hipparcos parallax, such as β Phe, are skipped)
* "Where is Earth?" marker with distance and light-travel time ("the light you see left the Sun in 1999")
* Local constellations, procedurally drawn by linking each system's own brightest stars
* Highlight the planet's ecliptic, celestial equator, and pole star

**Screen saver UX**
* Tour mode with a cinematic flight between systems (done: `Core/Travel` re-projects every star from the moving viewpoint; see below)
* Choose systems by filter: habitable zone, within N light-years, transiting only
* "What can they see?" mode: show whether Earth would transit the Sun as seen from that planet
* Per-monitor modes: one panorama, or a different planet on each screen

**Platform**
* GPU rendering (SkiaSharp's GL backend)
* macOS `.saver` reusing the SkiaSharp renderer (done: Objective-C `ScreenSaverView` plus the shared code as a NativeAOT dylib; see `src/AlienSkies.Mac`)
* Linux screen saver (done: an X11 program, NativeAOT-compiled, that works as an XScreenSaver hack or full screen under any idle tool; see `src/AlienSkies.Linux`)
* Android: a daylight-aware dim mode for bedside docks

## Flights between systems

Tour mode can fly to each new planet instead of cutting to it (`TourFlights`, on by default). The pieces:

* `Core/Travel/FlightTimeline` is pure timing over progress u ∈ [0, 1]: lift-off (the surface dissolves), turn-out (the
  camera swings to face the destination), cruise (smooth start and stop along a straight line), turn-in, landing. Every
  curve is continuous, and the viewpoint never moves while the ground is visible or the camera is turning.
* `Core/Travel/FlightSky` holds the catalog plus both hosts, their companions and Sol as positions, and re-projects all of
  them for any viewpoint each frame (direction and inverse-square brightness). The optional near-light-speed look adds
  relativistic aberration and a Doppler tint, at a purely visual top speed of 0.6 c.
* `Rendering/TourFlight` holds the departure and arrival scenes (sharing the tour's clock, so both skies keep turning)
  and the progress; `SkyScene.Tick` advances it and swaps in the arrival planet on landing.
* `SkyRenderer.Flight.cs` draws it. At both ends the flight camera equals the surface camera and `FlightSky` agrees with
  that planet's `AlienSky`, so the surface view is simply drawn on top at the dissolve's opacity, with no jump.

`tools/AlienSkies.Preview --to <planet> --frames N` renders a flight as a numbered frame sequence, and CI uploads one.

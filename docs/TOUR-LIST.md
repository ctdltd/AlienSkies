# Tour list files

A tour list is a CSV file of imaginary planets for tour mode to visit, in file order, looping back to the top when it reaches the end. Set it as **Tour list file** in the Tour settings (or `TourListFile` in `settings.json`) and turn **Tour mode** on. The tour interval, flights and the random spot on each planet's surface work as usual; a tour interval of 0 stays on each planet until its sky has turned once (capped at an hour), so a `day_hours` column sets how long each stop lasts. While a tour list is set, the tour visits only its planets, and **Include imaginary planets** is not used.

## Format

- The first line that isn't blank or a `#` comment is the header. Column names are case-insensitive and can come in any order.
- `star` is the only required column (a moon row can use `moon_of` instead). Every other cell can be left blank, or the column left out, to get the default.
- Numbers use a dot for decimals (`0.9`, not `0,9`). Wrap a cell in double quotes if it contains a comma.
- Lines that start with `#` and blank lines are skipped.
- A whole line wrapped in one pair of double quotes (as some spreadsheets save it) is read as the line inside the quotes.

| Column | Meaning | Blank means |
|---|---|---|
| `star` | Host star: a catalog name (`Tau Ceti`) or `HIP 12345` | *required* |
| `planet` | Planet name shown in the overlay | `<star> (imaginary)` |
| `orbit_au` | Orbital radius in AU | Where it gets the same starlight Earth gets from the Sun |
| `period_days` | Orbital period in days | Kepler's third law from the star's estimated mass (recommended) |
| `eccentricity` | 0 to 0.99 | 0 (circular) |
| `inclination` | Degrees, measured from Earth (90 = edge-on, our Sun in its zodiac) | 90 |
| `day_hours` | Rotation period in hours; negative is retrograde | 24 |
| `tilt` | Axial tilt in degrees | 23.44 (Earth's) |
| `locked` | `yes`, `no` or `auto` for tidal locking | `auto` (locked if the orbit is under 0.1 AU) |
| `ra` | Invented star only: right ascension in degrees (0 to 360) | |
| `dec` | Invented star only: declination in degrees (−90 to 90) | |
| `distance_ly` | Invented star only: distance from the Sun in light-years | |
| `spectral_type` | Invented star only: MK type such as `G2V`, `K1III`, `M5.5V`, an L, T or Y brown dwarf type such as `T6`, or `pulsar` / `magnetar` / `neutron star` | |
| `radius` | Size in Earth radii (how bright it looks from its neighbours) | 1 (Earth's size) |
| `moon_of` | Makes the row a moon of this planet (catalog name such as `eps Eri b`, or an imaginary planet); `star` and the orbit columns are then not needed and ignored | blank: a planet round `star` |
| `moon_distance` | Moon only: distance from the planet's centre in planet radii | 15, or closer when the star would pull the moon away |
| `moon_tilt` | Moon only: tilt of its orbit to the planet's, degrees | 0 (an eclipse of the sun every moon orbit) |

## Invented stars

A star that isn't in the catalog needs all four of `ra`, `dec`, `distance_ly` and `spectral_type`; without them the row is skipped. Its brightness and colour come from typical values for the spectral type (main sequence by default; classes IV, III, II and I are accepted too). White dwarfs aren't supported. These columns are ignored for stars the catalog already knows.

A `spectral_type` of `pulsar`, `magnetar` or `neutron star` makes the host a neutron star. One that Alien Skies lists (PSR B1257+12, the Crab, Vela, Geminga, a dozen magnetars and others; matched by name or position) brings its own brightness, mass and spin; any other is a typical 1.4 M☉ neutron star with no known pulses. With no `orbit_au` the planet circles it at 1 AU, since its light is far too faint to set a comfortable distance by. For an X-ray binary such as Vela X-1 or Scorpius X-1, name the ordinary star and give its spectral type: the neutron star partner is added by itself.

An L, T or Y `spectral_type` (`L0` to `Y4`) makes the host a brown dwarf: a typical field one of that type, about Jupiter's size, glowing a dim deep red (Y dwarfs barely at all). One that Alien Skies lists (Luhman 16 A and B, WISE 0855−0714, ε Indi Ba and Bb, Gliese 229 B, Teide 1 and others; matched by name or position) brings its own temperature, size and mass, and its partners: Luhman 16's other half, or the ordinary star ε Indi A or Gliese 229 A shining as a second sun. With no `orbit_au` the planet goes where it gets Earth's sunlight counting the infrared, a few thousandths of an AU out, or just outside the Roche limit for the coolest ones.

An invented star is the sun of its own planets and is shown during flights to it, but it doesn't appear in the sky seen from other planets.

An invented star placed inside Omega Centauri (within about 76 parsecs, 250 light-years, of its centre at RA 201.697°, Dec −47.480°, 17,711 light-years) sees the cluster around it: Alien Skies fills the sky with stars made up from a model of the cluster, and its glow. One arcminute on the sky there is about 5 light-years; at that declination a degree of RA is only 0.68° on the sky, so the tour's stop at RA 201.845° is 6′ (30 light-years) east of the centre.

An invented star more than about 10,000 light-years above or below the Milky Way's disc, or past its edge, leaves our galaxy's sky behind: Alien Skies draws the Milky Way and the other nearby galaxies from outside. Inside the Large or Small Magellanic Cloud, the Andromeda Galaxy or the Triangulum Galaxy (within 3,000 parsecs of the disc's mid-plane) the planet also gets made-up stars and the glow of that galaxy. The stars thin out away from the mid-plane, so take the position close to it, as the nearby galaxies tour does; `tests/AlienSkies.Core.Tests/GalaxyTests.cs` checks that for the tour's stops.

## Example

```csv
star,planet,orbit_au,period_days,eccentricity,inclination,day_hours,tilt,locked,ra,dec,distance_ly,spectral_type
# Real stars: only the name is needed
Tau Ceti,Tau Ceti f
Vega,
# A catalog star with a custom orbit and day
HIP 8102,Ceti Prime,0.9,,0.05,60,30,12,no
# Invented stars
Nova Kessa,Kessa II,,,,,,,,123.4,-45.6,85,K1V
Red Lantern,Ember,,,,,,,yes,200,10,30,M4V
```

## Moons

A row with `moon_of` is a moon of that planet: it circles the planet, locked facing it (unless `locked` is `no`), and the planet hangs in its sky and passes in front of the sun. Standing on the planet, or on another moon of it, the moon shows as a phased disc. The planet is looked up when the tour gets to the row, so a misspelt name sends the tour to a random catalog planet instead.

```csv
star,planet,moon_of,moon_distance,moon_tilt,radius
,Pandora,eps Eri b,,,
,Hot Moon,51 Peg b,,,0.5
```

## Problems

Rows that can't be used (an unknown star without position and type, a number that doesn't parse, an unknown `locked` value) are skipped, and the rest of the list still loads. The reasons are written to `tour-list-problems.txt` next to `settings.json` (`%APPDATA%\AlienSkies` on Windows, `~/.config/AlienSkies` on Linux and macOS). On Android, choosing the file shows how many planets it holds and any problems. The Preview tool prints them too (`--tour-list file.csv`).

On Android the chosen file is copied into the app, so choose it again after editing it.

## Downloading the sample tours

The settings screens can fetch the ready-made tours below straight from this repository's [tours](../tours) folder on GitHub, so new tours added there show up without a new release:

- **Windows:** open the **Tour list file** drop-down. It lists *None*, *Browse for a file…* and every tour on GitHub. Choosing a tour downloads it to `%APPDATA%\AlienSkies\tours\` and sets the setting to that copy.
- **Android:** press **Get from GitHub** under *Tour list file* and tap a tour. It is downloaded into the app and checked like a chosen file.

Choosing a tour again downloads the latest copy. Tours downloaded before are marked *(downloaded)* and still listed, and still usable, when GitHub can't be reached. Only the settings screens go online, only when you open the list, and they send nothing but the requests for the public folder listing and the file. macOS and Linux don't have this yet: download a file from the folder and set its path.

## Sample tours

The [tours](../tours) folder has ready-made lists. Every row in them loads against the shipped star catalog.

| File | Tour |
|---|---|
| `TrekPlanets.csv` | Star Trek planets whose host star is real |
| `local-neighbors-tour.csv` | Every known star and brown dwarf system within 12 light-years, nearest first |
| `niven-tour.csv` | Worlds from Larry Niven's stories whose stars are real: Wunderland, Jinx, Plateau, Home, Down, Kzin and more |
| `yellow-dwarfs-tour.csv` | Sun-like G dwarfs |
| `orange-dwarfs-tour.csv` | K dwarfs |
| `red-dwarfs-tour.csv` | M dwarfs, from Proxima Centauri to TRAPPIST-1 |
| `white-a-stars-tour.csv` | White A-type main-sequence stars (Sirius, Vega, Altair…) |
| `blue-main-sequence-tour.csv` | O and B main-sequence stars |
| `blue-dwarfs-tour.csv` | Hot subdwarfs, the nearest real thing to the hypothetical blue dwarfs |
| `white-dwarfs-tour.csv` | White dwarfs Hipparcos measured |
| `red-giants-tour.csv` | K and M giants |
| `red-supergiants-tour.csv` | Betelgeuse, Antares, VY Canis Majoris and more |
| `blue-giants-tour.csv` | O and B giants and supergiants |
| `yellow-hypergiants-tour.csv` | Rho Cassiopeiae and the other yellow hypergiants |
| `carbon-stars-tour.csv` | Carbon stars such as La Superba |
| `wolf-rayet-tour.csv` | Wolf-Rayet stars (drawn from catalog colour; no Wolf-Rayet model) |
| `variable-stars-tour.csv` | Cepheids, Mira stars, eclipsing binaries, each pulsing or eclipsing on the simulated clock |
| `flare-stars-tour.csv` | Red dwarfs that flare: Proxima Centauri, UV Ceti, Wolf 359, AU Microscopii, TRAPPIST-1 and more |
| `binary-stars-tour.csv` | Worlds with two suns, including circumbinary Kepler-16, Kepler-47 and TOI-1338 |
| `trinary-stars-tour.csv` | Worlds with three suns: 40 Eridani, 36 Ophiuchi and GJ 667 (companions from `KnownMultiples`) |
| `exoplanet-hosts-tour.csv` | Famous exoplanet systems, each copying a real planet's orbit |
| `black-holes-tour.csv` | Stars that orbit a black hole |
| `pulsars-tour.csv` | The real pulsar planets (PSR B1257+12's three, the diamond planet, Methuselah…) and imaginary planets round the Crab, Vela and Geminga pulsars |
| `neutron-stars-tour.csv` | Neutron stars with a partner star (Vela X-1, Scorpius X-1, Hercules X-1, Gaia NS1…) and the lone RX J1856.5−3754 |
| `magnetars-tour.csv` | Twelve magnetars, the most magnetic objects known, with their slow beams turning at real speed |
| `strange-stars-tour.csv` | Tabby's Star, Przybylski's Star, Eta Carinae, V838 Monocerotis, R Coronae Borealis and other oddities (normal stars of their type, but Tabby's Star dips and R Coronae Borealis fades) |
| `supernova-candidates-tour.csv` | Stars that may explode: Betelgeuse, Antares, Rigel, Spica, Eta Carinae, and white dwarf pairs such as IK Pegasi and T Coronae Borealis |
| `runaway-stars-tour.csv` | Stars flung out of their birthplaces (Zeta Ophiuchi, AE Aurigae, Mu Columbae…), halo visitors and the hypervelocity star S5-HVS1 |
| `oldest-stars-tour.csv` | Ancient metal-poor stars: HD 140283 "Methuselah", SMSS J0313−6708, HE 1523−0901, Kepler-444… |
| `star-clusters-tour.csv` | From inside the Ursa Major group, the Hyades, the Pleiades, the Beehive, the Alpha Persei cluster and IC 2602 (only the cluster stars the catalog has), then three stops inside the globular cluster Omega Centauri, whose stars are made up from a model of the cluster |
| `nearby-galaxies-tour.csv` | Beyond the Milky Way: a view of the whole spiral from 100,000 light-years above it, then the Large and Small Magellanic Clouds, Andromeda and Triangulum, with made-up stars from a model of each galaxy |
| `weird-exoplanets-tour.csv` | Lava worlds, ultra-hot Jupiters, super-puffs and wild orbits (HD 80606 b, HD 20782 b), each copying the real planet's orbit |
| `brown-dwarfs-tour.csv` | Brown dwarfs, the failed stars: Luhman 16, WISE 0855−0714 (the coldest known), ε Indi B, Gliese 229 B, Teide 1 in the Pleiades and more |
| `long-eclipses-tour.csv` | Eclipsing pairs with long eclipses: Epsilon Aurigae, VV Cephei, Zeta Aurigae, 31 Cygni, Gamma Persei; the planet circles both stars in their orbit plane |
| `gas-giant-moons-tour.csv` | Imaginary moons of real giant planets, with the planet hanging in the sky |

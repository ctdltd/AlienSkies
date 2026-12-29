# Alien Skies

**The night sky as it would look from a planet orbiting another star.**

Alien Skies is a screen saver for Windows, macOS, Linux and Android, plus an Android live wallpaper, that puts you on the surface of a real exoplanet, such as TRAPPIST-1 e, Proxima Centauri b or any of the 6,000-plus others in the NASA Exoplanet Archive, and shows the stars as they would appear from there. Star positions and distances come from real catalogs (117,000 Hipparcos stars, with Gaia DR3 distances where Hipparcos has none). The sky is computed, not painted.

Move away from Earth and familiar constellations stretch and break apart. Our own Sun turns into an ordinary star in someone else's sky, labelled so you can find it. On a tidally locked world, the host star stays fixed overhead while the stars wheel past once per orbit.

> The idea dates from about 2006, when it was called "Alien Skies" and never got finished. The math was never the hard part. What was missing was a catalog with good distances for enough stars, and Gaia supplied that.

## Install

Download the installer for your computer from the [latest release](https://github.com/ctdltd/AlienSkies/releases/latest) and open it. Nothing else is needed: no .NET, no copying files around.

| Your computer | Download | Then |
|---|---|---|
| **Windows 10 or 11** | `AlienSkies-<version>-windows-setup.exe` | Run it. At the end, leave *Make Alien Skies my screen saver* ticked: Screen Saver Settings opens with Alien Skies selected. The Start menu gets *Alien Skies Settings* too. |
| **Mac** (macOS 13+, Apple silicon or Intel) | `AlienSkies-<version>-macOS.pkg` | Double-click and follow the installer. System Settings opens on Screen Saver: pick **Alien Skies**, and **Options…** to choose the planet. |
| **Ubuntu, Debian, Mint** | `AlienSkies-<version>-linux-amd64.deb` | Double-click it, or `sudo apt install ./AlienSkies-*.deb`. Start it from the app menu; see [Linux](#linux) for screen saver setups. |
| **Fedora, openSUSE** | `AlienSkies-<version>-linux-x86_64.rpm` | Double-click it, or `sudo dnf install ./AlienSkies-*.rpm`. |
| **Android** (phones, tablets, Android TV; 8.0+) | [Google Play](https://play.google.com/store/apps/details?id=com.certificationtoolanddie.alienskies) | Screen saver, live wallpaper and settings app. To sideload instead, every release has `AlienSkies-<version>.apk`; see [Android](#android) for TV and sideloading. |

**Windows first-run warning.** The Mac installer is signed and notarized by Apple, so it opens without warnings. The Windows installer is not yet signed with a code-signing certificate, so Windows may show *Windows protected your PC* the first time: click **More info**, then **Run anyway**.

**Prefer no installer?** The release also has the bare files: `AlienSkies-<version>.scr` (right-click > **Install**), `AlienSkies-<version>-macOS.zip` (`Alien Skies.saver`; double-click it) and `AlienSkies-<version>-linux-x64.tar.gz` (unpack and run `./install.sh`, no root needed).

**Uninstall.** Windows: *Settings > Apps > Alien Skies screen saver*. Mac: right-click Alien Skies in Screen Saver settings and choose *Delete*. Linux: `sudo apt remove alienskies` or `sudo dnf remove alienskies`.

**How the installers are made.** `.github/workflows/installers.yml` builds them on Windows, macOS and Linux runners, test-installs each one, and attaches them to the GitHub release when a `v<YYddd.hhmm>` tag is pushed (or when run by hand with *publish*). The scripts behind it work locally too: `installers/windows/build-installer.ps1` (Inno Setup 6), `installers/macos/build-pkg.sh` and `installers/linux/build-packages.sh --build`. The Mac package is signed with the Developer ID certificates and notarized when the signing secrets listed at the top of the workflow are set; Windows signing switches on the same way once a certificate is added.

What changed in each release is in the [Changelog](#changelog) at the bottom of this page.

---

## What you see

- **A real sky from another star.** Every catalog star is re-centred on the host star, with its direction and brightness recomputed for the new distance.
- **Our Sun, labelled.** Sol is marked with its distance, apparent magnitude and the constellation it sits in (from α Centauri, a 0.4 mag star in Cassiopeia). The info line tells you where to look for it, by azimuth and altitude, how it ranks among the night-sky stars there (or that it is too faint to see without a telescope), and how many years ago the light you're seeing left it. When it is out of view, an arrow at the screen edge shows which way to turn; when it is below the horizon, a dashed ring marks its place through the ground.
- **The Milky Way, from there.** The band of our galaxy, from any nearby star almost exactly as it looks from Earth; from distant systems it shifts by parallax. By default it is a soft, stepped tint that shows where the band lies and where it is brightest, which is cheap enough for phones. The detailed style adds the bulge's star clouds, the dark Great Rift and the Magellanic Clouds.
- **Sibling planets.** The other planets of the same system wander across the sky as bright points. In TRAPPIST-1 they pass close enough to show a disc a little over half the size of our Moon, with its phase.
- **Moons, and the view from a moon.** Make an imaginary planet a moon of any planet (*Moon of*, such as eps Eri b) and stand on it: the giant hangs huge and still in the sky, banded, waxing and waning as the moon goes round, and once every moon orbit it passes in front of the sun, the sky goes dark and sunlight rings its edge. From the planet itself its moons show as phased discs. The two candidate exomoons, Kepler-1625 b I and Kepler-1708 b I, are in the sky of their planets and in the Planet list to stand on. The [giant planet moons tour](tours/gas-giant-moons-tour.csv) visits a dozen giants.
- **Earth's constellations, distorted.** Optionally, the line figures of all 88 constellations are drawn so you can watch them warp with distance, each named in the middle of its figure (*Name the constellations*, on by default).
- **A living planet.** It orbits its star on its real (Keplerian) orbit and spins on its axis. Tidally locked worlds even show the small wobble (libration) caused by an eccentric orbit.
- **Labelled planets.** The planet lists note what makes each world interesting: *tidally locked*, *circumbinary*, *binary star*, *habitable zone*, *Earth-sized*, *gas giant* or *eccentric orbit*.
- **Imaginary planets.** Put a planet of your own around any catalog star, with its own orbit and spin; by default it lands where it gets the same starlight Earth does.
- **Two suns.** In a binary system the second star is a second sun that follows its real orbit: from a planet of α Cen A, Toliman swings from 36 AU out to 11 AU in 2035 over its 80-year orbit. Circumbinary worlds such as Kepler-16 b orbit both stars at once, see double sunsets every few weeks, and watch the suns eclipse each other.
- **Black holes.** Planets around the star of a black hole binary (Gaia BH1, BH2 and BH3, Cygnus X-1, V616 Mon and four more X-ray binaries) see the hole as a dark shadow that bends the light of everything behind it: stars stretch into arcs, the Milky Way and the constellation figures curve round it, and a star right behind it becomes an Einstein ring. X-ray binaries add a glowing accretion disk whose far side is lifted over and under the shadow. The planet orbits star and hole together, far enough out to be stable. From there the real ring is only seconds of arc across, so it is drawn enlarged (*Black hole ring size*, 8° by default; 0 = true size) and the info line says by how much. The [black hole tour](tours/black-holes-tour.csv) visits them all.
- **Pulsars and neutron stars.** The first planets ever found beyond the Sun circle a pulsar, PSR B1257+12, and their sun is a ball 24 km across: one blue-white point about as bright as our full Moon, in a sky that stays dark all day. Pulsar hosts (from the planet catalog or a tour list) are drawn that way, with their radio beams sweeping round as faint light, slowed down (*Pulsar beam turn*, one turn every 4 s by default; 0 = off); the star flashes when a beam points at you. Planets round X-ray binaries (Vela X-1, Scorpius X-1, Hercules X-1 and more) circle the star and its neutron star together, the neutron star a tiny hot point beside the sun, wrapped in a glowing accretion disk where the star feeds it. Three tours visit them: [pulsars](tours/pulsars-tour.csv), [neutron stars](tours/neutron-stars-tour.csv) and [magnetars](tours/magnetars-tour.csv), the slow-turning neutron stars with the strongest magnetic fields known.
- **Brown dwarfs.** Failed stars too small to burn hydrogen give nearly all their light in the infrared, so a planet warm enough for water hugs one a few thousandths of an AU out: the brown dwarf fills a big patch of its sky as a dim, deep red ball, and day is a red twilight. L dwarfs still glow orange-red, T dwarfs a dull dark red, and the coldest Y dwarfs (WISE 0855−0714, about 285 K) are an almost black disc. Brown dwarf hosts in the planet catalog (2M1207, microlensing finds) used to be drawn like the Sun; now they look like this. The [brown dwarf tour](tours/brown-dwarfs-tour.csv) visits Luhman 16, ε Indi B, Gliese 229 B, Teide 1 and more.
- **Inside a globular cluster.** Stand inside Omega Centauri, ten million stars in a ball 150 light-years across, 17,700 light-years away. From its core thousands of stars outshine Sirius and the whole sky glows as bright as a moonlit night, washing out the faint ones; from the edge the cluster is a great ball of stars filling half the sky. None of its stars are in any star catalog, so Alien Skies makes them up from a model of the cluster: the places are invented, but how many stars there are, how bright and what colour follow the real cluster (its size, its total light, and the giants, blue horizontal-branch stars and dwarfs of an old population). The [star clusters tour](tours/star-clusters-tour.csv) ends with three stops there.
- **Other galaxies.** Leave the Milky Way and look back at it: hang 100,000 light-years above its disc, or stand in the Magellanic Clouds with the whole spiral 30 degrees across in the sky, or in the Andromeda or Triangulum galaxy. Each galaxy has its real distance, size, brightness and tilt, a ring marks the Sun's place in the Milky Way, and tour flights cross the gap between them. The stars near you there are made up from a model (none are in any catalog Alien Skies uses), checked by making it reproduce the number of stars Earth sees. Visit with the [nearby galaxies tour](tours/nearby-galaxies-tour.csv).
- **Variable stars.** Stars that change brightness do so on screen, as suns and in the night sky. Algol is two suns, and the dim one crosses the bright one every 2.87 days; Mira swells and fades six magnitudes over 332 days and reddens as it fades; Cepheids and RR Lyrae pulse; Betelgeuse and Antares wander; Tabby's Star dips by up to a fifth without warning; R Coronae Borealis vanishes behind its own soot for months; and red dwarfs flare, Proxima Centauri's sun flashing white and lighting the sky. Seen from another system the timing shifts with light travel time, and eclipses show only from near the pair's orbit plane. Turn *Variable stars change* off for steady stars. The [flare stars tour](tours/flare-stars-tour.csv) visits the most active red dwarfs.
- **Day and night.** When the host star is up, the sky brightens. By default most stars and constellations stay visible over the daytime sky; turn *Stars in daylight* down to 0 for a realistic wash-out, or switch the atmosphere off for an airless world.
- **The ecliptic.** A faint dashed line marks the planet's orbital plane, where its sun and sibling planets travel, and the info overlay shows the local solar time where you stand.
- **Ground and horizon.** You're standing somewhere: pick your latitude, longitude and the direction you're facing.
- **Multi-monitor panorama.** Each extra screen continues the view to the right instead of repeating it.
- **Tour mode.** Visit a random planet and a random spot on its surface at a fixed interval. By default it flies there: the ground fades away, the view turns toward the destination star, and every star is re-projected from the moving viewpoint, so Earth's constellations stretch and reshape as you cross the gap before landing on the new world. The destination star is named above it whenever it is on screen. Set the tour interval to 0 to stay on each planet until its sky has turned once all the way round (one sidereal day at the current time speed, or one orbit for a tidally locked world, capped at an hour) before moving on.
- **A passing starship.** Every 10 to 20 minutes a small ship, the *Wayfarer*, cruises across the sky and jumps to warp.
- **Every platform.** The same sky, from one shared renderer, as a Windows `.scr`, a macOS `.saver`, a Linux XScreenSaver hack or full-screen program, an Android screen saver (while charging or docked) and an Android live wallpaper, where swiping between home-screen pages pans across the horizon.

## Status

Released and in active development.

- **Android** is on [Google Play](https://play.google.com/store/apps/details?id=com.certificationtoolanddie.alienskies), published in production since the first public release, 26331.0718 (27 November 2026). The newest release is at the top of the [Changelog](#changelog).
- **Windows, macOS and Linux** have one-click installers (Windows setup, a signed and notarized macOS package, and Debian/Ubuntu and Fedora/openSUSE packages) on the [GitHub releases](https://github.com/ctdltd/AlienSkies/releases) page. Every release builds and test-installs all of them in CI.

The astronomy core is unit-tested. All hosts draw with one shared SkiaSharp renderer, and `tools/AlienSkies.Preview` renders frames to PNG so drawing changes can be checked on any OS. Release builds include the full star, planet and constellation catalogs; a development build from a fresh clone falls back to a small embedded sample. See [Star and planet data](#star-and-planet-data) to rebuild the full catalogs.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build
- **Windows saver:** Windows 10 or 11, x64. A framework-dependent build needs the .NET 10 Desktop Runtime; a self-contained build needs nothing extra.
- **macOS:** to build, a Mac with the .NET 10 SDK and Xcode (or just its Command Line Tools); see [macOS](#macos). The screen saver runs on Apple silicon and Intel Macs.
- **Linux:** to build, the .NET 10 SDK plus clang and zlib headers (`sudo apt install clang zlib1g-dev`); see [Linux](#linux). It runs on x64 (or arm64, built on an arm64 machine) under X11 or XWayland, with no .NET runtime needed.
- **Android:** to build, the .NET `android` workload, a JDK (17 or later) and the Android SDK (see [Android](#android)); Android 8.0 (API 26) or later to run. The Android app builds on Windows, macOS or Linux.
- Optional, for the full catalogs: Python 3 (WSL works well) with `pyvo`

## Build, run and install

```powershell
git clone https://github.com/ctdltd/AlienSkies.git
cd AlienSkies

dotnet build          # whole solution, including Android (needs the android workload)
dotnet test

# Without the android workload, use the solution filter that leaves Android out
# (this is what CI builds), or build a single project:
dotnet build AlienSkies.CI.slnf
dotnet test AlienSkies.CI.slnf
dotnet build src/AlienSkies.Screensaver

# Try it in a normal, resizable window (Esc closes):
dotnet run --project src/AlienSkies.Screensaver -- /w

# Open the settings dialog:
dotnet run --project src/AlienSkies.Screensaver -- /c
```

Render a single frame to a PNG, on any OS (handy for checking drawing changes without a screen saver):

```bash
dotnet run --project tools/AlienSkies.Preview -- --planet "TRAPPIST-1 e" --lat 30 --az 180 --out sky.png
```

Use `--star "Tau Ceti"` (and optionally `--name "My world"`) instead of `--planet` to stand on an imaginary planet around any catalog star. Other options are `--lon`, `--days`, `--alt`, `--fov`, `--width`, `--height` and `--density`.

Add `--tour-list planets.csv` to load a tour list: it starts on the list's first planet (or the `--planet` you name from it, so `--to` can fly between them) and prints any rows it had to skip.

Add `--to "Proxima Cen b"` to render a tour flight from the planet to another one: `--progress 0.5` gives one frame (0 is lift-off, 1 is landing), and `--frames 12` writes a sequence `sky-00.png`, `sky-01.png`, and so on. `--warp false` turns off the near-light-speed look.

Build the screen saver file:

```powershell
./publish.ps1                 # small; needs the .NET 10 Desktop Runtime
./publish.ps1 -SelfContained  # larger; runs on any Windows x64 machine
./publish.ps1 -SelfContained -Stamp 26331.0718  # pin the release number (default: build time)
```

This produces `artifacts\AlienSkies.scr`. `installers\windows\build-installer.ps1 -Stamp 26331.0718` goes on to wrap the self-contained build in the setup program (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php): `winget install JRSoftware.InnoSetup`). Right-click it and choose **Install**, or copy it to `C:\Windows\System32` (needs admin) so it appears in **Settings → Personalization → Lock screen → Screen saver**.

### Android

**One-time setup.** Install the workload, then the JDK and Android SDK. Visual Studio's ".NET Multi-platform App UI" workload installs all three; from the command line:

```powershell
dotnet workload install android

# Downloads the Android SDK and platform tools (adb) into the folder you name.
# Point JavaSdkDirectory at an installed JDK 17+, e.g. Microsoft Build of OpenJDK.
dotnet build src/AlienSkies.Android -t:InstallAndroidDependencies `
  -p:AndroidSdkDirectory="$HOME/android-sdk" -p:JavaSdkDirectory="<path to JDK>" `
  -p:AcceptAndroidSDKLicenses=True
```

If the SDK or JDK isn't in a default location, pass the same `-p:AndroidSdkDirectory=...` and `-p:JavaSdkDirectory=...` to the build and publish commands below, or set the `ANDROID_HOME` and `JAVA_HOME` environment variables.

**Build the APK.**

```powershell
dotnet publish src/AlienSkies.Android -c Release
```

This writes two packages to `src/AlienSkies.Android/bin/Release/net10.0-android/publish/`:

- `com.certificationtoolanddie.alienskies-Signed.apk`, for installing directly (sideloading)
- `com.certificationtoolanddie.alienskies-Signed.aab`, the bundle format Google Play wants

**Install it.** Either way works:

- **With adb (USB or Wi-Fi debugging).** Turn on Developer options on the device (tap **Build number** seven times in Settings → About phone), enable **USB debugging**, connect it, and run:

  ```powershell
  adb devices    # the device should be listed as "device", not "unauthorized"
  adb install -r src/AlienSkies.Android/bin/Release/net10.0-android/publish/com.certificationtoolanddie.alienskies-Signed.apk
  ```

  `-r` replaces an installed copy and keeps its settings. `adb` lives in `platform-tools` inside the Android SDK folder. For Android TV, use `adb connect <tv-ip-address>` first.
- **Without adb.** Copy the `.apk` to the device (USB, cloud drive, email), open it in a file manager, and allow that app to **install unknown apps** when Android asks.

To remove it: `adb uninstall com.certificationtoolanddie.alienskies`, or uninstall it from the device's app settings.

**Use it.** The app opens to its settings screen, which has **Preview**, **Screen saver settings**, **Set as live wallpaper** and **Turn off live wallpaper** buttons.

- **Screen saver:** Settings → Display → Screen saver → Alien Skies. It runs while the device is charging or docked; a touch dismisses it.
- **Live wallpaper:** use the button in the app, or pick Alien Skies in the system wallpaper picker. Swiping between home-screen pages pans the view; the info text is hidden so it doesn't clutter the home screen. **Turn off live wallpaper** offers the live wallpaper you had before, or the wallpaper picker and the phone's default. Android doesn't let apps save a picture wallpaper, so a picture has to be chosen again. Android 13 also hides the previous live wallpaper from apps.
- **Android TV:** works as a normal screen saver. Google TV devices hide third-party screen savers from their settings, but you can still select it with adb:

  ```bash
  adb shell settings put secure screensaver_components com.certificationtoolanddie.alienskies/com.certificationtoolanddie.alienskies.AlienSkiesDream
  ```

**Release numbers.** Release builds are numbered `YYddd.hhmm` from the local build time: the two-digit year, the day of the year, then the hour and minute (5:10 AM on 27 November 2026 is `26331.0510`). On Android that is the version name; the version code Google Play compares is the same digits without the dot (`263310510`). Pass `-p:AlienSkiesStamp=26331.0510` to pin the number, for example to give the Windows, Android and macOS builds of one release the same number. On macOS, set `ALIENSKIES_STAMP` for `build-saver.sh`.

A plain release build is signed with the SDK's debug key, which is fine for sideloading. An APK built on a different machine has a different key, so Android refuses to install it over the old one; uninstall first. Google Play builds are signed with the project's upload key (`-p:AndroidKeyStore=true` and the related `AndroidSigning*` MSBuild properties), so the Play version and a sideloaded APK can't be installed over each other either.

### macOS

The macOS version is a real screen saver bundle, `Alien Skies.saver`, that appears in System Settings > Screen Saver next to Apple's own. It must be built on a Mac:

```bash
src/AlienSkies.Mac/build-saver.sh --install       # build, then copy to ~/Library/Screen Savers
src/AlienSkies.Mac/build-saver.sh --data data-out # also bundle the full catalogs
```

The result is `artifacts/mac/Alien Skies.saver` (and a zip of it), one universal bundle for Apple silicon and Intel. Double-clicking the `.saver` also offers to install it. CI builds the same bundle on a macOS runner, and you can download it from the run's `AlienSkies-macOS` artifact. For a double-click installer that puts it in `/Library/Screen Savers` for every user, run `installers/macos/build-pkg.sh` (see [Install](#install)).

**How it's built.** Apple loads screen savers as Objective-C plug-ins into its own process, so the bundle has two parts. `Saver/AlienSkiesView.m` is a small `ScreenSaverView`. The shared C# scene, settings and SkiaSharp renderer are compiled ahead of time with NativeAOT into `AlienSkiesCore.dylib`, which needs no .NET runtime on the user's Mac. Each frame the view asks the library to draw into a pixel buffer and puts it on screen. The Options button shows a sheet generated from the same settings model as the Windows dialog and the Android screen, so a new setting appears on all three without Mac-specific work. Imaginary planets are edited in the settings file for now (the sheet has an Open Settings File button).

**Settings and catalogs.** Since macOS 14, screen savers run sandboxed inside Apple's `legacyScreenSaver` process, so `settings.json` lives in that process's container, in `~/Library/Containers/com.apple.ScreenSaver.Engine.legacyScreenSaver/Data/Library/Application Support/AlienSkies/`. Full catalogs go in a `data` folder next to it, or are bundled with `--data`.

**Signing and sharing.** Without a certificate the script ad-hoc signs the bundle. That works on the Mac that built it. Copies downloaded on another Mac, including the CI artifact, are blocked by Gatekeeper until you allow them in System Settings > Privacy & Security, or remove the quarantine flag with `xattr -dr com.apple.quarantine "Alien Skies.saver"`. To share it properly, sign with a Developer ID Application certificate (Apple Developer Program, $99 a year) and notarize it:

```bash
xcrun notarytool store-credentials alienskies   # once: Apple ID, team ID, app-specific password
SIGN_IDENTITY="Developer ID Application: Certification Tool and Die Ltd. Co. (R52KC98Z55)" \
NOTARY_PROFILE=alienskies src/AlienSkies.Mac/build-saver.sh
```

Screen savers can't be sold through the Mac App Store, so a notarized download is the usual way to distribute one. Releases do exactly that: the Installers workflow signs the saver and the `.pkg` with the company's Developer ID Application and Installer certificates (team R52KC98Z55) and notarizes the package.

### Linux

The Linux version is a single program, `alienskies`, compiled ahead of time (NativeAOT) so it needs no .NET runtime. It draws the shared SkiaSharp sky into an X11 window, which makes it work in two ways:

- **As an XScreenSaver hack.** XScreenSaver hands it a window (`$XSCREENSAVER_WINDOW`) on each monitor, and `xscreensaver-settings` shows a settings panel for it.
- **As a full-screen program** (`alienskies -fullscreen`) that covers every monitor and quits on any key, click or mouse move. Start it from any idle tool, or from the app menu, where the installer adds an Alien Skies entry.

Build and package it on Linux:

```bash
src/AlienSkies.Linux/build-linux.sh            # artifacts/linux/AlienSkies-<version>-linux-x64.tar.gz
src/AlienSkies.Linux/build-linux.sh --smoke    # also draws test frames under Xvfb in every mode
```

CI builds the same package and you can download it from the run's `AlienSkies-linux-x64` artifact. Releases also have `.deb` and `.rpm` packages (`installers/linux/build-packages.sh --build`), which install to `/usr` and add the program to XScreenSaver's hack folder. To install the tarball without root, unpack it and run the installer:

```bash
tar xzf AlienSkies-*-linux-x64.tar.gz && cd AlienSkies-linux-x64
./install.sh                 # for you: ~/.local/bin/alienskies, menu entry, ~/.xscreensaver entry
sudo ./install.sh --system   # for everyone, plus XScreenSaver's hack folder and settings panel
./install.sh --uninstall     # remove it again (add --system for a system install)
```

**Which desktop?** Linux has no single screen saver system, so it depends on what you run:

| Desktop | How to use Alien Skies |
|---|---|
| XScreenSaver (Xfce, MATE, LXDE, i3 and other X11 setups) | Pick *Alien Skies* in `xscreensaver-settings`. XScreenSaver also handles locking. |
| Any X11 session with an idle tool | `xss-lock -- alienskies -fullscreen` (after `xset s 600`), or `xidlehook --timer 600 'alienskies -fullscreen' ''` |
| Sway, Hyprland and other wlroots compositors (Wayland) | `swayidle -w timeout 600 'alienskies -fullscreen'` (runs through XWayland) |
| GNOME and KDE Plasma | No third-party screen savers: both replaced them with screen blanking and their own lock screens, on X11 and Wayland alike. Run it from the app menu, or bind `alienskies -fullscreen` to a keyboard shortcut. |

On Wayland it always runs through XWayland, which every major desktop includes. Alien Skies never locks the screen itself; leave locking to XScreenSaver or your desktop's locker.

**Settings.** `~/.config/AlienSkies/settings.json` holds the same settings as on the other platforms. `alienskies -settings` creates it and opens it in your editor, `alienskies -list-settings` prints every setting with its current value and help, and `alienskies -list-planets` lists the planet names. The XScreenSaver panel has the most common options (tour, field of view, time speed, constellations and so on); anything left at its default there comes from the settings file. Full catalogs are built into the program; your own go in `~/.config/AlienSkies/data`.

**Multiple monitors.** With *Pan across monitors* on, each monitor shows the next slice of the horizon, left to right. Under XScreenSaver each monitor runs its own copy, and they share a random seed so tours visit the same planets, but a starship flying off one screen won't reappear on the next. `-fullscreen` runs all monitors from one copy.

### Command-line options (Linux)

| Option | Meaning |
|---|---|
| (none) | Run in a normal window; any key or the close button quits |
| `-fullscreen` | Full screen on every monitor; any key, click or mouse move quits |
| `-root` | Draw on the root window (XScreenSaver's `$XSCREENSAVER_WINDOW` takes priority) |
| `-window-id ID` | Draw into an existing X window |
| `-settings`, `-list-settings`, `-list-planets` | Open the settings file, print every setting, print every planet name |
| `-set KEY=VALUE` | Override a setting for this run, e.g. `-set TourMode=true -set FieldOfViewDeg=120` |
| `-planet NAME`, `-tour`, `-no-tour` | Shortcuts for the most common overrides |
| `-frame-rate N`, `-density X` | Frames per second (default 30); drawing scale (default `Xft.dpi` / 96) |
| `-exit-after S`, `-snapshot FILE.png` | Testing: quit after S seconds; save the last frame |

### Command-line switches (Windows)

| Switch | Meaning |
|---|---|
| `/s` | Run full screen (what Windows uses when the saver starts) |
| `/p <hwnd>` | Draw inside the small preview monitor in Screen Saver Settings |
| `/c` | Show the settings dialog (also the default with no arguments) |
| `/w` | Development: run in a normal window |

## How it works

1. **Load the catalog once.** Each star's right ascension, declination and parallax become a 3-D position in parsecs, centred on the Sun. Its apparent magnitude and distance give its true (absolute) brightness.
2. **Move the viewpoint once per planet.** Subtract the host star's position from every star. The result gives the new direction, and the new distance gives the new apparent brightness:

   `m_new = M + 5·log10(d_new) − 5`

   Stars too faint to see are dropped, and our Sun is added as a star at the origin.
3. **Every frame,** work out where the observer's horizon is from the planet's orbit, spin, latitude and longitude, then project the stars onto the screen.

A planet's orbit is a few AU across, which is tiny next to the parsecs between stars. So the stars' directions only need computing once per planet, and each frame is just one cheap pass over the visible stars. All vectors share the same ICRS-aligned axes throughout. The details are in [`docs/DESIGN.md`](docs/DESIGN.md).

## Configuration

Settings live in `%APPDATA%\AlienSkies\settings.json` on Windows, `~/.config/AlienSkies/settings.json` on Linux, the screen saver's container on macOS (see [macOS](#macos)) and the app's private storage on Android. They are edited through the Windows settings dialog, the Android settings screen, the macOS options sheet or the Linux settings file and XScreenSaver panel. All of these are generated from the same settings class, so they always offer the same options.

| Group | Setting | Notes |
|---|---|---|
| **Planet** | Planet | Drop-down of your imaginary planets, then every planet in the exoplanet catalog, each with labels such as *tidally locked* or *habitable zone* |
| | Imaginary planets | Your own planets around any catalog star, each with its own orbit and spin; see below |
| | Use catalog orbit | Off = use the overrides below (catalog planets only) |
| | Orbital radius (AU), orbital period (days) | Period 0 = derive it from the radius and the star's mass (Kepler's third law) |
| | Eccentricity, inclination, ascending node | Catalog conventions; see below |
| **Spin** | Rotation | Auto (locks orbits closer than 0.1 AU), Tidally locked, or Free |
| | Rotation period (hours) | Day length for free-rotating planets; negative = retrograde |
| | Axial tilt, tilt direction | Sets which stars never set, and gives the planet seasons |
| **Observer** | Latitude, longitude | On a locked world: 0° = star overhead, 90°/270° = endless sunset, 180° = endless night |
| **View** | Look azimuth, altitude, field of view | Which way you're facing |
| | Pan across monitors | Continuous panorama on multiple screens |
| | Limiting magnitude, star size | 6.5 ≈ a dark sky to the naked eye |
| | Star colour boost | 1 = true black-body colours (subtle), 1.5 by default, up to 3 for a long-exposure look |
| | Atmosphere / daylight, ground | |
| | Stars in daylight | 0.8 by default: most stars stay visible over the daytime sky; 0 = realistic wash-out, 1 = all of them |
| | Daylight brightness | How bright a sunlit sky gets: 0.7 by default, 1 = full blue daytime sky |
| | Dim daylight at night, night-time daylight brightness | During your own night (about 9 PM to 7 AM by the device clock) the planet's daylight drops to 0.35 of that, so it doesn't light up a dark room |
| | Milky Way, Milky Way brightness | 1 = a dark country sky, up to 3 for a long-exposure look |
| | Milky Way style | Soft tint (default, fast) or detailed (dust lanes and star clouds; several times the drawing cost) |
| | Orbital plane (ecliptic) | A faint dashed line along the planet's orbit, where its sun and sibling planets travel |
| | Sibling planets | The system's other planets as wandering points |
| | Moons | The moons of the planet you stand on, with their phases (from a moon, its planet always shows) |
| | Black hole ring size | Around a black hole, how wide its Einstein ring is drawn: 8° by default; 0 = true size (seconds of arc, invisible) |
| | Pulsar beam turn | Seconds per turn of a pulsar's (invisible) beams, drawn as faint light: 4 by default, or the real spin if slower; 0 = don't draw them |
| | Variable stars change | Eclipses, pulses, dips and flares, on the simulated clock (on by default); off = every star steady at its catalog brightness |
| | Earth's constellations, constellation names, star labels, mark our Sun, info overlay | The overlay includes the latitude and longitude you are viewing from and the local solar time there |
| | Drift info overlay | Slowly moves the overlay along the bottom of the screen to prevent burn-in (on by default) |
| **Time** | Time scale, start time | 600× = one Earth day every 2.4 minutes |
| **Tour** | Tour mode, interval | Random planet (or the next in your tour list), at a new random latitude and longitude on every visit (*Random spot on each planet*, on by default; off = your Observer latitude and longitude); interval 0 stays until the sky has turned once |
| | Include imaginary planets | Lets the tour visit your imaginary planets too |
| | Tour list file | A CSV list of imaginary planets to visit in order instead, looping; see [Tour lists](#tour-lists) |
| | Fly between stars, flight length | Fly to each new planet (30 s by default) instead of cutting to it |
| | Near-light-speed look | While flying, stars crowd ahead and turn blue in front, red behind |
| **Extras** | Passing starship | Every 10 to 20 minutes a small ship cruises across the sky and jumps to warp |

### Imaginary planets

Add as many made-up planets as you like under **Imaginary planets** (the **…** button on Windows, **Add an imaginary planet** on Android). Each one names a host star (any named catalog star; on Windows you can also type `HIP 12345` for an unnamed one) and has its own orbit and spin. It then shows up at the top of the **Planet** list, and tour mode visits it too unless you turn off **Include imaginary planets**.

Leave the orbital radius and period at 0 and they're worked out from the star: its luminosity, mass and radius are estimated from its brightness and colour, the planet is placed where it gets the same starlight Earth gets from the Sun, and the period follows from Kepler's third law. Around a red dwarf like Proxima that's about 0.04 AU and 8 days, close enough that **Auto** rotation locks it; around Tau Ceti it's 0.69 AU and 228 days. New planets start with Earth's 23.44° axial tilt and a 24-hour day. The estimates assume a main-sequence star, so a giant's mass comes out too high.

### Tour lists

To tour a set of worlds of your own, write them in a CSV file and choose it as **Tour list file** (the drop-down's **Browse for a file…** on Windows, **Choose file** on Android; on macOS and Linux type the path, or set `TourListFile` in settings.json). On Windows and Android you can also pick one of the ready-made tours in [tours](tours) straight from GitHub: open the drop-down on Windows, or press **Get from GitHub** on Android, and the tour is downloaded and kept. With tour mode on, the saver starts at the first planet and visits them in file order, looping back to the top. A header row and a star per line are enough:

```csv
star,planet
Tau Ceti,Tau Ceti f
Epsilon Eridani,Aegir
HIP 8102,Ceti Prime
```

Optional columns set the orbit and spin, and can even invent a star that isn't in the catalog. [docs/TOUR-LIST.md](docs/TOUR-LIST.md) lists them all.

### Two conventions worth knowing

- **Inclination is measured from Earth.** Catalog inclinations describe how an orbit is tilted *as seen from Earth*: 0° is face-on to us and 90° is edge-on. Most planets with a known inclination were found because they pass in front of their star (transit), so they're close to 90°. That means **our Sun lies near their ecliptic**, so it travels through their zodiac. At 0°, it would sit near their celestial pole instead.
- **Radius and period are linked.** For a given star mass, Kepler's third law ties orbital radius and period together. Setting the period to 0 lets the program work it out, so the two never contradict each other.

## Star and planet data

The executable embeds a small development sample: about 35 bright stars, 4 planets, and the Orion and Big Dipper figures. Build the full catalogs from WSL:

```bash
tools/build_catalog.sh                  # Hipparcos (~118,000 stars) + all known exoplanets
tools/build_catalog.sh --gaia-limit 10  # also add Gaia DR3 stars down to magnitude G = 10
cp data-out/*.csv "/mnt/c/Users/$USER/AppData/Roaming/AlienSkies/data/"
```

The Windows saver looks for each file in `%APPDATA%\AlienSkies\data`, then in a `data` folder next to the executable, then in the full catalogs embedded at build time from `src/AlienSkies.Android/Assets/data/` (the same files the APK bundles), and finally falls back to the embedded sample. The **Open data folder** link in the settings dialog takes you straight there.

For Android, copy the CSVs into `src/AlienSkies.Android/Assets/data/` before building, and they're bundled into the APK. The app looks in its private storage first, then in those bundled assets, and finally falls back to the embedded sample. The full Hipparcos catalog adds a few megabytes to the APK.

| File | Columns | Source |
|---|---|---|
| `stars.csv` | `hip, name, ra_deg, dec_deg, plx_mas, vmag, bv` | Hipparcos (I/239 photometry, I/311 parallaxes); optionally Gaia DR3 |
| `exoplanets.csv` | `pl_name, hostname, ra, dec, sy_dist, sy_vmag, st_rad, st_mass, pl_orbsmax, pl_orbper, pl_orbincl, pl_orbeccen` | NASA Exoplanet Archive, Planetary Systems Composite Parameters |
| `constellations.csv` | `constellation, from_id, to_id` | Stellarium's modern sky culture (all 88 IAU figures), via `tools/build_constellations.py`; ids match `stars.csv` |

## Project layout

```
src/AlienSkies.Core/          UI-free astronomy: coordinates, catalogs, orbit and spin, sky re-projection
src/AlienSkies.Rendering/     Shared scene, settings and SkiaSharp renderer used by every host
src/AlienSkies.Screensaver/   Windows host: switch handling, settings dialog, multi-monitor panorama
src/AlienSkies.Mac/           macOS host: Objective-C ScreenSaverView + NativeAOT library, build-saver.sh
src/AlienSkies.Linux/         Linux host: X11 program for XScreenSaver or full screen, build-linux.sh, installer
src/AlienSkies.Android/       Android host: screen saver, live wallpaper (with a small Java shim), settings app
tests/AlienSkies.Core.Tests/  xUnit tests: Sol seen from α Centauri, tidal locking, Kepler, reference frames
tools/AlienSkies.Preview/     Renders single frames to PNG on any OS
tools/                        Catalog builder (Python, with a WSL wrapper script)
docs/DESIGN.md                The math, conventions, known simplifications and roadmap
docs/HANDOFF.md               Release routine, which machine does what, current status and open items
publish.ps1                   Builds AlienSkies.scr
tools/update_changelog.py     Adds a release to the changelog below (run by the Changelog workflow)
```

## Roadmap

Highlights, with the full list in [`docs/DESIGN.md`](docs/DESIGN.md):

- Procedurally drawn *local* constellations, linking each system's own brightest stars
- Atmospheric dimming near the horizon, and sky colour from the host star's temperature
- Proper motion: the sky from there, thousands of years ago or ahead
- GPU rendering

## Acknowledgements

This project uses data from:

- **The NASA Exoplanet Archive**, which is operated by the California Institute of Technology, under contract with the National Aeronautics and Space Administration under the Exoplanet Exploration Program.
- **The ESA Hipparcos mission** (ESA 1997, *The Hipparcos and Tycho Catalogues*, ESA SP-1200), with parallaxes from the new reduction by van Leeuwen (2007, *A&A* 474, 653).
- **The ESA mission Gaia** (https://www.cosmos.esa.int/gaia), processed by the Gaia Data Processing and Analysis Consortium (DPAC, https://www.cosmos.esa.int/web/gaia/dpac/consortium). Funding for the DPAC has been provided by national institutions, in particular the institutions participating in the Gaia Multilateral Agreement.
- **The VizieR catalogue access tool**, CDS, Strasbourg, France.
- **Stellarium** (https://stellarium.org): constellation figures from its *modern* sky culture, © the Stellarium team, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). The derived `constellations.csv` is shared under the same license.
- **The HYG database** v4.0 (https://github.com/astronexus/HYG-Database), [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/): positions and magnitudes for the constellation stars added to the bundled sample `stars.csv`.

## License

Copyright © 2026 Certification Tool and Die Ltd. Co.

Alien Skies is free software: you can redistribute it and/or modify it under the terms of the [GNU General Public License](LICENSE) as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. It is distributed in the hope that it will be useful, but **without any warranty**; see the license for details.

The bundled star, planet and constellation data keep their own terms, and the app's libraries have their own licenses: see [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md). Each app shows the copyright, license and credits in its settings screen (**About** in the Windows settings dialog, the foot of the Android settings page and the macOS options sheet).

## Releasing

Releases are numbered `YYddd.hhmm` (see [Release numbers](#android)). To cut one, build Android with `-p:AlienSkiesStamp=<number>`, then push a `v<number>` tag at the commit the build came from. The [Installers workflow](.github/workflows/installers.yml) builds the Windows, macOS and Linux installers with the same number, test-installs them, and attaches them to the GitHub release for that tag (creating it, with install instructions, if it doesn't exist), along with the bare `.scr`, `.saver` zip and Linux tarball for manual installs. Every release also carries the sideloadable Android APK, `AlienSkies-<number>.apk`, signed with the upload key and built with the same number; it is built on the release PC and uploaded with `gh release upload v<number> AlienSkies-<number>.apk`. A `release/<number>` branch works for the changelog too. The [Changelog workflow](.github/workflows/changelog.yml) then adds an entry for that number to the changelog below, listing every pull request merged (and any direct commit) since the previous release, and commits it to `main`. If `main` refuses the push, it opens a pull request instead. It can also be run by hand from the Actions tab, or locally:

```bash
python tools/update_changelog.py --version 26334.0915 --ref origin/release/26334.0915 --dry-run   # preview
python tools/update_changelog.py --version 26334.0915 --ref origin/release/26334.0915             # write README.md
```

Each entry carries a hidden `<!-- release: … ref: … -->` marker naming its commit; the next release's entry starts from there. Running it again for a listed release does nothing, so it's safe to push both the branch and the tag.

## Changelog

Reverse chronological: the newest release is at the top, and within each release the most recent change comes first. Versions are `YYddd.hhmm` release numbers; the date is the build date.

<!-- changelog:entries -->

<!-- release: 26362.2205 ref: ff6232019e51210d7577d6f4a34279b070ff887f -->
### 26362.2205 (28 Dec 2026)

- Random spot at every tour stop, and show where the view is from ([#55](https://github.com/ctdltd/AlienSkies/pull/55))
- Handoff: release 26362.1004 ([#53](https://github.com/ctdltd/AlienSkies/pull/53))
- Draw small suns at their true size ([#54](https://github.com/ctdltd/AlienSkies/pull/54))

<!-- release: 26362.1004 ref: 65b7b3a0148014edf608eac0fb7904f707c0337b -->
### 26362.1004 (28 Dec 2026)

- Play listing art from Preview; fix renderer crash on tiny canvases ([#52](https://github.com/ctdltd/AlienSkies/pull/52))
- Add skies in other galaxies and a nearby galaxies tour ([#49](https://github.com/ctdltd/AlienSkies/pull/49))
- Add the product web page embed and its images ([#18](https://github.com/ctdltd/AlienSkies/pull/18))
- Handoff: release 26359.1706 ([#51](https://github.com/ctdltd/AlienSkies/pull/51))

<!-- release: 26359.1706 ref: e6d7c986bf5187794652f80eadfd28cf0a71ef05 -->
### 26359.1706 (25 Dec 2026)

- Add a Turn off live wallpaper button on Android ([#50](https://github.com/ctdltd/AlienSkies/pull/50))
- Add local neighbors and Larry Niven tours ([#48](https://github.com/ctdltd/AlienSkies/pull/48))
- Handoff: release 26353.2022 ([#47](https://github.com/ctdltd/AlienSkies/pull/47))

<!-- release: 26353.2022 ref: 46a4819d424dd818fe4ca4cb000b39e8d908d638 -->
### 26353.2022 (19 Dec 2026)

- Merge pull request #45: release integration (PRs 37 to 44)
- Handoff: v26351.0831 has all eight assets ([#36](https://github.com/ctdltd/AlienSkies/pull/36))
- Handoff: release 26351.0831 ([#35](https://github.com/ctdltd/AlienSkies/pull/35))

<!-- release: 26351.0831 ref: 9edaebff7d116253d66b99141e3ffdffc0ad8371 -->
### 26351.0831 (17 Dec 2026)

- Tour interval 0: stay until the sky has turned once ([#32](https://github.com/ctdltd/AlienSkies/pull/32))
- Show black holes: lensing, shadow and accretion disks ([#34](https://github.com/ctdltd/AlienSkies/pull/34))
- Show third suns in real triple-star systems ([#33](https://github.com/ctdltd/AlienSkies/pull/33))
- Add 17 sample tour lists by star type ([#31](https://github.com/ctdltd/AlienSkies/pull/31))
- Read tour list lines that a spreadsheet wrapped in quotes ([#30](https://github.com/ctdltd/AlienSkies/pull/30))
- Add sample tour list files
- Handoff notes: release 26347.2006 ([#29](https://github.com/ctdltd/AlienSkies/pull/29))

<!-- release: 26347.2006 ref: 655e70093d160d25ce49579ef4a483f26033cb98 -->
### 26347.2006 (13 Dec 2026)

- Merge pull request #28: Tour a list of imaginary planets from a CSV file

<!-- release: 26339.0816 ref: 0c5a562dda04f5798f7334c3d4ed8cf39efe1a02 -->
### 26339.0816 (5 Dec 2026)

- Name the constellations when their figures are shown ([#26](https://github.com/ctdltd/AlienSkies/pull/26))
- Settings: Reset to defaults, one test window, dimmer daylight at night ([#25](https://github.com/ctdltd/AlienSkies/pull/25))

<!-- release: 26334.0810 ref: bc9a53f769baa83476e53e6de24522a8f0e1b48f -->
### 26334.0810 (30 Nov 2026)

- One-click installers for Windows, macOS and Linux ([#23](https://github.com/ctdltd/AlienSkies/pull/23))
- README: current features and status, changelog, automatic entries per release ([#22](https://github.com/ctdltd/AlienSkies/pull/22))

<!-- release: 26334.0730 ref: 4785ba8a606598f1df3e259591647fe9839fc37f -->
### 26334.0730 (30 Nov 2026)

- Settings: every drop-down shows its current choice ([#24](https://github.com/ctdltd/AlienSkies/pull/24))

<!-- release: 26333.2027 ref: 9c4bacd21e6330ebddeec3929d08c591bfe9a882 -->
### 26333.2027 (29 Nov 2026)

Google Play.

- Linux screen saver: an XScreenSaver hack with its own settings panel, and a full-screen X11 program for any idle tool or Wayland compositor (through XWayland), with an installer ([#21](https://github.com/ctdltd/AlienSkies/pull/21))
- Tour flights name the destination star above it whenever it is on screen ([#20](https://github.com/ctdltd/AlienSkies/pull/20))

<!-- release: 26333.1100 ref: 0b87c382b428be19ddd08e8dc4a2363883428c69 -->
### 26333.1100 (29 Nov 2026)

Google Play.

- Planet lists show labels after each name: tidally locked, circumbinary, binary star, habitable zone (from the host's mass, with optimistic limits), Earth-sized, gas giant and eccentric orbit ([#19](https://github.com/ctdltd/AlienSkies/pull/19))
- Settings show the chosen planet in its list, and the Android settings screen stays clear of the system bars ([#19](https://github.com/ctdltd/AlienSkies/pull/19))
- Licensed under GPL-3.0-or-later; every app's About screen shows the copyright, license and data credits, with `THIRD-PARTY-NOTICES.md` in the repository ([#17](https://github.com/ctdltd/AlienSkies/pull/17))

<!-- release: 26331.0830 ref: 77acf5fc4fe567534cea3147f3f6743f3e9a2ded -->
### 26331.0830 (27 Nov 2026)

[GitHub release](https://github.com/ctdltd/AlienSkies/releases/tag/v26331.0830): Windows screen saver and Android APK.

- A passing starship, the *Wayfarer*, every 10 to 20 minutes ([#16](https://github.com/ctdltd/AlienSkies/pull/16))
- Windows: OK and Cancel close the settings window ([#15](https://github.com/ctdltd/AlienSkies/pull/15))
- The info overlay slowly drifts along the bottom of the screen to prevent burn-in ([#15](https://github.com/ctdltd/AlienSkies/pull/15))
- Local solar time on the planet in the info overlay, or day side and night side on a tidally locked world ([#15](https://github.com/ctdltd/AlienSkies/pull/15))
- Ecliptic: a faint dashed line along the planet's orbital plane ([#15](https://github.com/ctdltd/AlienSkies/pull/15))
- Stars in daylight: stars and constellations stay visible over the daytime sky (0.8 by default; 0 = realistic wash-out) ([#15](https://github.com/ctdltd/AlienSkies/pull/15))

<!-- release: 26331.0718 ref: 97eac96b39972c965dce403ebf7b03505cca4f91 -->
### 26331.0718 (27 Nov 2026)

First public release: [GitHub release](https://github.com/ctdltd/AlienSkies/releases/tag/v26331.0718) (Windows screen saver and Android APK) and Google Play.

- Full catalogs bundled in every build, Google Play store assets ([#14](https://github.com/ctdltd/AlienSkies/pull/14))
- A cheaper soft-tint Milky Way by default, and `YYddd.hhmm` release numbers ([#13](https://github.com/ctdltd/AlienSkies/pull/13))
- Black-body star colours with a colour-boost setting, catalog colours for archive hosts, Gaia duplicates of Hipparcos stars removed ([#12](https://github.com/ctdltd/AlienSkies/pull/12))
- The Milky Way band, sibling planets, and an arrow toward our Sun when it is off screen ([#11](https://github.com/ctdltd/AlienSkies/pull/11))
- Binary suns move on their real orbits; circumbinary planets such as Kepler-16 b get two suns, double sunsets and eclipses ([#10](https://github.com/ctdltd/AlienSkies/pull/10))
- Tour mode flies between star systems, re-projecting every star from the moving viewpoint ([#9](https://github.com/ctdltd/AlienSkies/pull/9))
- macOS screen saver (`.saver`), built from the shared renderer with NativeAOT ([#8](https://github.com/ctdltd/AlienSkies/pull/8))
- Catalog build fixes: keep α Cen A and B together, keep the default planet ([#7](https://github.com/ctdltd/AlienSkies/pull/7))
- Imaginary planets: your own planets around any catalog star, each with its own orbit and spin, visited by tour mode ([#6](https://github.com/ctdltd/AlienSkies/pull/6))
- All 88 constellation figures, from Stellarium ([#4](https://github.com/ctdltd/AlienSkies/pull/4))
- Companion stars drawn as second suns ([#3](https://github.com/ctdltd/AlienSkies/pull/3))
- Docs: Android APK build and install steps, the Preview tool and the host architecture ([#2](https://github.com/ctdltd/AlienSkies/pull/2), [#5](https://github.com/ctdltd/AlienSkies/pull/5))
- CI: build, unit tests and rendered preview frames on every change ([#1](https://github.com/ctdltd/AlienSkies/pull/1))
- Android screen saver (DreamService) and live wallpaper, with a settings app; the planet setting became a drop-down on both platforms
- Rendering moved to a shared SkiaSharp library used by every host
- Windows screen saver (`.scr`) with a settings dialog
- The sky from any planet in the NASA Exoplanet Archive: every catalog star re-centred on the host star, our Sun labelled with its distance and where to find it, the planet on its real orbit and spin (with libration on locked worlds), day and night, ground and horizon, and a multi-monitor panorama

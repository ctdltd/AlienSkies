# Handoff notes

Where Alien Skies stands and how to pick it up. Written 5 December 2026; last updated 28 December 2026, after release **26362.2205**. Update the *Current status* and *Open items* sections when you ship a release or finish a piece of work.

For what the app does and how to build it, read [README.md](../README.md); for the math and conventions, [DESIGN.md](DESIGN.md). This file covers what those two don't: the release routine, which machine does what, and what is unfinished.

## What it is

A screen saver (Windows `.scr`, macOS `.saver`, Linux XScreenSaver hack) and Android screen saver plus live wallpaper that shows the night sky from a real exoplanet. Stars come from Hipparcos (117k stars, a few thousand with Gaia DR3 parallaxes), planets from the NASA Exoplanet Archive, constellation figures from Stellarium. C# on .NET 10, drawn with SkiaSharp on the CPU. GPL-3.0-or-later, © Certification Tool and Die Ltd. Co. The owner is Michael (GitHub `ctdltd`).

## Architecture in one paragraph

`AlienSkies.Core` does the astronomy (catalogs, re-projection onto the host star, Kepler orbits, spin, binaries, tour flights) and is the only part with unit tests. `AlienSkies.Rendering` holds `SaverSettings`, `SkyScene` and `SkyRenderer`, the one renderer every host uses. The hosts are thin: `Screensaver` (WinForms), `Android` (DreamService, live wallpaper through a small Java shim, settings activity), `Mac` (Objective-C `ScreenSaverView` over a NativeAOT dylib) and `Linux` (NativeAOT X11 program). Settings UIs are generated from attributes on `SaverSettings`, so a new property shows up everywhere; the Mac and Linux hosts need source-generated JSON (`SaverSettingsJsonContext`) because NativeAOT has no reflection JSON. `tools/AlienSkies.Preview` renders any frame to PNG on any OS, which is how drawing changes are checked without a device.

## Which machine does what

| Job | Where | Notes |
|---|---|---|
| Core tests, Preview frames, Linux build | Anywhere, including a Claude cloud session | In the cloud, install with `apt-get install dotnet-sdk-10.0` (the dot.net installer is blocked there). Linux also needs `clang zlib1g-dev`. |
| CI (`ci.yml`) | GitHub Actions | Builds `AlienSkies.CI.slnf` (everything except Android), runs tests, renders preview frames, builds and smoke-tests the Mac and Linux savers. New projects must be added to the `.slnf`. |
| Windows, macOS, Linux installers (`installers.yml`) | GitHub Actions | Triggered by pushing a `v<number>` tag. macOS signing and notarization use repository secrets (names at the top of the workflow). Windows is not code-signed yet. |
| **Android build (AAB and APK)** | **Michael's PC, Legion9i, only** | Neither CI nor the cloud has the Android workload and signing key. Claude reaches the PC through Remote Control. |
| Full star/planet catalogs | Legion9i (or any machine that can reach VizieR, the NASA archive and a Gaia mirror) | `tools/build_catalog.py`. The built catalogs are committed in `src/AlienSkies.Android/Assets/data/` and shared by every platform. |
| Play Store upload | Legion9i, via the Play Developer API | See the release routine. |

## Release routine

1. **Number.** Releases are `YYddd.hhmm`: two-digit year, day of year, local hour and minute (e.g. `26339.0816`). Release builds stamp it automatically from `Directory.Build.props`; pin one number for every platform with `-p:AlienSkiesStamp=<number>`. Android `versionCode` is the same digits without the dot. Never hand-set `ApplicationVersion` or `1.0.0`.
2. **Android, on Legion9i.** Build from a fresh clone of `main` in Release with the stamp, signed with the upload key:
   `-p:AndroidKeyStore=true -p:AndroidSigningKeyStore=D:\development\isc2\signing\alienskies.keystore -p:AndroidSigningKeyAlias=alienskies -p:AndroidSigningStorePass=env:AS_UPLOAD_PASS -p:AndroidSigningKeyPass=env:AS_UPLOAD_PASS`.
   `AS_UPLOAD_PASS` is a persisted user environment variable on the PC (a shell opened before it was set must read it with `[Environment]::GetEnvironmentVariable('AS_UPLOAD_PASS','User')`). Nothing secret lives in the repo, and Claude does not read the signing folder. Artifacts go to `C:\Users\mdeignan\AlienSkies-release\artifacts\release-<number>\`.
3. **Play Store.** Upload the `.aab` to the production track through the Play Developer API with the service account in `$env:GOOGLE_PLAY_KEY` (Examulator's account, granted release access to Alien Skies). **Only after Michael types the go-ahead in the thread**; a tapped decision card does not pass the PC's permission check. Managed publishing is off, so once Google approves the review the release goes live by itself. Play listing: `com.certificationtoolanddie.alienskies`.
4. **Tag.** Push `v<number>` at the commit the Android build came from (from Legion9i; cloud sessions can't push tags). The Installers workflow builds and test-installs the Windows setup, macOS `.pkg` and `.zip`, Linux `.deb`, `.rpm` and tarball, and the bare `.scr`, and attaches them to the GitHub release (creating it if needed).
5. **APK.** `gh release upload v<number> AlienSkies-<number>.apk` from the PC. **Every GitHub release must carry the APK, the three installers and the bare `.scr`** (Michael's rule); eight assets in all.
6. **Changelog.** Push a `release/<number>` branch at the same commit. The Changelog workflow (also triggered by the tag) adds the release's entry to the bottom of README.md from the PRs merged since the previous release and commits it to `main`. Don't hand-edit the `<!-- release: … -->` markers.

## Current status (28 December 2026)

- **Latest release: 26362.2205** (PR #55, a random latitude and longitude at every tour stop, the first included, with a setting to turn it off, and a "Viewed from latitude…, longitude…" line in the info overlay; PR #54, small suns drawn at their true size).
  - GitHub release [v26362.2205](https://github.com/ctdltd/AlienSkies/releases/tag/v26362.2205) is published with all eight assets. Tag `v26362.2205` and branch `release/26362.2205` are at ff62320.
  - Google Play: uploaded to production as a full rollout (versionCode 263622205, edit committed) on 28 Dec, local time. It goes live automatically once Google approves it.
  - The release APK ran a tour on an Android 16 emulator before upload: each of the first two stops was at its own random spot, and the new line showed it. Not tried on a real phone.
- Previous release: **26362.1004** (PR #49, skies in other galaxies and the nearby galaxies tour; PR #52, a fix for a crash on tiny canvases and the Play listing art).
  - GitHub release [v26362.1004](https://github.com/ctdltd/AlienSkies/releases/tag/v26362.1004) is published with all eight assets. Tag `v26362.1004` and branch `release/26362.1004` are at 65b7b3a.
  - Google Play: uploaded to production as a full rollout (versionCode 263621004, edit committed) on 28 Dec. It goes live automatically once Google approves it.
  - The release APK ran the tour on an Android 16 emulator before upload: it loaded through **Get from GitHub**, and the first stop, a flight and the Large Magellanic Cloud drew correctly.
- Older: **26359.1706** (PR #50, Turn off live wallpaper button on Android, which adds the `SET_WALLPAPER` permission; PR #48, local neighbors and Larry Niven sample tours).
  - GitHub release [v26359.1706](https://github.com/ctdltd/AlienSkies/releases/tag/v26359.1706) is published with all eight assets. Tag `v26359.1706` and branch `release/26359.1706` are at e6d7c98.
  - Google Play: uploaded to production as a full rollout (versionCode 263591706, edit committed) on 25 Dec. It goes live automatically once Google approves it.
- Older: **26353.2022** (PRs #37 to #44, merged together through PR #45: tours downloadable from GitHub in the settings, which adds the Android internet permission; neutron stars, pulsars and magnetars; eight oddities tours; "where's the Sun?" constellation and rank; brown dwarf suns; moons and the view from a moon; the sky inside Omega Centauri; variable stars and flares).
  - GitHub release [v26353.2022](https://github.com/ctdltd/AlienSkies/releases/tag/v26353.2022) is published with all eight assets. Tag `v26353.2022` and branch `release/26353.2022` pushed at 46a4819.
  - Google Play: uploaded to production (versionCode 263532022, edit committed) on 20 Dec. The updated privacy policy covers the tour download; the Data safety form needed no change (it asks about data shared, not permissions).
- Older: 26351.0831 (black holes, triple suns, 18 sample tours, tour interval 0), on GitHub with all eight assets and on Play.
- Older: 26347.2006 (tour list files, PR #28).
- Earlier releases: 26339.0816 (constellation names, Reset to defaults, daylight dimming), 26331.0718 (first public, 27 Nov), 26331.0830, 26333.1100, 26333.2027, 26334.0730, 26334.0810. The changelog in README.md lists what each contained.
- **Play listing refreshed (28 Dec).** New default description (black holes, moons, pulsars, Omega Centauri, tour flights), 8 phone screenshots and a feature graphic rendered with Preview (`shots/v3/`, regenerate with `tools/store-shots/render.sh`), four custom listings by search keyword (live wallpaper, exoplanets, screen saver, black holes/space) and machine-translated listings in es-419, es-ES, pt-BR, de-DE, fr-FR and ja-JP (titles and short descriptions hand-fixed to keep the "Alien Skies" name and fit 80 characters). Sent for review on 28 Dec. Before the change the listing had 105 visitors in 28 days at 14.3% conversion; compare after a few weeks.
- `main` builds green in CI, apart from Mac jobs that GitHub cancels when it has no free Mac runner (re-run them). No work is sitting on branches outside `main` except the items below.

## Open items

- **Tour list pickers untested on devices.** **Get from GitHub** worked on an Android 16 emulator (28 Dec). The Android **Choose file** button and the Windows tour list drop-down (PRs #28 and #37) have only been built, not tried by hand. Format: [TOUR-LIST.md](TOUR-LIST.md).
- **PR #27** (these handoff notes) landed in `main` through PR #28 and can be closed.
- **Product-page embed** (`docs/site/`, PR #18, merged 28 Dec). Michael decided on 27 Nov to build the company-site page natively in Google Sites with the image kit instead, so nothing uses it yet.
- **Windows code signing.** The installer is unsigned, so SmartScreen warns on first run. Signing switches on in `installers.yml` once a certificate exists; no certificate has been chosen.
- **Black hole view on phones.** The lens and disk (PR #34) add about 2.5 ms (lens) to 6 ms (lens and disk) per 1080p frame on a desktop CPU, only while a black hole is on screen; untested on a real phone. Its ring is drawn enlarged (8° by default, `BlackHoleRingDeg`); Michael hasn't weighed in on that default.
- **Brown dwarfs (PR #41).** Brown dwarf hosts drawn as dim red discs, `tours/brown-dwarfs-tour.csv`. Visible brightness past type L4 is an estimate (±1 mag). Extending `StarColor` past B−V 2.0 also makes the catalog's ~300 carbon stars and Miras redder.
- **Oddities tours (8 more sample tours, magnetars, long-eclipse pairs).** Strange stars, supernova candidates, runaway stars, oldest stars, star clusters, weird exoplanets, long eclipses and magnetars in `tours/`. The strange stars are drawn as normal stars of their type (no dimming, bulges or tails). Long-eclipse elements other than ε Aurigae's and γ Persei's dates are approximate.
- **Omega Centauri (globular cluster sky).** A planet inside ω Cen gets made-up cluster stars (`GlobularClusters.cs`, up to 12,000 brightest from a Plummer model and an old-population luminosity function) and the glow of the rest, which also lowers the naked-eye limit; flights carry the stars and glow. Three stops end `star-clusters-tour.csv`. About 12 ms per 1080p frame from the core on a desktop CPU (4 ms for an ordinary sky); not timed on a phone. Preview: `--look-at-cluster 1`.
- **Other galaxies (nearby galaxies tour).** `Galaxies.cs` and `SkyRenderer.Galaxy.cs` draw the sky from beyond the Milky Way: its spiral and four neighbours from outside, plus made-up stars and glow inside them. About 13 ms (above the Milky Way) to 19 ms (inside the Large Magellanic Cloud) per 1080p frame on a desktop CPU. On a slow Android emulator the galaxy stops ran at 5.5 to 7 frames a second against 7 to 9 for an ordinary sky; not timed on a real phone. The Settings screen showed "isn't responding" once while that emulator was first booting, and not again. Preview: `--look-at-galaxy "Milky Way"`.
- **Pulsar beams on phones.** The beams (PR #38) cost about 3 ms per 1080p frame on a desktop CPU when one crosses much of the screen; untested on a real phone. They are drawn as light, slowed to 4 s a turn (`PulsarBeamSeconds`), and disks of X-ray binaries are drawn at least 5° wide; Michael hasn't weighed in on either default.
- **macOS CI runners.** GitHub's hosted macOS arm64 runners were short on 17 Dec; `macos-saver` and installer jobs were cancelled before starting. GitHub cancels a job that gets no runner after about 15 minutes, and the Installers workflow then skips publishing, so the release page doesn't appear. Re-run the failed jobs (it took one re-run on 25 Dec); it isn't a code failure.
- **Moons (PR #42).** Imaginary moons (*Moon of* on an imaginary planet, `moon_of` in tour lists), the two candidate exomoons, and the giant-planet moons tour are checked only with Preview frames, not on a device. Kepler-1625 b I's orbit tilt (42°) is a guess from "less coplanar" in the papers. Moons of moons aren't supported.
- **Variable stars and flares (PR #44).** Untimed on a phone, though the per-frame cost is one light-curve sum per variable star in view. Flares run on the simulated clock, so at the default 600× a strong one lasts a few seconds and Proxima gets one every few minutes; Michael hasn't weighed in on that pace.
- **Turn off live wallpaper (PR #50).** Tested on an Android 16 emulator only, not on a real phone or on Android 13, which hides the current wallpaper from apps. A previous picture can't be restored; Android doesn't let apps read it.
- **Real-device performance.** The Milky Way band (Tint style by default, about 3 ms per 1080p frame on a desktop CPU) and the full catalogs have not been measured on a low-end phone.
- **β Phe and 6 other figure stars** have no usable Hipparcos parallax and are skipped in the constellation figures; a manual distance override would restore them.
- **Gaia licensing.** Gaia DR3 is CC BY-NC 3.0 IGO. The shipped catalog uses Gaia parallaxes for about 3,200 stars but adds no Gaia-only stars. Don't add Gaia-only stars (`--gaia-limit`) to shipped catalogs without Michael's OK; a code/data licence split was discussed but not decided.
- **Sun size.** A sun's disc is now drawn at its true width down to a 1 dp radius (was 3 dp, which made every sun under about 0.9° look alike on a phone); the glow is unchanged. Checked only with Preview frames, not on a real phone.
- **Roadmap ideas** are in [DESIGN.md](DESIGN.md#roadmap-ideas) and the README. Star Trek faction borders were proposed and dropped (1 Dec); don't revive them.

## Where things live

| What | Where |
|---|---|
| Code, CI, installers, changelog | this repository (`ctdltd/AlienSkies`) |
| Release artifacts on the PC | `C:\Users\mdeignan\AlienSkies-release\artifacts\` (also store graphics in `shots\`, trailer in `video\`) |
| Android upload keystore | `D:\development\isc2\signing\alienskies.keystore`, alias `alienskies` (Michael's; password in `AS_UPLOAD_PASS`) |
| macOS Developer ID certificates | `D:\Development\ISC2\Signing\AlienSkies-macOS\`; copies are in the repository secrets |
| Play listing | https://play.google.com/store/apps/details?id=com.certificationtoolanddie.alienskies |
| Privacy policy | https://www.certificationtoolanddie.com/alien-skies/privacy-policy (the app collects nothing; since the GitHub tour download it has the internet permission, used only by the settings screen, so the policy needs the matching wording) |
| Open-work dashboard | `d:\development\claude\@Dashboard\AlienSkies.md` on the PC, rows `AS-n` |
| Public contact | alienskies@CertificationToolAndDie.com |

## Gotchas worth knowing

- Skia's CPU raster is slow at textured triangles and at `SKBlendMode.Src` on images and vertices; path fills are fast. That's why the Milky Way is drawn offscreen at low resolution and stretched.
- macOS NativeAOT on arm64 crashed on `static readonly` arrays of a record struct in Core; `ReadOnlySpan<double>` constants fixed it.
- The Windows installer's Inno Setup `AppId` GUID must never change, or upgrades install side by side.
- The GitHub app opens PRs as `ctdltd`, so asking `ctdltd` to review them is refused; assign instead.
- XScreenSaver won't run hacks as root, so test the Linux hack as a normal user.

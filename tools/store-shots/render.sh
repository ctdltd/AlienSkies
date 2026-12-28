#!/usr/bin/env bash
# Renders the raw skies for the Google Play screenshots and feature graphic with the Preview tool,
# then captions them with compose.py. Output: shots/v3/ (8 phone screenshots + feature-graphic.png).
#
#   tools/store-shots/render.sh            # from the repo root; needs the .NET 10 SDK and python3 + Pillow
#
# Every view uses ordinary app settings (constellations off, info off, detailed Milky Way,
# Daylight brightness 0.15, Stars in daylight 1), so the app can show the same sky.
set -euo pipefail
cd "$(dirname "$0")/../.."

RAW="${RAW:-$(mktemp -d)}"; mkdir -p "$RAW"
dotnet build tools/AlienSkies.Preview -c Release -v q >/dev/null
B=tools/AlienSkies.Preview/bin/Release/net10.0
mkdir -p "$B/data" && cp src/AlienSkies.Android/Assets/data/*.csv "$B/data/"   # full catalogs, not the embedded sample
P="$B/AlienSkies.Preview.dll"
COMMON=(--info 0 --constellations 0 --constellation-names 0 --orbit-plane 0 --milkyway-style detailed
        --daylight 0.15 --day-stars 1 --limit 7)
BH=(--tour-list tours/black-holes-tour.csv)

shot() { local out=$1; shift; dotnet "$P" "${COMMON[@]}" --width 1080 --height 1920 --out "$RAW/$out.png" "$@" | tail -1; }

# Look at a target, then raise the view by $2 degrees so the target sits low in a portrait frame.
low() {
  local out=$1 raise=$2 fov=$3; shift 3
  local line az alt args=() skip=0
  line=$(dotnet "$P" "${COMMON[@]}" --width 300 --height 300 --out "$RAW/probe.png" "$@" | grep -i azimuth | head -1)
  az=$(sed -E 's/.*azimuth (-?[0-9.]+).*/\1/' <<<"$line"); alt=$(sed -E 's/.*altitude (-?[0-9.]+).*/\1/' <<<"$line")
  for a in "$@"; do if ((skip)); then skip=0; continue; fi; if [[ $a == --look-at-* ]]; then skip=1; continue; fi; args+=("$a"); done
  shot "$out" --fov "$fov" --az "$az" --alt "$(python3 -c "print(max(-89,min(89,$alt+$raise)))")" "${args[@]}"
}

shot moon  --tour-list tours/gas-giant-moons-tour.csv --planet "Eridani Ia" --look-at-parent 1 --days 15 --fov 38
shot k16   --planet "Kepler-16 b" --days 0.745 --az 268 --alt 20 --fov 62
low  trap 50 110 --planet "TRAPPIST-1 e" --look-at-sun 1 --lat 80
shot cyg   "${BH[@]}" --planet "Cygnus X-1 (imaginary)" --look-at-black-hole 1 --days 0.5 --fov 40 --daylight 0.05
shot v404  "${BH[@]}" --planet "V404 Cygni (imaginary)" --look-at-black-hole 1 --days 0.5 --fov 40 --daylight 0.05
low  omega 45 110 --tour-list tours/star-clusters-tour.csv --planet "Omega Centauri (core)" --look-at-cluster 1
shot acen  --planet "alf Cen A (hypothetical Earth)" --days 12955.352 --az 262 --alt 22 --fov 75
shot vela  --tour-list tours/pulsars-tour.csv --planet "Vela Pulsar (imaginary)" --look-at-neutron-star 1 --fov 35 --daylight 0.05
dotnet "$P" "${COMMON[@]}" --tour-list tours/gas-giant-moons-tour.csv --planet "Eridani Ia" --days 15 \
  --az 154 --alt 60 --fov 40 --width 2048 --height 1000 --out "$RAW/fg_moon.png" | tail -1

python3 tools/store-shots/compose.py "$RAW" shots/v3

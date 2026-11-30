#!/usr/bin/env bash
# Builds the Linux screen saver: one native executable (NativeAOT, no .NET runtime needed) plus SkiaSharp's
# library, packed with the installer, XScreenSaver settings panel, menu entry and icon. Run on Linux with:
#   * the .NET 10 SDK
#   * clang (or gcc) and zlib headers, for NativeAOT (Debian/Ubuntu: sudo apt install clang zlib1g-dev)
#
# Usage: src/AlienSkies.Linux/build-linux.sh [options]
#   --rid RID     linux-x64 (default) or linux-arm64 (cross-compiling needs an arm64 sysroot; easiest on an arm64 machine)
#   --smoke       after building, run it under Xvfb (if installed) in each drawing mode and keep a frame
#   --install     run the packaged install.sh for the current user
#
# Output: artifacts/linux/AlienSkies-linux-<arch>/ and artifacts/linux/AlienSkies-<version>-linux-<arch>.tar.gz
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
rid="linux-x64"
smoke=0
install=0

while [[ $# -gt 0 ]]; do
  case "$1" in
    --rid) rid="$2"; shift 2 ;;
    --smoke) smoke=1; shift ;;
    --install) install=1; shift ;;
    -h|--help) sed -n '2,14p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

[[ "$(uname)" == "Linux" ]] || { echo "This script must run on Linux." >&2; exit 1; }
command -v dotnet >/dev/null || { echo "Missing dotnet (install the .NET 10 SDK)." >&2; exit 1; }

# Release number YYddd.hhmm (see Directory.Build.props); set ALIENSKIES_STAMP to pin it.
version="${ALIENSKIES_STAMP:-$(date +%y%j.%H%M)}"
arch="${rid#linux-}"
out="$root/artifacts/linux"
pkg="$out/AlienSkies-linux-$arch"

rm -rf "$out/publish-$arch" "$pkg"
mkdir -p "$pkg"

echo "==> dotnet publish ($rid)"
dotnet publish "$here/AlienSkies.Linux.csproj" -c Release -r "$rid" -o "$out/publish-$arch" \
  -p:DebugType=none -p:StripSymbols=true "-p:AlienSkiesStamp=$version" -nologo

echo "==> package"
cp "$out/publish-$arch/alienskies" "$out/publish-$arch/libSkiaSharp.so" "$pkg/"
cp "$here/Package/alienskies.xml" "$here/Package/alienskies.desktop" "$pkg/"
install -m 755 "$here/Package/install.sh" "$pkg/install.sh"
cp "$root/shots/icon-512.png" "$pkg/alienskies.png"
cp "$root/LICENSE" "$root/THIRD-PARTY-NOTICES.md" "$pkg/"
cat > "$pkg/README.txt" <<EOF
Alien Skies $version for Linux ($arch)

  ./install.sh              install for yourself (~/.local), or: sudo ./install.sh --system
  alienskies                try it in a window
  alienskies -fullscreen    full screen on every monitor; any key or mouse move quits
  alienskies -settings      choose the planet and everything else
  alienskies -help          all options

Works as an XScreenSaver hack, or with any idle tool (xss-lock, xidlehook, swayidle).
Needs X11 or XWayland. Details: https://github.com/ctdltd/AlienSkies#linux
EOF

tarball="$out/AlienSkies-$version-linux-$arch.tar.gz"
tar -C "$out" -czf "$tarball" "AlienSkies-linux-$arch"
echo "==> $tarball ($(du -h "$tarball" | cut -f1))"

if [[ $smoke == 1 ]]; then
  echo "==> smoke test"
  bin="$pkg/alienskies"
  "$bin" -version
  "$bin" -list-planets | grep -q "TRAPPIST-1 e" || { echo "planet list is missing the full catalog" >&2; exit 1; }
  if command -v Xvfb >/dev/null; then
    Xvfb :97 -screen 0 1280x720x24 -nolisten tcp >/dev/null 2>&1 &
    xvfb=$!
    trap 'kill $xvfb 2>/dev/null || true' EXIT
    sleep 2
    export DISPLAY=:97
    "$bin" -exit-after 3 -snapshot "$out/smoke-window.png"
    "$bin" -fullscreen -exit-after 3 -snapshot "$out/smoke-fullscreen.png"
    "$bin" -root -planet "TRAPPIST-1 e" -exit-after 3 -snapshot "$out/smoke-root.png"
    # As XScreenSaver runs it: the window comes from the environment.
    XSCREENSAVER_WINDOW="$(xwininfo -root 2>/dev/null | awk '/Window id/{print $4}' || true)" \
      "$bin" -root -tour -exit-after 3 -snapshot "$out/smoke-xscreensaver.png"
    for f in "$out"/smoke-*.png; do
      [[ $(stat -c %s "$f") -gt 20000 ]] || { echo "$f looks blank" >&2; exit 1; }
    done
    echo "smoke frames: $out/smoke-*.png"
  else
    echo "Xvfb not installed; skipped drawing test."
  fi
fi

if [[ $install == 1 ]]; then
  "$pkg/install.sh"
fi

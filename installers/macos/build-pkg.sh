#!/usr/bin/env bash
# Builds the macOS installer, AlienSkies-<version>-macOS.pkg: a double-click installer that puts
# "Alien Skies.saver" in /Library/Screen Savers (for every user on the Mac) and then opens Screen Saver settings.
# Run on a Mac after (or instead of) src/AlienSkies.Mac/build-saver.sh; it builds the saver itself, with the full
# star and planet catalogs, unless --saver points at one already built.
#
# Usage: installers/macos/build-pkg.sh [--saver "path/Alien Skies.saver"]
#
# Signing and notarization (optional; all need the Apple Developer Program):
#   SIGN_IDENTITY="Developer ID Application: ..."     signs the saver (passed on to build-saver.sh)
#   INSTALLER_IDENTITY="Developer ID Installer: ..."  signs the .pkg
#   NOTARY_PROFILE=<xcrun notarytool store-credentials name>   notarizes and staples the .pkg
# Unsigned, the .pkg still installs, but macOS blocks the first double-click on a downloaded copy; the person then
# allows it in System Settings > Privacy & Security > Open Anyway (or right-click > Open on older macOS).
#
# Output: artifacts/installers/AlienSkies-<version>-macOS.pkg
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
saver=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --saver) saver="$2"; shift 2 ;;
    -h|--help) sed -n '2,17p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

[[ "$(uname)" == "Darwin" ]] || { echo "This script must run on macOS." >&2; exit 1; }

export ALIENSKIES_STAMP="${ALIENSKIES_STAMP:-$(date +%y%j.%H%M)}"
version="$ALIENSKIES_STAMP"

if [[ -z "$saver" ]]; then
  "$root/src/AlienSkies.Mac/build-saver.sh" --data "$root/src/AlienSkies.Android/Assets/data"
  saver="$root/artifacts/mac/Alien Skies.saver"
fi
[[ -d "$saver" ]] || { echo "No screen saver at $saver" >&2; exit 1; }

out="$root/artifacts/installers"
work="$root/artifacts/pkg-work"
rm -rf "$work"
mkdir -p "$out" "$work/payload/Library/Screen Savers" "$work/resources"
ditto "$saver" "$work/payload/Library/Screen Savers/Alien Skies.saver"

# Without this, Installer "relocates" the update to wherever it finds another copy of the bundle (even a stray
# one in Downloads) instead of /Library/Screen Savers.
pkgbuild --analyze --root "$work/payload" "$work/component.plist" >/dev/null
plutil -replace 0.BundleIsRelocatable -bool NO "$work/component.plist"
plutil -replace 0.BundleOverwriteAction -string upgrade "$work/component.plist"

echo "==> pkgbuild"
pkgbuild --root "$work/payload" --component-plist "$work/component.plist" --install-location / \
  --scripts "$here/scripts" --identifier com.certificationtoolanddie.alienskies.saver.pkg --version "$version" \
  "$work/AlienSkies-component.pkg"

cp "$here/resources/"* "$work/resources/"
sed "s/@VERSION@/$version/g" "$here/distribution.xml" > "$work/distribution.xml"

pkg="$out/AlienSkies-$version-macOS.pkg"
rm -f "$pkg"
echo "==> productbuild"
if [[ -n "${INSTALLER_IDENTITY:-}" ]]; then
  productbuild --distribution "$work/distribution.xml" --resources "$work/resources" --package-path "$work" \
    --sign "$INSTALLER_IDENTITY" --timestamp "$pkg"
else
  productbuild --distribution "$work/distribution.xml" --resources "$work/resources" --package-path "$work" "$pkg"
fi

if [[ -n "${NOTARY_PROFILE:-}" ]]; then
  [[ -n "${INSTALLER_IDENTITY:-}" ]] || { echo "Notarizing the .pkg needs INSTALLER_IDENTITY." >&2; exit 1; }
  echo "==> notarytool submit"
  xcrun notarytool submit "$pkg" --keychain-profile "$NOTARY_PROFILE" --wait
  xcrun stapler staple "$pkg"
fi

# Sanity check: the payload is where Screen Saver settings looks.
pkgutil --payload-files "$work/AlienSkies-component.pkg" | grep "Library/Screen Savers/Alien Skies.saver/Contents/Info.plist" >/dev/null \
  || { echo "The package does not contain the screen saver." >&2; exit 1; }
echo "Built $pkg ($(du -h "$pkg" | cut -f1))"

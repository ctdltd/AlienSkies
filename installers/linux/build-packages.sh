#!/usr/bin/env bash
# Builds the Linux installers from the folder src/AlienSkies.Linux/build-linux.sh makes:
#   AlienSkies-<version>-linux-amd64.deb     Debian, Ubuntu, Linux Mint, Pop!_OS, ... (double-click opens App Center
#                                            or the distribution's package installer)
#   AlienSkies-<version>-linux-x86_64.rpm    Fedora, openSUSE, RHEL and friends (needs rpmbuild: apt install rpm)
#
# Both install to /usr/lib/alienskies with /usr/bin/alienskies, an "Alien Skies" app menu entry and icon, the
# XScreenSaver settings panel, and the program in XScreenSaver's hack folder when XScreenSaver is installed.
#
# Usage: installers/linux/build-packages.sh [--build] [--rid linux-x64]
#   --build    run build-linux.sh first (otherwise the folder from an earlier build is used)
# Version: ALIENSKIES_STAMP (YYddd.hhmm), as for build-linux.sh; it must match the build it packages.
# Output: artifacts/installers/
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
rid="linux-x64"
build=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --build) build=1; shift ;;
    --rid) rid="$2"; shift 2 ;;
    -h|--help) sed -n '2,14p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

export ALIENSKIES_STAMP="${ALIENSKIES_STAMP:-$(date +%y%j.%H%M)}"
version="$ALIENSKIES_STAMP"
arch="${rid#linux-}"
case "$arch" in
  x64) deb_arch=amd64; rpm_arch=x86_64 ;;
  arm64) deb_arch=arm64; rpm_arch=aarch64 ;;
  *) echo "Unsupported RID $rid" >&2; exit 2 ;;
esac

[[ $build == 1 ]] && "$root/src/AlienSkies.Linux/build-linux.sh" --rid "$rid"
src="$root/artifacts/linux/AlienSkies-linux-$arch"
[[ -x "$src/alienskies" ]] || { echo "No build in $src; run with --build." >&2; exit 1; }

out="$root/artifacts/installers"
work="$root/artifacts/linux-pkg-work"
rm -rf "$work"
mkdir -p "$out" "$work"

# One file tree, shared by both formats.
tree="$work/tree"
install -D -m 755 "$src/alienskies" "$tree/usr/lib/alienskies/alienskies"
install -D -m 644 "$src/libSkiaSharp.so" "$tree/usr/lib/alienskies/libSkiaSharp.so"
mkdir -p "$tree/usr/bin"
ln -s ../lib/alienskies/alienskies "$tree/usr/bin/alienskies"
install -D -m 644 "$src/alienskies.desktop" "$tree/usr/share/applications/alienskies.desktop"
install -D -m 644 "$src/alienskies.png" "$tree/usr/share/icons/hicolor/512x512/apps/alienskies.png"
install -D -m 644 "$src/alienskies.xml" "$tree/usr/share/xscreensaver/config/alienskies.xml"
install -D -m 644 "$src/LICENSE" "$tree/usr/share/doc/alienskies/LICENSE"
install -D -m 644 "$src/THIRD-PARTY-NOTICES.md" "$tree/usr/share/doc/alienskies/THIRD-PARTY-NOTICES.md"
install -D -m 644 "$here/README.Linux.txt" "$tree/usr/share/doc/alienskies/README.txt"

summary="Screen saver showing the night sky from a real exoplanet"
description="Alien Skies puts you on the surface of a real exoplanet, such as TRAPPIST-1 e or Proxima Centauri b,
and shows the stars as they would appear from there, from real star catalogs. Runs as an XScreenSaver hack,
full screen from the app menu or any idle tool (xss-lock, xidlehook, swayidle), or in a window."

# ---------- .deb ----------
deb="$work/deb"
cp -a "$tree" "$deb"
mkdir -p "$deb/DEBIAN"
installed_kb="$(du -sk "$tree" | cut -f1)"
{
  echo "Package: alienskies"
  echo "Version: $version"
  echo "Architecture: $deb_arch"
  echo "Maintainer: Certification Tool and Die Ltd. Co. <alienskies@CertificationToolAndDie.com>"
  echo "Installed-Size: $installed_kb"
  echo "Depends: libc6, libstdc++6, libx11-6"
  echo "Recommends: libxrandr2"
  echo "Suggests: xscreensaver"
  echo "Section: x11"
  echo "Priority: optional"
  echo "Homepage: https://github.com/ctdltd/AlienSkies"
  echo "Description: $summary"
  # Continuation lines start with a space.
  sed 's/^/ /' <<<"$description"
} > "$deb/DEBIAN/control"
install -m 755 "$here/postinst" "$deb/DEBIAN/postinst"
install -m 755 "$here/prerm" "$deb/DEBIAN/prerm"
deb_file="$out/AlienSkies-$version-linux-$deb_arch.deb"
echo "==> $deb_file"
dpkg-deb --root-owner-group -Zxz --build "$deb" "$deb_file" >/dev/null

# ---------- .rpm ----------
if command -v rpmbuild >/dev/null; then
  rpmtop="$work/rpm"
  mkdir -p "$rpmtop"/{BUILD,RPMS,SOURCES,SPECS,SRPMS}
  spec="$rpmtop/SPECS/alienskies.spec"
  {
    echo "Name: alienskies"
    echo "Version: $version"
    echo "Release: 1"
    echo "Summary: $summary"
    echo "License: GPL-3.0-or-later"
    echo "URL: https://github.com/ctdltd/AlienSkies"
    echo "BuildArch: $rpm_arch"
    echo "AutoReqProv: no"
    # Library names, not package names, so it resolves on Fedora, openSUSE and RHEL alike.
    echo "Requires: libX11.so.6()(64bit), libstdc++.so.6()(64bit)"
    echo "Recommends: libXrandr.so.2()(64bit)"
    echo
    echo "%description"
    echo "$description"
    echo
    echo "%install"
    echo "cp -a '$tree/.' %{buildroot}/"
    echo
    echo "%post"
    sed -n '/^# BEGIN SHARED/,/^# END SHARED/p' "$here/postinst"
    echo
    echo "%preun"
    echo '[ "$1" = 0 ] || exit 0'
    sed -n '/^# BEGIN SHARED/,/^# END SHARED/p' "$here/prerm"
    echo
    echo "%files"
    echo "/usr/lib/alienskies"
    echo "/usr/bin/alienskies"
    echo "/usr/share/applications/alienskies.desktop"
    echo "/usr/share/icons/hicolor/512x512/apps/alienskies.png"
    echo "%dir /usr/share/xscreensaver"
    echo "%dir /usr/share/xscreensaver/config"
    echo "/usr/share/xscreensaver/config/alienskies.xml"
    echo "%doc /usr/share/doc/alienskies"
  } > "$spec"
  rpmbuild -bb --quiet --define "_topdir $rpmtop" --define "_build_id_links none" \
    --define "__strip /bin/true" --define "debug_package %{nil}" --target "$rpm_arch" "$spec"
  rpm_file="$out/AlienSkies-$version-linux-$rpm_arch.rpm"
  cp "$rpmtop/RPMS/$rpm_arch/"alienskies-*.rpm "$rpm_file"
  echo "==> $rpm_file"
else
  echo "rpmbuild not found (apt install rpm); skipped the .rpm."
fi

ls -la "$out"

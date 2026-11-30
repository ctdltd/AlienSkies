#!/usr/bin/env bash
# Installs Alien Skies from this folder (the unpacked AlienSkies-linux-*.tar.gz).
#
#   ./install.sh             for you only: ~/.local/lib/alienskies, ~/.local/bin/alienskies, app menu entry,
#                            and an "Alien Skies" line in ~/.xscreensaver if you use XScreenSaver
#   sudo ./install.sh --system
#                            for everyone: /usr/local/lib/alienskies, /usr/local/bin/alienskies, app menu entry,
#                            plus XScreenSaver's hack folder and settings panel when XScreenSaver is installed
#   ./install.sh --uninstall [--system]
#                            removes what the matching install added (your settings.json is kept)
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
system=0
uninstall=0
for arg in "$@"; do
  case "$arg" in
    --system) system=1 ;;
    --uninstall) uninstall=1 ;;
    -h|--help) sed -n '2,13p' "$0"; exit 0 ;;
    *) echo "Unknown option: $arg" >&2; exit 2 ;;
  esac
done

if [[ $system == 1 ]]; then
  [[ $(id -u) == 0 ]] || { echo "--system needs root: sudo $0 $*" >&2; exit 1; }
  lib=/usr/local/lib/alienskies
  bin=/usr/local/bin
  share=/usr/local/share
else
  lib="$HOME/.local/lib/alienskies"
  bin="$HOME/.local/bin"
  share="${XDG_DATA_HOME:-$HOME/.local/share}"
fi

# XScreenSaver's own folders differ between distributions.
hackdir=""
for d in /usr/libexec/xscreensaver /usr/lib/xscreensaver /usr/lib64/xscreensaver /usr/local/libexec/xscreensaver; do
  [[ -d $d ]] && { hackdir=$d; break; }
done
configdir=""
for d in /usr/share/xscreensaver/config /usr/local/share/xscreensaver/config; do
  [[ -d $d ]] && { configdir=$d; break; }
done

refresh_menus() {
  command -v update-desktop-database >/dev/null && update-desktop-database -q "$share/applications" 2>/dev/null || true
  command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q -t "$share/icons/hicolor" 2>/dev/null || true
}

if [[ $uninstall == 1 ]]; then
  rm -rf "$lib"
  rm -f "$bin/alienskies" "$share/applications/alienskies.desktop" "$share/icons/hicolor/512x512/apps/alienskies.png"
  if [[ $system == 1 ]]; then
    [[ -n $hackdir ]] && rm -f "$hackdir/alienskies"
    [[ -n $configdir ]] && rm -f "$configdir/alienskies.xml"
  elif [[ -f $HOME/.xscreensaver ]]; then
    sed -i '/alienskies -root/d' "$HOME/.xscreensaver"
  fi
  refresh_menus
  echo "Alien Skies removed. Settings remain in ${XDG_CONFIG_HOME:-$HOME/.config}/AlienSkies."
  exit 0
fi

echo "Installing to $lib"
mkdir -p "$lib" "$bin" "$share/applications" "$share/icons/hicolor/512x512/apps"
install -m 755 "$here/alienskies" "$lib/alienskies"
install -m 644 "$here/libSkiaSharp.so" "$lib/libSkiaSharp.so"
install -m 644 "$here/alienskies.xml" "$lib/alienskies.xml"
ln -sf "$lib/alienskies" "$bin/alienskies"
sed "s|^Exec=alienskies|Exec=$bin/alienskies|" "$here/alienskies.desktop" > "$share/applications/alienskies.desktop"
install -m 644 "$here/alienskies.png" "$share/icons/hicolor/512x512/apps/alienskies.png"
refresh_menus

if [[ $system == 1 ]]; then
  if [[ -n $hackdir ]]; then
    ln -sf "$lib/alienskies" "$hackdir/alienskies"
    echo "XScreenSaver hack: $hackdir/alienskies"
  fi
  if [[ -n $configdir ]]; then
    install -m 644 "$here/alienskies.xml" "$configdir/alienskies.xml"
    echo "XScreenSaver settings panel: $configdir/alienskies.xml"
  fi
fi

# XScreenSaver only offers hacks listed in the user's ~/.xscreensaver (written the first time its settings are saved).
xss="$HOME/.xscreensaver"
if [[ $system == 0 && -f $xss ]] && ! grep -q 'alienskies -root' "$xss"; then
  if grep -q '^programs:' "$xss"; then
    sed -i "/^programs:/a\\
  \"Alien Skies\"  $bin/alienskies -root   \\\\n\\\\" "$xss"
    echo "Added Alien Skies to $xss"
  fi
fi

echo
echo "Done. Try it:            alienskies            (a window; any key closes it)"
echo "Choose a planet etc.:    alienskies -settings"
if command -v xscreensaver >/dev/null; then
  if [[ $system == 0 && -z $(grep -s 'alienskies -root' "$xss") ]]; then
    echo "XScreenSaver: open xscreensaver-settings once and save, then run this script again,"
    echo "              or add this line under 'programs:' in ~/.xscreensaver:"
    echo "                \"Alien Skies\"  $bin/alienskies -root   \\n\\"
  else
    echo "XScreenSaver: pick \"Alien Skies\" in xscreensaver-settings."
  fi
  [[ $system == 0 ]] && echo "              (sudo ./install.sh --system also adds its settings panel there)"
else
  echo "No XScreenSaver found. Use it with any idle tool, e.g.:"
  echo "  xss-lock -- alienskies -fullscreen"
  echo "  xidlehook --timer 600 'alienskies -fullscreen' ''"
  echo "  swayidle timeout 600 'alienskies -fullscreen'      (Sway and other wlroots compositors, via XWayland)"
fi

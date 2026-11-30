Alien Skies for Linux

Start it from the app menu (Alien Skies), or from a terminal:

  alienskies                try it in a window
  alienskies -fullscreen    full screen on every monitor; any key or mouse move quits
  alienskies -settings      choose the planet and everything else
  alienskies -help          all options

Using it as a screen saver depends on your desktop:

  XScreenSaver (Xfce, MATE, LXDE, i3 ...)   Pick "Alien Skies" in xscreensaver-settings. If it is not listed, add
                                           this line under "programs:" in ~/.xscreensaver:
                                             "Alien Skies"  alienskies -root   \n\
  Any X11 session with an idle tool         xss-lock -- alienskies -fullscreen
  Sway and other wlroots compositors        swayidle -w timeout 600 'alienskies -fullscreen'
  GNOME, KDE Plasma, Cinnamon               No third-party screen savers; use the app menu entry or a shortcut.

Settings live in ~/.config/AlienSkies/settings.json. More: https://github.com/ctdltd/AlienSkies#linux

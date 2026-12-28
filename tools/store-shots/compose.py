"""Caption the raw Preview renders for Google Play: 8 phone screenshots and a feature graphic.

    python3 tools/store-shots/compose.py RAW_DIR OUT_DIR      (render.sh calls this)

Fonts: Inter Display if installed, else DejaVu Sans; set STORE_FONT_BOLD / STORE_FONT_MEDIUM to override.
"""
import os, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

SRC = Path(sys.argv[1]); OUT = Path(sys.argv[2]); OUT.mkdir(parents=True, exist_ok=True)

def _font(env, *paths):
    for p in [os.environ.get(env, "")] + list(paths):
        if p and Path(p).exists(): return p
    sys.exit(f"no font found; set {env}")

BOLD = _font("STORE_FONT_BOLD", "/usr/share/fonts/opentype/inter/InterDisplay-Bold.otf",
             "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "C:/Windows/Fonts/segoeuib.ttf")
MED = _font("STORE_FONT_MEDIUM", "/usr/share/fonts/opentype/inter/InterDisplay-Medium.otf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "C:/Windows/Fonts/segoeui.ttf")
GOLD, WHITE = (242, 201, 120), (236, 238, 242)

SHOTS = [
    ("moon",  "Stand on a moon",          "A giant planet fills the sky over Epsilon Eridani"),
    ("k16",   "Sunset on a two-star world", "Kepler-16 b's two suns sit side by side"),
    ("trap",  "Sister worlds overhead",   "The red sun of TRAPPIST-1, seen from planet e"),
    ("cyg",   "A black hole in your sky", "Cygnus X-1's glowing disk bends the starlight"),
    ("v404",  "An Einstein ring",         "Light from behind a black hole wraps into a ring"),
    ("omega", "Inside a star cluster",    "The sky from the heart of Omega Centauri"),
    ("acen",  "Our nearest neighbours",   "A second sun, Toliman, from Alpha Centauri"),
    ("vela",  "A spinning pulsar",        "The beams of the Vela pulsar sweep the sky"),
]

def fit(draw, text, path, size, width):
    while size > 20:
        f = ImageFont.truetype(path, size)
        if draw.textlength(text, font=f) <= width: return f
        size -= 2
    return ImageFont.truetype(path, size)

def shot(i, key, title, sub):
    im = Image.open(SRC / f"{key}.png").convert("RGB")
    W, H = im.size
    # dark gradient at the top for legibility
    grad = Image.new("L", (1, 520))
    for y in range(520): grad.putpixel((0, y), int(235 * (1 - y / 520) ** 1.6))
    shade = Image.new("RGB", (W, 520), (6, 10, 22))
    im.paste(shade, (0, 0), grad.resize((W, 520)))
    d = ImageDraw.Draw(im)
    ft = fit(d, title, BOLD, 96, W - 120); fs = fit(d, sub, MED, 46, W - 120)
    tw = d.textlength(title, font=ft); sw = d.textlength(sub, font=fs)
    d.text(((W - tw) / 2, 120), title, font=ft, fill=GOLD)
    d.text(((W - sw) / 2, 250), sub, font=fs, fill=WHITE)
    im.save(OUT / f"{i}-{key}.jpg", quality=92)

def feature():
    im = Image.open(SRC / "fg_moon.png").convert("RGB").resize((1024, 500), Image.LANCZOS)
    grad = Image.new("L", (1024, 1))
    for x in range(1024): grad.putpixel((x, 0), int(200 * max(0, 1 - x / 620) ** 1.3))
    im.paste(Image.new("RGB", (1024, 500), (4, 8, 18)), (0, 0), grad.resize((1024, 500)))
    d = ImageDraw.Draw(im)
    d.text((64, 150), "Alien Skies", font=ImageFont.truetype(BOLD, 92), fill=(245, 240, 230))
    d.text((68, 268), "Real night skies from other worlds", font=ImageFont.truetype(MED, 34), fill=GOLD)
    d.text((68, 318), "Live wallpaper · Screen saver", font=ImageFont.truetype(MED, 28), fill=(200, 206, 216))
    im.save(OUT / "feature-graphic.png")

for i, s in enumerate(SHOTS, 1): shot(i, *s)
feature()
print(sorted(p.name for p in OUT.iterdir()))

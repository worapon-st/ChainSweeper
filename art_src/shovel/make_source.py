"""Stand-in for ASSETBUILD.md §1 step 1: a smooth, shaded 'normal' shovel image at 1024x1024
on magenta. In the real pipeline this comes from an image generator or a painting."""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

S = 2048                      # draw at 2x, downsample to 1024 for smooth edges
OUT = Path(__file__).with_name("shovel_source.png")


def gradient(size, top, bottom, horizontal=False):
    w, h = size
    t = np.linspace(0, 1, w if horizontal else h)[None, :, None] if horizontal else \
        np.linspace(0, 1, h)[:, None, None]
    c = np.array(top, np.float32) * (1 - t) + np.array(bottom, np.float32) * t
    c = np.broadcast_to(c, (h, w, 3)).astype(np.uint8)
    return Image.fromarray(c)


def layer(mask, fill):
    img = Image.new("RGBA", mask.size, (0, 0, 0, 0))
    img.paste(fill, (0, 0), mask)
    return img


W, H = 900, 2400              # upright shovel canvas
cx = W // 2
art = Image.new("RGBA", (W, H), (0, 0, 0, 0))

# Grip: a D-handle in ivory with a soft shade.
grip = Image.new("L", (W, H), 0)
d = ImageDraw.Draw(grip)
d.rounded_rectangle((cx - 230, 40, cx + 230, 300), radius=110, fill=255)
d.rounded_rectangle((cx - 140, 120, cx + 140, 220), radius=50, fill=0)
d.rectangle((cx - 105, 260, cx + 105, 380), fill=255)
art.alpha_composite(layer(grip, gradient((W, H), (250, 246, 236), (170, 165, 155), horizontal=True)))

# Shaft: stone grey, rounded, lit from the left.
shaft = Image.new("L", (W, H), 0)
ImageDraw.Draw(shaft).rounded_rectangle((cx - 105, 340, cx + 105, 1500), radius=80, fill=255)
art.alpha_composite(layer(shaft, gradient((W, H), (110, 122, 135), (55, 64, 74), horizontal=True)))

# Collar where shaft meets blade.
collar = Image.new("L", (W, H), 0)
ImageDraw.Draw(collar).rounded_rectangle((cx - 120, 1420, cx + 120, 1560), radius=40, fill=255)
art.alpha_composite(layer(collar, gradient((W, H), (70, 80, 92), (40, 46, 54))))

# Blade: Chip blue spade (the item is a +Chips item, so blue is its meaning colour).
blade = Image.new("L", (W, H), 0)
ImageDraw.Draw(blade).polygon(
    [(cx - 330, 1520), (cx + 330, 1520), (cx + 360, 1900), (cx + 200, 2200),
     (cx, 2340), (cx - 200, 2200), (cx - 360, 1900)], fill=255)
blade = blade.filter(ImageFilter.GaussianBlur(6)).point(lambda v: 255 if v > 127 else 0)
art.alpha_composite(layer(blade, gradient((W, H), (60, 195, 255), (0, 120, 195))))

# Highlight streak and a centre ridge on the blade.
hl = Image.new("L", (W, H), 0)
ImageDraw.Draw(hl).polygon([(cx - 250, 1600), (cx - 150, 1600), (cx - 190, 2100), (cx - 260, 1950)], fill=170)
art.alpha_composite(layer(hl.filter(ImageFilter.GaussianBlur(20)), Image.new("RGB", (W, H), (240, 248, 255))))
ridge = Image.new("L", (W, H), 0)
ImageDraw.Draw(ridge).line([(cx, 1580), (cx, 2250)], fill=200, width=50)
art.alpha_composite(layer(ridge.filter(ImageFilter.GaussianBlur(8)), Image.new("RGB", (W, H), (0, 80, 135))))

# Tilt 45 degrees like an icon, fit it inside 28/32 of the canvas (room for the outline).
art = art.rotate(-45, resample=Image.BICUBIC, expand=True)
art = art.crop(art.getbbox())
fit = S * 28 // 32
scale = fit / max(art.size)
art = art.resize((round(art.width * scale), round(art.height * scale)), Image.LANCZOS)

canvas = Image.new("RGBA", (S, S), (255, 0, 255, 255))
canvas.alpha_composite(art, ((S - art.width) // 2, (S - art.height) // 2))
canvas.convert("RGB").resize((1024, 1024), Image.LANCZOS).save(OUT)
print(OUT)

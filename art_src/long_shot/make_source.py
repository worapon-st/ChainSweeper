"""Long Shot (+Chips item -> Chip blue). An arrow with a dotted trail. Stand-in source, 1024x1024 on magenta."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


chip_l, chip_d, ivory, ash, dark = (60, 185, 255), (0, 103, 168), (244, 241, 234), (140, 148, 156), (51, 60, 69)
cy = 1000
# Dotted trail behind the arrow (drawn pointing right, tilted at the end).
for x in (0, 400):
    put(lambda d, x=x: d.ellipse((x, cy - 140, x + 280, cy + 140), fill=255), ash)
# Fletching: two ivory feathers at the tail.
put(lambda d: d.polygon([(800, cy), (1000, cy), (880, cy - 330), (680, cy - 330)], fill=255), ivory)
put(lambda d: d.polygon([(800, cy), (1000, cy), (880, cy + 330), (680, cy + 330)], fill=255), ivory)
# Shaft.
put(lambda d: d.rounded_rectangle((760, cy - 125, 1600, cy + 125), 70, fill=255),
    gradient((N, N), chip_l, chip_d))
# Head.
put(lambda d: d.polygon([(1420, cy - 360), (2000, cy), (1420, cy + 360)], fill=255),
    gradient((N, N), chip_l, chip_d))

finish(art, Path(__file__).with_name("long_shot_source.png"), rotate=45)

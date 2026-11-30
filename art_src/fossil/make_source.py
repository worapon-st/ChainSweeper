"""Fossil (+Chips item -> stone with a Chip blue accent). An ammonite spiral. Stand-in source, 1024x1024 on magenta."""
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
ash, stone, stone_l, dark = (140, 148, 156), (74, 85, 96), (94, 107, 119), (51, 60, 69)
chip_l, chip_d, ivory = (60, 185, 255), (0, 103, 168), (244, 241, 234)
c = 1000
# Shell disc, lit from the top left.
put(lambda d: d.ellipse((60, 60, 1940, 1940), fill=255), gradient((N, N), (200, 205, 210), stone))
# Spiral groove: an Archimedean spiral, ~2.5 turns, thick dark line.
pts = []
for i in range(400):
    t = i / 399 * 2.0 * 2 * math.pi
    r = 150 + 370 * t / (2 * math.pi)
    pts.append((c + r * math.cos(t), c + r * math.sin(t)))
put(lambda d: d.line(pts, fill=255, width=170, joint="curve"), dark)
# Chip blue core where the spiral starts.
put(lambda d: d.ellipse((c - 200, c - 200, c + 200, c + 200), fill=255), gradient((N, N), chip_l, chip_d))

finish(art, Path(__file__).with_name("fossil_source.png"))

"""Scan (consumable -> Mint): a radar disc with a bold mint sweep over a 3x3 dot grid."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, ASH = (244, 241, 234), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
MINT = (95, 211, 154)
EMPTY = Image.new("L", (N, N), 0)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


# Radar disc: thick mint rim, stone face.
put(lambda d: d.ellipse((0, 0, 2000, 2000), fill=255), MINT)
face = mask(lambda d: d.ellipse((180, 180, 1820, 1820), fill=255))
art.alpha_composite(layer(face, gradient((N, N), STONE_L, STONE_D)))
# Sweep wedge (from 12 o'clock back to ~10:30), clipped to the face.
SWEEP = (270 - 95, 270)
wedge = mask(lambda d: d.pieslice((180, 180, 1820, 1820), SWEEP[0], SWEEP[1], fill=255))
art.alpha_composite(layer(Image.composite(wedge, EMPTY, face), MINT))
# Leading edge of the sweep: a bold ivory beam from the centre up.
put(lambda d: d.line([(1000, 1000), (1000, 180)], fill=255, width=190), IVORY)
# 3x3 dots: ivory where the sweep is, ash elsewhere.
for r in range(3):
    for c in range(3):
        x, y = 540 + c * 460, 540 + r * 460
        a = (math.degrees(math.atan2(y - 1000, x - 1000)) + 360) % 360
        lit = SWEEP[0] <= a <= SWEEP[1] or (r, c) == (1, 1)
        put(lambda d, x=x, y=y: d.ellipse((x - 145, y - 145, x + 145, y + 145), fill=255), IVORY if lit else ASH)
finish(art, Path(__file__).with_name("scan_source.png"))

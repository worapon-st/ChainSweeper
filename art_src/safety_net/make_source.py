"""Safety Net (utility -> Mint / Ash): a thick-mesh net slung between two posts."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
GOLD, GOLD_D, MINT = (245, 177, 67), (176, 122, 30), (95, 211, 154)
MULT, MULT_D, VIOLET, VIOLET_D = (254, 95, 85), (178, 58, 51), (142, 107, 216), (91, 63, 158)
SAND, SAND_D, WATER, WATER_L = (201, 166, 107), (158, 127, 69), (47, 111, 168), (111, 176, 232)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


def coin(cx, cy, r):
    """Gold coin: light-to-dark disc, a thick dark rim ring, a lit centre."""
    put(lambda d: d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=255), gradient((N, N), GOLD, GOLD_D))
    put(lambda d: d.ellipse((cx - r * 0.62, cy - r * 0.62, cx + r * 0.62, cy + r * 0.62), fill=255), GOLD_D)
    put(lambda d: d.ellipse((cx - r * 0.40, cy - r * 0.40, cx + r * 0.40, cy + r * 0.40), fill=255), GOLD)


def star(cx, cy, ro, ri, rot=-90):
    pts = []
    for i in range(10):
        r = ro if i % 2 == 0 else ri
        a = math.radians(rot + i * 36)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts

net = Image.new("L", (N, N), 0)
d = ImageDraw.Draw(net)
# Sagging net body: flat top, round bottom.
d.chord((260, 120, 1740, 1820), 0, 180, fill=255)
d.rectangle((260, 900, 1740, 970), fill=255)
d.rectangle((260, 700, 1740, 970), fill=255)
holes = Image.new("L", (N, N), 0)
hd = ImageDraw.Draw(holes)
for gx in range(4):
    for gy in range(3):
        x0 = 400 + gx * 330
        y0 = 860 + gy * 300
        hd.rounded_rectangle((x0, y0, x0 + 190, y0 + 160), 30, fill=255)
from PIL import ImageChops  # noqa: E402
mesh = ImageChops.subtract(net, holes)
art.alpha_composite(layer(mesh, gradient((N, N), MINT, (70, 170, 120))))
# Top rope and two posts.
put(lambda d: d.rounded_rectangle((160, 640, 1840, 820), 80, fill=255), gradient((N, N), (190, 196, 202), ASH))
put(lambda d: d.rounded_rectangle((80, 420, 300, 1500), 70, fill=255), gradient((N, N), STONE_L, STONE_D, horizontal=True))
put(lambda d: d.rounded_rectangle((1700, 420, 1920, 1500), 70, fill=255), gradient((N, N), STONE_L, STONE_D, horizontal=True))
finish(art, Path(__file__).with_name("safety_net_source.png"))

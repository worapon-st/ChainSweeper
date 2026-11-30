"""Golden Shovel (money item -> Gold): the shovel, all in gold. Drawn upright, tilted 45 degrees."""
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

W, H = 900, 2400
cx = W // 2
art = Image.new("RGBA", (W, H), (0, 0, 0, 0))


def m2(fn):
    m = Image.new("L", (W, H), 0)
    fn(ImageDraw.Draw(m))
    return m


def put2(fn, fill):
    art.alpha_composite(layer(m2(fn), fill))


def grip(d):
    d.rounded_rectangle((cx - 230, 40, cx + 230, 300), radius=110, fill=255)
    d.rounded_rectangle((cx - 140, 120, cx + 140, 220), radius=50, fill=0)
    d.rectangle((cx - 105, 260, cx + 105, 380), fill=255)


put2(grip, gradient((W, H), IVORY, PAPER, horizontal=True))
put2(lambda d: d.rounded_rectangle((cx - 105, 340, cx + 105, 1500), radius=80, fill=255), gradient((W, H), GOLD, GOLD_D, horizontal=True))
put2(lambda d: d.rounded_rectangle((cx - 120, 1420, cx + 120, 1560), radius=40, fill=255), GOLD_D)
put2(lambda d: d.polygon([(cx - 330, 1520), (cx + 330, 1520), (cx + 360, 1900), (cx + 200, 2200),
                          (cx, 2340), (cx - 200, 2200), (cx - 360, 1900)], fill=255), gradient((W, H), GOLD, GOLD_D))
put2(lambda d: d.polygon([(cx - 250, 1600), (cx - 120, 1600), (cx - 170, 2100), (cx - 260, 1950)], fill=255), (252, 232, 190))
put2(lambda d: d.line([(cx + 40, 1600), (cx + 40, 2200)], fill=255, width=60), GOLD_D)
finish(art, Path(__file__).with_name("golden_shovel_source.png"), rotate=-45)

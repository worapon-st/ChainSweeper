"""Full House (+Mult item -> Mult red). A fan of three playing cards. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, ivory, paper, ash = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200), (140, 148, 156)
W, H = 720, 1100


def card(pip):
    c = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    m = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, W - 1, H - 1), 90, fill=255)
    c.alpha_composite(layer(m, ash))
    m2 = Image.new("L", (W, H), 0)
    ImageDraw.Draw(m2).rounded_rectangle((60, 60, W - 61, H - 61), 60, fill=255)
    c.alpha_composite(layer(m2, gradient((W, H), ivory, paper)))
    # Diamond pip near the top so it shows when the cards overlap.
    p = Image.new("L", (W, H), 0)
    s = 260 if pip else 190
    y = 330
    ImageDraw.Draw(p).polygon([(W // 2, y - s), (W // 2 + s * 0.72, y), (W // 2, y + s), (W // 2 - s * 0.72, y)], fill=255)
    c.alpha_composite(layer(p, gradient((W, H), mult_l, mult_d)))
    return c


# Fan: every card turns about one pivot below the stack.
for ang, big in ((30, False), (-30, False), (0, True)):
    full = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    full.alpha_composite(card(big), (1000 - W // 2, 500))
    art.alpha_composite(full.rotate(ang, resample=Image.BICUBIC, center=(1000, 1900)))

finish(art, Path(__file__).with_name("full_house_source.png"))

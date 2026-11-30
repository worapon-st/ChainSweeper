"""Steady Hand (+Mult item -> Mult red). An open hand with a Mult red cuff. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, ivory, paper = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200)
hand = mask(lambda d: (
    d.rounded_rectangle((520, 820, 1600, 1640), 260, fill=255),                                   # palm
    [d.rounded_rectangle((x, top, x + 210, 1100), 105, fill=255)
     for x, top in ((520, 300), (870, 120), (1220, 170), (1570, 420))],                           # fingers
    d.line([(620, 1450), (250, 900)], fill=255, width=260),                                       # thumb
    d.ellipse((120, 770, 380, 1030), fill=255)))
art.alpha_composite(layer(hand, gradient((N, N), ivory, paper, horizontal=True)))
# Cuff.
put(lambda d: d.rounded_rectangle((480, 1600, 1640, 1980), 80, fill=255), gradient((N, N), mult_l, mult_d))

finish(art, Path(__file__).with_name("steady_hand_source.png"))

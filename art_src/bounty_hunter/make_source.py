"""Bounty Hunter (+Mult item -> paper poster with a Mult red mark). A wanted poster. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, paper, paper_alt, ash, dark = (255, 110, 100), (178, 58, 51), (220, 214, 200), (211, 205, 190), (140, 148, 156), (51, 60, 69)
# Poster sheet.
put(lambda d: d.rectangle((250, 0, 1750, 2000), fill=255), gradient((N, N), (244, 241, 234), paper_alt))
# Header bar (the "WANTED" line).
put(lambda d: d.rectangle((420, 170, 1580, 400), fill=255), dark)
# Portrait box with a big Mult red X over it.
put(lambda d: d.rectangle((480, 560, 1520, 1460), fill=255), ash)
put(lambda d: (d.line([(540, 620), (1460, 1400)], fill=255, width=230),
               d.line([(1460, 620), (540, 1400)], fill=255, width=230)), gradient((N, N), mult_l, mult_d))
# Reward line.
put(lambda d: d.rectangle((420, 1620, 1580, 1800), fill=255), ash)

finish(art, Path(__file__).with_name("bounty_hunter_source.png"))

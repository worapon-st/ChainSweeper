"""Tuning Fork (utility item -> ivory / ash metal, mint ring). A tuning fork. Stand-in source, 1024x1024 on magenta."""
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
ivory, ash, stone, dark, mint = (244, 241, 234), (140, 148, 156), (74, 85, 96), (51, 60, 69), (95, 211, 154)
cx = 1000
metal = gradient((N, N), ivory, ash)
# U: two prongs joined by a round bottom.
fork = mask(lambda d: (d.ellipse((cx - 420, 700, cx + 420, 1540), fill=255),
                       d.rectangle((cx - 420, 0, cx - 220, 1120), fill=255),
                       d.rectangle((cx + 220, 0, cx + 420, 1120), fill=255)))
fork.paste(0, (0, 0), mask(lambda d: (d.ellipse((cx - 220, 900, cx + 220, 1340), fill=255),
                                      d.rectangle((cx - 220, 0, cx + 220, 1120), fill=255))))
art.alpha_composite(layer(fork, metal))
# Stem and ball foot.
put(lambda d: d.rectangle((cx - 110, 1480, cx + 110, 1880), fill=255), metal)
put(lambda d: d.ellipse((cx - 170, 1760, cx + 170, 2000), fill=255), ash)
# Mint hum ring on the prongs.
put(lambda d: d.rectangle((cx - 440, 240, cx + 440, 400), fill=255), mint)
art.paste((0, 0, 0, 0), (cx - 220, 240, cx + 220, 401))

finish(art, Path(__file__).with_name("tuning_fork_source.png"))

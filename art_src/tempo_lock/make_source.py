"""Tempo Lock (utility item -> stone / ivory, mint accent). A padlock with a clock face. Stand-in source, 1024x1024 on magenta."""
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
ivory, paper, ash, stone, stone_l, dark, mint = (244, 241, 234), (220, 214, 200), (140, 148, 156), (74, 85, 96), (94, 107, 119), (51, 60, 69), (95, 211, 154)
cx = 1000
# Shackle: thick ring, lower half hidden by the body.
put(lambda d: d.ellipse((cx - 560, 0, cx + 560, 1120), fill=255), gradient((N, N), ivory, ash, horizontal=True))
art.paste((0, 0, 0, 0), (cx - 340, 220, cx + 340, 1000), mask(lambda d: d.ellipse((cx - 340, 220, cx + 340, 900), fill=255)).crop((cx - 340, 220, cx + 340, 1000)))
art.paste((0, 0, 0, 0), (cx - 340, 560, cx + 340, 1000))
# Body.
put(lambda d: d.rounded_rectangle((120, 820, 1880, 2000), 160, fill=255), gradient((N, N), stone_l, dark))
# Clock face with mint hands.
put(lambda d: d.ellipse((cx - 430, 980, cx + 430, 1840), fill=255), gradient((N, N), ivory, paper))
put(lambda d: d.line([(cx, 1410), (cx, 1130)], fill=255, width=140), mint)
put(lambda d: d.line([(cx, 1410), (cx + 230, 1410)], fill=255, width=140), mint)
put(lambda d: d.ellipse((cx - 90, 1320, cx + 90, 1500), fill=255), dark)

finish(art, Path(__file__).with_name("tempo_lock_source.png"))

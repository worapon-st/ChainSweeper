"""Ledger (money item -> Gold). An open account book. Stand-in source, 1024x1024 on magenta."""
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
gold_l, gold_d, ivory, paper, ash, dark = (250, 190, 90), (176, 122, 30), (244, 241, 234), (220, 214, 200), (140, 148, 156), (51, 60, 69)
# Gold cover peeking out under the pages.
put(lambda d: d.polygon([(0, 500), (1000, 640), (2000, 500), (2000, 1720), (1000, 1880), (0, 1720)], fill=255),
    gradient((N, N), gold_l, gold_d))
# Two pages, the right one a touch darker.
put(lambda d: d.polygon([(130, 360), (960, 480), (960, 1700), (130, 1580)], fill=255), gradient((N, N), ivory, paper))
put(lambda d: d.polygon([(1040, 480), (1870, 360), (1870, 1580), (1040, 1700)], fill=255), paper)
# Account lines: thick ash rows; the last row on the right is a gold total.
for i, y in enumerate((700, 1000, 1300)):
    put(lambda d, y=y: d.line([(280, y), (820, y + 80)], fill=255, width=140), ash)
    put(lambda d, y=y, i=i: d.line([(1180, y + 80), (1720, y)], fill=255, width=140), gold_d if i == 2 else ash)
# Spine.
put(lambda d: d.rectangle((950, 460, 1050, 1760), fill=255), gold_d)

finish(art, Path(__file__).with_name("ledger_source.png"))

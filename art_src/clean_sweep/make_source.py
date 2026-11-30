"""Clean Sweep (+Chips item -> Chip blue). A broom. Stand-in source, 1024x1024 on magenta."""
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


chip_l, chip_d, ivory, ash, dark = (60, 185, 255), (0, 103, 168), (244, 241, 234), (140, 148, 156), (51, 60, 69)
cx = 1000
# Handle: ivory to ash, lit from the left.
put(lambda d: d.rounded_rectangle((cx - 100, 0, cx + 100, 1150), 90, fill=255),
    gradient((N, N), ivory, ash, horizontal=True))
# Bristles: a flared fan in Chip blue.
put(lambda d: d.polygon([(cx - 280, 1150), (cx + 280, 1150), (cx + 620, 2000), (cx - 620, 2000)], fill=255),
    gradient((N, N), chip_l, (0, 130, 210)))
# Two dark grooves between bristle bunches.
for s in (-1, 1):
    put(lambda d, s=s: d.line([(cx + s * 110, 1330), (cx + s * 300, 1900)], fill=255, width=130), chip_d)
# Binding band.
put(lambda d: d.rounded_rectangle((cx - 330, 1080, cx + 330, 1300), 50, fill=255), dark)

finish(art, Path(__file__).with_name("clean_sweep_source.png"), rotate=-45)

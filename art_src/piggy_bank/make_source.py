"""Piggy Bank (money item -> Gold). Stand-in source image, 1024x1024 on magenta."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
gold_light, gold_dark, slot = (250, 190, 90), (176, 122, 30), (50, 58, 68)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


# Legs (behind the body).
for x in (480, 760, 1160, 1420):
    art.alpha_composite(layer(mask(lambda d, x=x: d.rounded_rectangle((x, 1300, x + 190, 1640), 50, fill=255)),
                              gold_dark))
# Tail nub.
art.alpha_composite(layer(mask(lambda d: d.ellipse((150, 820, 360, 1030), fill=255)), gold_dark))
# Ear.
art.alpha_composite(layer(mask(lambda d: d.polygon([(1180, 640), (1420, 360), (1480, 700)], fill=255)), gold_dark))
# Body, lit from the top.
art.alpha_composite(layer(mask(lambda d: d.ellipse((260, 560, 1700, 1480), fill=255)),
                          gradient((N, N), gold_light, gold_dark)))
# Snout.
art.alpha_composite(layer(mask(lambda d: d.rounded_rectangle((1580, 860, 1860, 1180), 90, fill=255)), gold_dark))
art.alpha_composite(layer(mask(lambda d: d.ellipse((1680, 960, 1760, 1080), fill=255)), slot))
# Eye.
art.alpha_composite(layer(mask(lambda d: d.ellipse((1340, 800, 1470, 930), fill=255)), slot))
# Coin slot on the back.
art.alpha_composite(layer(mask(lambda d: d.rounded_rectangle((760, 600, 1160, 690), 40, fill=255)), slot))
# Highlight on the body.
art.alpha_composite(layer(mask(lambda d: d.ellipse((480, 720, 860, 900), fill=255)), (252, 232, 190)))

finish(art, Path(__file__).with_name("piggy_bank_source.png"))

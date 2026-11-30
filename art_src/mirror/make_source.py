"""Mirror (utility -> Ivory / Paper frame, Ash glass): a tall oval standing mirror with a shine stripe."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


# Stand: a neck and a wide foot under the oval.
put(lambda d: d.rectangle((880, 1500, 1120, 1800), fill=255), gradient((N, N), STONE_L, STONE_D, horizontal=True))
put(lambda d: d.rounded_rectangle((520, 1740, 1480, 1960), 90, fill=255), gradient((N, N), STONE_L, STONE_D, horizontal=True))
# Crest knob on top of the frame.
put(lambda d: d.ellipse((840, 0, 1160, 320), fill=255), gradient((N, N), IVORY, PAPER))
# Thick ivory frame (tall oval), dark inner ring, light glass.
put(lambda d: d.ellipse((380, 140, 1620, 1640), fill=255), gradient((N, N), IVORY, PAPER, horizontal=True))
put(lambda d: d.ellipse((560, 320, 1440, 1460), fill=255), STONE_D)
glass = mask(lambda d: d.ellipse((660, 420, 1340, 1360), fill=255))
art.alpha_composite(layer(glass, gradient((N, N), STONE_L, ASH)))
# Diagonal shine stripe, clipped to the glass.
stripe = mask(lambda d: d.polygon([(560, 1000), (1100, 380), (1300, 380), (560, 1240)], fill=255))
art.alpha_composite(layer(Image.composite(stripe, Image.new("L", (N, N), 0), glass), IVORY))
finish(art, Path(__file__).with_name("mirror_source.png"))

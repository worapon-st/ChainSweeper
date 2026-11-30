"""Twin Engines (utility -> Ivory / Ash / Stone, Mint flame): two jet engines seen from the side, one above the other."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
MINT = (95, 211, 154)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


# Strut joining the two engines.
put(lambda d: d.rectangle((640, 500, 880, 1500), fill=255), STONE_D)


def engine(cy, h=300):
    # Mint exhaust flame out the back (right).
    put(lambda d: d.polygon([(1500, cy - 260), (2000, cy), (1500, cy + 260)], fill=255), MINT)
    # Exhaust cone.
    put(lambda d: d.polygon([(1300, cy - h + 40), (1660, cy - 170), (1660, cy + 170), (1300, cy + h - 40)], fill=255),
        gradient((N, N), STONE_L, STONE_D))
    # Nacelle body: a capsule, lit from the top.
    body = mask(lambda d: d.rounded_rectangle((60, cy - h, 1380, cy + h), h, fill=255))
    shade = Image.new("RGB", (N, N))
    shade.paste(gradient((N, 2 * h), IVORY, ASH), (0, cy - h))  # same shading on both engines
    art.alpha_composite(layer(body, shade))
    # Dark intake at the front (left) with a paper spinner.
    put(lambda d: d.ellipse((60, cy - h, 380, cy + h), fill=255), STONE_D)
    put(lambda d: d.ellipse((150, cy - 120, 390, cy + 120), fill=255), PAPER)
    # A stone band around the middle.
    put(lambda d: d.rectangle((900, cy - h, 1040, cy + h), fill=255), STONE)


for cy in (500, 1500):
    engine(cy)
finish(art, Path(__file__).with_name("twin_engines_source.png"))

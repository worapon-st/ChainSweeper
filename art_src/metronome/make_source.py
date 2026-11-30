"""Metronome (+Mult item -> Mult red). Stand-in source image, 1024x1024 on magenta."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


# Plinth.
art.alpha_composite(layer(mask(lambda d: d.rounded_rectangle((180, 1700, 1820, 1960), 60, fill=255)),
                          gradient((N, N), (190, 70, 62), (120, 40, 36))))
# Pyramid body, lit from the left.
art.alpha_composite(layer(mask(lambda d: d.polygon([(330, 1760), (1670, 1760), (1220, 160), (780, 160)], fill=255)),
                          gradient((N, N), (255, 120, 110), (170, 52, 46), horizontal=True)))
# Ivory face plate.
art.alpha_composite(layer(mask(lambda d: d.polygon([(560, 1600), (1440, 1600), (1150, 420), (850, 420)], fill=255)),
                          gradient((N, N), (248, 244, 236), (205, 198, 184))))
# Swinging arm (thick) and its pivot.
art.alpha_composite(layer(mask(lambda d: d.line([(1000, 1480), (1330, 300)], fill=255, width=190)), (50, 58, 68)))
art.alpha_composite(layer(mask(lambda d: d.ellipse((900, 1380, 1100, 1580), fill=255)), (50, 58, 68)))
# Sliding weight on the arm, Mult red.
art.alpha_composite(layer(mask(lambda d: d.polygon([(1120, 640), (1380, 710), (1320, 930), (1060, 860)], fill=255)),
                          (230, 70, 62)))

finish(art, Path(__file__).with_name("metronome_source.png"))

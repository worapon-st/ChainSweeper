"""Shared helpers for the stand-in source images (ASSETBUILD.md §1 step 1)."""
import numpy as np
from PIL import Image

S = 2048  # draw at 2x, downsample to 1024 for smooth edges


def gradient(size, a, b, horizontal=False):
    w, h = size
    t = np.linspace(0, 1, w)[None, :, None] if horizontal else np.linspace(0, 1, h)[:, None, None]
    c = np.array(a, np.float32) * (1 - t) + np.array(b, np.float32) * t
    return Image.fromarray(np.broadcast_to(c, (h, w, 3)).astype(np.uint8))


def layer(mask, fill):
    """fill (an RGB image or colour tuple) cut to mask."""
    if isinstance(fill, tuple):
        fill = Image.new("RGB", mask.size, fill)
    img = Image.new("RGBA", mask.size, (0, 0, 0, 0))
    img.paste(fill, (0, 0), mask)
    return img


def finish(art, out, fit_px=28, rotate=0):
    """Rotate, fit inside fit_px/32 of the canvas (room for the outline), put on magenta, save 1024."""
    if rotate:
        art = art.rotate(rotate, resample=Image.BICUBIC, expand=True)
    art = art.crop(art.getbbox())
    scale = S * fit_px // 32 / max(art.size)
    art = art.resize((round(art.width * scale), round(art.height * scale)), Image.LANCZOS)
    canvas = Image.new("RGBA", (S, S), (255, 0, 255, 255))
    canvas.alpha_composite(art, ((S - art.width) // 2, (S - art.height) // 2))
    canvas.convert("RGB").resize((1024, 1024), Image.LANCZOS).save(out)
    print(out)

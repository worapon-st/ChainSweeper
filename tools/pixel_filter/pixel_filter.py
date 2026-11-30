"""Pixel-art filter for CHAIN SWEEP art (ASSETBUILD.md §1, steps 2-5 + 7).

normal image (magenta background) -> palette snap + majority downsample (or box average)
-> hard alpha
-> remove orphan pixels -> 1 px outer outline -> PNG (+ optional preview sheet).

Usage:
  python pixel_filter.py --in source.png --out shovel.png --size 32 [--preview preview.png]
"""
from __future__ import annotations

import argparse

import numpy as np
from PIL import Image

# ARTSTYLE §3 palette (full set; the item-icon group may use all of it).
PALETTE = {
    "felt_dark": "14211F", "felt_light": "1F3430", "felt_glow": "2A4A43",
    "panel": "1A1F24", "panel_edge": "2E363E",
    "stone": "4A5560", "stone_dark": "333C45", "stone_light": "5E6B77",
    "paper": "DCD6C8", "paper_alt": "D3CDBE",
    "ivory": "F4F1EA", "ash": "8C949C",
    "chip": "009DFF", "chip_dark": "0067A8",
    "mult": "FE5F55", "mult_dark": "B23A33",
    "gold": "F5B143", "gold_dark": "B07A1E",
    "violet": "8E6BD8", "violet_dark": "5B3F9E",
    "mint": "5FD39A", "heart": "FF4D6D",
    # Environment colours (Palette.cs, ARTSTYLE §4.2) for event-synergy icons.
    "sand": "C9A66B", "sand_dark": "9E7F45", "water": "2F6FA8", "water_light": "6FB0E8",
    "panel_shadow": "0F1215",
}


def hex_rgb(h: str) -> tuple[int, int, int]:
    return int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)


def key_magenta(rgba: np.ndarray, tol: float) -> np.ndarray:
    """Step 4 (done first so magenta never bleeds into the average): magenta -> alpha 0."""
    rgb = rgba[..., :3].astype(np.float32)
    dist = np.sqrt(((rgb - np.array([255, 0, 255], np.float32)) ** 2).sum(-1))
    out = rgba.copy()
    out[..., 3] = np.where(dist < tol, 0, rgba[..., 3])
    return out


def box_downsample(rgba: np.ndarray, size: int) -> tuple[np.ndarray, np.ndarray]:
    """Step 2: average each block. Colour is averaged over opaque pixels only."""
    h, w = rgba.shape[:2]
    if h % size or w % size:
        raise SystemExit(f"source {w}x{h} is not a whole multiple of {size}")
    f = h // size
    blocks = rgba.reshape(size, f, size, f, 4).astype(np.float32)
    a = blocks[..., 3] / 255.0
    cover = a.mean(axis=(1, 3))
    wsum = a.sum(axis=(1, 3))[..., None]
    rgb = (blocks[..., :3] * a[..., None]).sum(axis=(1, 3)) / np.maximum(wsum, 1e-6)
    return rgb, cover


def palette_array(names: list[str]) -> np.ndarray:
    return np.array([hex_rgb(PALETTE[n]) for n in names], np.float32)


def nearest_index(rgb: np.ndarray, pal: np.ndarray) -> np.ndarray:
    """Index of the nearest palette colour (luminance-weighted RGB distance, no dither)."""
    weights = np.array([0.30, 0.59, 0.11], np.float32) * 3
    d = (((rgb[..., None, :].astype(np.float32) - pal) ** 2) * weights).sum(-1)
    return d.argmin(-1)


def quantize(rgb: np.ndarray, names: list[str]) -> np.ndarray:
    """Step 3 for --downsample box: average first, then snap to the palette."""
    pal = palette_array(names)
    return pal[nearest_index(rgb, pal)].astype(np.uint8)


def mode_downsample(rgba: np.ndarray, size: int, names: list[str]) -> tuple[np.ndarray, np.ndarray]:
    """Steps 2+3 for --downsample mode: snap every source pixel to the palette, then each block
    takes its most common colour among opaque pixels. Keeps edges crisp: two neighbouring
    colours never average into a third one (the grey specks box mode makes)."""
    h, w = rgba.shape[:2]
    if h % size or w % size:
        raise SystemExit(f"source {w}x{h} is not a whole multiple of {size}")
    f = h // size
    pal = palette_array(names)
    idx = nearest_index(rgba[..., :3], pal)
    opaque = rgba[..., 3] >= 128
    block = (np.arange(h) // f)[:, None] * size + (np.arange(w) // f)[None, :]
    counts = np.bincount((block * len(pal) + idx)[opaque], minlength=size * size * len(pal))
    best = counts.reshape(size, size, len(pal)).argmax(-1)
    cover = opaque.reshape(size, f, size, f).mean(axis=(1, 3))
    return pal[best].astype(np.uint8), cover


def remove_orphans(mask: np.ndarray) -> np.ndarray:
    """Step 6 (automatic part): drop opaque pixels with no opaque 4-neighbour."""
    p = np.pad(mask, 1)
    n = p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    return mask & n


def outline(mask: np.ndarray) -> np.ndarray:
    """Step 5: transparent pixels touching an opaque one (4-neighbour)."""
    p = np.pad(mask, 1)
    n = p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    return n & ~mask


def run(src: str, dst: str, size: int, palette: list[str], outline_hex: str | None,
        alpha_threshold: float, key_tol: float, downsample: str = "mode") -> Image.Image:
    rgba = np.array(Image.open(src).convert("RGBA"))
    rgba = key_magenta(rgba, key_tol)
    if downsample == "mode":
        colours, cover = mode_downsample(rgba, size, palette)
    else:
        rgb, cover = box_downsample(rgba, size)
        colours = quantize(rgb, palette)
    mask = remove_orphans(cover >= alpha_threshold)
    out = np.zeros((size, size, 4), np.uint8)
    out[..., :3] = colours
    out[..., 3] = np.where(mask, 255, 0)
    if outline_hex:
        ring = outline(mask)
        out[ring, :3] = hex_rgb(outline_hex)
        out[ring, 3] = 255
    out[out[..., 3] == 0, :3] = 0
    img = Image.fromarray(out)
    img.save(dst, optimize=True)
    return img


def preview(src: str, sprite: Image.Image, dst: str) -> None:
    """Side by side: source | x8 sprite | x2 on a panel | x1 on a panel (in-game sizes)."""
    bg = hex_rgb(PALETTE["felt_dark"])
    panel = hex_rgb(PALETTE["panel"])
    s = sprite.size[0]
    cell = s * 8
    gap = 16
    sheet = Image.new("RGB", (cell * 2 + s * 2 + s + gap * 5, cell + gap * 2), bg)
    source = Image.open(src).convert("RGB").resize((cell, cell), Image.LANCZOS)
    sheet.paste(source, (gap, gap))
    big = sprite.resize((cell, cell), Image.NEAREST)
    x = gap * 2 + cell
    sheet.paste(Image.new("RGB", (cell, cell), panel), (x, gap))
    sheet.paste(big, (x, gap), big)
    x += cell + gap
    x2 = sprite.resize((s * 2, s * 2), Image.NEAREST)
    sheet.paste(Image.new("RGB", (s * 2 + 8, s * 2 + 8), panel), (x - 4, gap - 4))
    sheet.paste(x2, (x, gap), x2)
    x += s * 2 + gap
    sheet.paste(Image.new("RGB", (s + 8, s + 8), panel), (x - 4, gap - 4))
    sheet.paste(sprite, (x, gap), sprite)
    sheet.save(dst)


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--in", dest="src", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--size", type=int, default=32)
    ap.add_argument("--palette", default=",".join(PALETTE), help="comma list of ARTSTYLE colour names")
    ap.add_argument("--outline", default=PALETTE["panel"], help="hex colour, or 'none'")
    ap.add_argument("--alpha-threshold", type=float, default=0.5)
    ap.add_argument("--key-tolerance", type=float, default=120.0)
    ap.add_argument("--downsample", choices=["mode", "box"], default="mode",
                    help="mode = most common palette colour per block (crisp, default); box = average")
    ap.add_argument("--preview")
    a = ap.parse_args()
    names = [n.strip() for n in a.palette.split(",") if n.strip()]
    unknown = [n for n in names if n not in PALETTE]
    if unknown:
        raise SystemExit(f"unknown palette names: {unknown}")
    sprite = run(a.src, a.out, a.size, names, None if a.outline == "none" else a.outline,
                 a.alpha_threshold, a.key_tolerance, a.downsample)
    if a.preview:
        preview(a.src, sprite, a.preview)


if __name__ == "__main__":
    main()

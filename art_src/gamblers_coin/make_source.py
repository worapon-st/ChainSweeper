"""Gamblers Coin (xMult item -> ash/stone coin, red + violet faces). A coin mid-flip. 1024x1024 on magenta."""
import math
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


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


MULT, MULT_D = (254, 95, 85), (178, 58, 51)
VIOLET, VIOLET_D = (142, 107, 216), (91, 63, 158)
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
CHIP, CHIP_D = (0, 157, 255), (0, 103, 168)
GOLD, GOLD_D = (245, 177, 67), (176, 122, 30)
MINT = (95, 211, 154)
WATER, WATER_L = (47, 111, 168), (111, 176, 232)
SAND, SAND_D = (201, 166, 107), (158, 127, 69)
coin = Image.new("RGBA", (N, N), (0, 0, 0, 0))
# Coin seen at an angle: edge thickness (stone), rim (ash), face split red / violet.
coin.alpha_composite(layer(mask(lambda d: d.ellipse((300, 580, 1800, 1580), fill=255)), STONE_D))
coin.alpha_composite(layer(mask(lambda d: d.ellipse((200, 440, 1700, 1440), fill=255)), gradient((N, N), ASH, STONE)))
face = mask(lambda d: d.ellipse((420, 600, 1480, 1280), fill=255))
left, right = face.copy(), face.copy()
ImageDraw.Draw(left).rectangle((950, 0, N, N), fill=0)
ImageDraw.Draw(right).rectangle((0, 0, 950, N), fill=0)
coin.alpha_composite(layer(left, MULT))
coin.alpha_composite(layer(right, VIOLET))
art.alpha_composite(coin.rotate(25, resample=Image.BICUBIC))


finish(art, Path(__file__).with_name("gamblers_coin_source.png"))

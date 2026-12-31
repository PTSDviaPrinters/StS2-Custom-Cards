"""Generates the plain Steam Workshop cover for John Colton's Cardpack (flat color + plain text)."""
from PIL import Image, ImageDraw, ImageFont
import os

FONTS = "C:/Windows/Fonts"
ARIAL = os.path.join(FONTS, "arial.ttf")

BG = (30, 33, 38)
TEXT = (235, 235, 235)
SUBTEXT = (150, 155, 165)


def make_cover(size=512):
    img = Image.new("RGB", (size, size), BG)
    d = ImageDraw.Draw(img)

    title_font = ImageFont.truetype(ARIAL, 34)
    sub_font = ImageFont.truetype(ARIAL, 18)

    title = "John Colton's Cardpack"
    sub = "Slay the Spire 2"

    ty = size / 2 - 30
    d.text((size / 2 - d.textlength(title, font=title_font) / 2, ty), title, font=title_font, fill=TEXT)
    d.text((size / 2 - d.textlength(sub, font=sub_font) / 2, ty + 52), sub, font=sub_font, fill=SUBTEXT)
    return img


if __name__ == "__main__":
    out_dir = os.path.dirname(os.path.abspath(__file__))
    cover = make_cover(512)
    cover.save(os.path.join(out_dir, "image.png"), optimize=True)
    p = os.path.join(out_dir, "image.png")
    print(p, os.path.getsize(p), "bytes", Image.open(p).size)

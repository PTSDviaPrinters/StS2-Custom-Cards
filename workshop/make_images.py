"""Generates the Steam Workshop cover image + gallery preview for John Colton's Cardpack."""
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import math, os

FONTS = "C:/Windows/Fonts"
GEORGIA_B = os.path.join(FONTS, "georgiab.ttf")
GEORGIA_I = os.path.join(FONTS, "georgiai.ttf")
BAHN = os.path.join(FONTS, "bahnschrift.ttf")
CONSOLA_B = os.path.join(FONTS, "consolab.ttf")

BG_TOP = (14, 20, 27)
BG_BOT = (26, 42, 52)
GOLD = (232, 197, 106)
GOLD_DIM = (168, 138, 70)
PALE = (206, 216, 222)
DIM = (128, 146, 158)


def gradient(w, h, top, bot):
    img = Image.new("RGB", (w, h), top)
    px = img.load()
    for y in range(h):
        t = y / max(1, h - 1)
        t = t ** 0.85
        r = int(top[0] + (bot[0] - top[0]) * t)
        g = int(top[1] + (bot[1] - top[1]) * t)
        b = int(top[2] + (bot[2] - top[2]) * t)
        for x in range(w):
            px[x, y] = (r, g, b)
    return img


def vignette(img, strength=0.55):
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(mask)
    cx, cy = w / 2, h / 2
    maxd = math.hypot(cx, cy)
    px = mask.load()
    for y in range(h):
        for x in range(w):
            d_norm = math.hypot(x - cx, y - cy) / maxd
            px[x, y] = int(255 * min(1.0, (d_norm ** 2) * strength * 1.9))
    black = Image.new("RGB", (w, h), (0, 0, 0))
    return Image.composite(black, img, mask)


def rounded(draw, box, r, **kw):
    draw.rounded_rectangle(box, radius=r, **kw)


def card_shape(draw, cx, cy, w, h, angle, fill, outline, width, alpha_fill=None):
    """Draws a rotated rounded rect (via a temp RGBA layer)."""
    layer = Image.new("RGBA", (w + 8, h + 8), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rounded_rectangle((4, 4, w + 4, h + 4), radius=int(w * 0.11),
                        fill=fill, outline=outline, width=width)
    layer = layer.rotate(angle, expand=True, resample=Image.BICUBIC)
    return layer, (int(cx - layer.width / 2), int(cy - layer.height / 2))


def spaced(draw, xy, text, font, fill, tracking=0, anchor_center=True):
    """Draw text with letter spacing. Returns total width."""
    widths = [draw.textlength(ch, font=font) for ch in text]
    total = sum(widths) + tracking * (len(text) - 1)
    x, y = xy
    if anchor_center:
        x -= total / 2
    for ch, w in zip(text, widths):
        draw.text((x, y), ch, font=font, fill=fill)
        x += w + tracking
    return total


def make_cover(size=512):
    img = gradient(size, size, BG_TOP, BG_BOT)

    # faint diagonal sheen bands
    sheen = Image.new("L", (size, size), 0)
    sd = ImageDraw.Draw(sheen)
    for i in range(-size, size * 2, 64):
        sd.polygon([(i, 0), (i + 26, 0), (i + 26 - size, size), (i - size, size)], fill=10)
    sheen = sheen.filter(ImageFilter.GaussianBlur(12))
    img = Image.composite(Image.new("RGB", (size, size), (120, 190, 200)), img, sheen.point(lambda v: v // 2))

    img = vignette(img, 0.6)
    base = img.convert("RGBA")

    # ---- two card silhouettes ----
    for (cx, cy, ang, fill, out) in [
        (size * 0.5 - 62, size * 0.635, 12, (18, 26, 33, 235), (96, 84, 44, 255)),
        (size * 0.5 + 62, size * 0.635, -12, (22, 32, 40, 235), (140, 118, 58, 255)),
    ]:
        layer, pos = card_shape(None, cx, cy, 118, 172, ang, fill, out, 2)
        base.alpha_composite(layer, pos)

    # card sigils: a broom-ish sweep (three wavering lines) on the left, chain/status on the right
    d = ImageDraw.Draw(base)
    # left card: sweep lines
    for k, off in enumerate((-16, 0, 16)):
        d.arc((size * 0.5 - 108 + off, size * 0.56 + off * 0.4,
               size * 0.5 - 30 + off, size * 0.70 + off * 0.4), 200, 340,
              fill=(232, 197, 106, 190), width=3)
    # right card: a broken-link / burden glyph (two rings + link)
    d.arc((size * 0.5 + 34, size * 0.60, size * 0.5 + 78, size * 0.64), 0, 360,
          fill=(232, 197, 106, 190), width=3)
    d.arc((size * 0.5 + 58, size * 0.61, size * 0.5 + 102, size * 0.65), 0, 360,
          fill=(232, 197, 106, 190), width=3)
    d.line((size * 0.5 + 76, size * 0.63, size * 0.5 + 86, size * 0.63), fill=(232, 197, 106, 220), width=3)

    d = ImageDraw.Draw(base)

    # ---- text ----
    f_kicker = ImageFont.truetype(BAHN, 21)
    f_sub = ImageFont.truetype(GEORGIA_I, 24)
    f_foot = ImageFont.truetype(BAHN, 18)

    # fit the title inside the frame: shrink until it leaves a margin
    title_px = 80
    max_w = size * 0.78
    while True:
        f_title = ImageFont.truetype(GEORGIA_B, title_px)
        tw = sum(d.textlength(ch, font=f_title) for ch in "CARDPACK") + 1 * 7
        if tw <= max_w or title_px <= 40:
            break
        title_px -= 2

    spaced(d, (size / 2, size * 0.14), "JOHN COLTON'S", f_kicker, GOLD_DIM, tracking=6)
    # rule
    d.line((size * 0.22, size * 0.20, size * 0.78, size * 0.20), fill=(120, 102, 52, 255), width=2)

    title_y = size * 0.225
    # title with soft shadow
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    sdw = ImageDraw.Draw(shadow)
    spaced(sdw, (size / 2 + 2, title_y + 3), "CARDPACK", f_title, (0, 0, 0, 200), tracking=1)
    shadow = shadow.filter(ImageFilter.GaussianBlur(5))
    base.alpha_composite(shadow)
    d = ImageDraw.Draw(base)
    spaced(d, (size / 2, title_y), "CARDPACK", f_title, GOLD, tracking=1)

    spaced(d, (size / 2, size * 0.865), "SPRING CLEANING   ·   BURDEN BEARER", f_foot, PALE, tracking=2)
    spaced(d, (size / 2, size * 0.92), "SLAY THE SPIRE 2  ·  COLORLESS", f_foot, DIM, tracking=3)

    # thin gold frame
    d.rounded_rectangle((10, 10, size - 10, size - 10), radius=14, outline=(120, 102, 52, 255), width=2)

    return base.convert("RGB")


def wrap_center(draw, cx, y, text, font, fill, max_w, line_h, bottom_limit):
    """Word-wraps `text` to `max_w`, drawing each line centered on cx. Returns y after the block."""
    words = text.split()
    lines, cur = [], ""
    for w in words:
        trial = (cur + " " + w).strip()
        if cur and draw.textlength(trial, font=font) > max_w:
            lines.append(cur)
            cur = w
        else:
            cur = trial
    if cur:
        lines.append(cur)
    for ln in lines:
        if y + line_h > bottom_limit:
            break
        draw.text((cx - draw.textlength(ln, font=font) / 2, y), ln, font=font, fill=fill)
        y += line_h
    return y


def make_banner(w=1280, h=720):
    img = gradient(w, h, BG_TOP, BG_BOT)
    img = vignette(img, 0.55)
    base = img.convert("RGBA")

    for (cx, cy, ang, fill, out) in [
        (w * 0.145, h * 0.55, 10, (18, 26, 33, 235), (96, 84, 44, 255)),
        (w * 0.215, h * 0.60, -9, (22, 32, 40, 235), (140, 118, 58, 255)),
    ]:
        layer, pos = card_shape(None, cx, cy, 176, 256, ang, fill, out, 3)
        base.alpha_composite(layer, pos)

    d = ImageDraw.Draw(base)
    f_kicker = ImageFont.truetype(BAHN, 28)
    f_title = ImageFont.truetype(GEORGIA_B, 104)
    f_item = ImageFont.truetype(GEORGIA_B, 30)
    f_body = ImageFont.truetype(GEORGIA_I, 23)
    f_foot = ImageFont.truetype(BAHN, 24)

    cx = w * 0.615
    left, right = w * 0.345, w - 70
    col_w = right - left

    spaced(d, (cx, h * 0.105), "JOHN COLTON'S", f_kicker, GOLD_DIM, tracking=8)
    spaced(d, (cx, h * 0.175), "CARDPACK", f_title, GOLD, tracking=1)

    d.line((left + 60, h * 0.395, right - 60, h * 0.395), fill=(120, 102, 52, 255), width=2)

    y = h * 0.435
    spaced(d, (cx, y), "SPRING CLEANING", f_item, PALE, tracking=2)
    y += 44
    y = wrap_center(d, cx, y,
                    "2c  ·  Exhaust 2 cards from your draw pile and 2 from your discard pile. "
                    "Upgraded: choose up to 2 from each.",
                    f_body, DIM, col_w, 32, h * 0.60)

    y = h * 0.635
    spaced(d, (cx, y), "BURDEN BEARER", f_item, PALE, tracking=2)
    y += 44
    wrap_center(d, cx, y,
                "1c  ·  Take up to 5 Status cards from a teammate into your draw pile. "
                "Upgraded: costs 0.",
                f_body, DIM, col_w, 32, h * 0.80)

    spaced(d, (cx, h * 0.885), "SLAY THE SPIRE 2  ·  COLORLESS CARDS", f_foot, (150, 132, 80), tracking=4)
    d.rounded_rectangle((14, 14, w - 14, h - 14), radius=16, outline=(120, 102, 52, 255), width=2)

    return base.convert("RGB")


if __name__ == "__main__":
    out_dir = os.path.dirname(os.path.abspath(__file__))
    cover = make_cover(512)
    cover.save(os.path.join(out_dir, "image.png"), optimize=True)

    os.makedirs(os.path.join(out_dir, "previews"), exist_ok=True)
    banner = make_banner()
    banner.save(os.path.join(out_dir, "previews", "01_overview.png"), optimize=True)

    for f in ("image.png", os.path.join("previews", "01_overview.png")):
        p = os.path.join(out_dir, f)
        print(f, os.path.getsize(p), "bytes", Image.open(p).size)

"""Water Road hype cards: turns clean in-game shots into titled promo images.

usage: python compose.py cards.json shots_dir out_dir
Each card in cards.json: id, shot, tag, title, sub, [align left|right|center], [focus x 0..1],
[style feature|key], [grade warm|cool|night|none].
Fonts (OFL) sit next to this script.
"""
import json, os, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 1920, 1080
CYAN = (95, 242, 255)
GOLD = (246, 205, 132)
CREAM = (246, 238, 222)


def font(name, size, weight=None):
    f = ImageFont.truetype(os.path.join(HERE, name), size)
    if weight:
        try:
            f.set_variation_by_axes([weight])
        except Exception:
            pass
    return f


def cover(im, w, h, fx=0.5, fy=0.5):
    s = max(w / im.width, h / im.height)
    im = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
    x = round((im.width - w) * fx)
    y = round((im.height - h) * fy)
    return im.crop((x, y, x + w, y + h))


def grade(im, mode):
    if mode == "none":
        return im
    im = ImageEnhance.Contrast(im).enhance(1.12)
    im = ImageEnhance.Color(im).enhance(1.15)
    tint = {"warm": (255, 214, 160), "cool": (150, 200, 255), "night": (90, 130, 220)}.get(mode, (255, 214, 160))
    layer = Image.new("RGB", im.size, tint)
    im = Image.blend(im, ImageChops.soft_light(im, layer), 0.55 if mode != "night" else 0.7)
    # soft bloom
    bright = im.point(lambda v: max(0, v - 170) * 3)
    bloom = bright.filter(ImageFilter.GaussianBlur(28))
    return ImageChops.screen(im, Image.blend(Image.new("RGB", im.size), bloom, 0.45))


def gradients(w, h, align):
    """Darkening mask: vignette + side/bottom scrim behind text."""
    m = Image.new("L", (w, h), 0)
    px = m.load()
    for y in range(h):
        for x in range(0, w, 1):
            pass
    # build with small image then upscale (fast)
    sw, sh = 192, 108
    small = Image.new("L", (sw, sh), 0)
    sp = small.load()
    for y in range(sh):
        for x in range(sw):
            nx, ny = x / (sw - 1), y / (sh - 1)
            vig = ((nx - 0.5) ** 2 * 1.3 + (ny - 0.5) ** 2 * 1.6) ** 0.5
            v = max(0.0, vig - 0.35) * 1.4
            if align == "left":
                side = max(0.0, 0.62 - nx) / 0.62
            elif align == "right":
                side = max(0.0, nx - 0.38) / 0.62
            else:
                side = 0.0
            bottom = max(0.0, ny - 0.45) / 0.55
            s = max(side ** 1.4 * 0.85, bottom ** 1.6 * 0.9)
            sp[x, y] = int(min(1.0, v + s) * 235)
    return small.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6))


def wrap(draw, text, f, maxw):
    lines = []
    for para in text.split("\n"):
        cur = ""
        for word in para.split():
            t = (cur + " " + word).strip()
            if draw.textlength(t, font=f) <= maxw or not cur:
                cur = t
            else:
                lines.append(cur)
                cur = word
        lines.append(cur)
    return lines


def shadow_text(base, xy, text, f, fill, spacing=0, blur=10, anchor="la", stroke=0):
    sh = Image.new("RGBA", base.size, (0, 0, 0, 0))
    ImageDraw.Draw(sh).text(xy, text, font=f, fill=(0, 0, 0, 200), anchor=anchor)
    sh = sh.filter(ImageFilter.GaussianBlur(blur))
    base.alpha_composite(sh)
    ImageDraw.Draw(base).text(xy, text, font=f, fill=fill, anchor=anchor)


def glow_line(base, x0, y, x1, color=CYAN):
    g = Image.new("RGBA", base.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    d.line((x0, y, x1, y), fill=color + (255,), width=6)
    g = g.filter(ImageFilter.GaussianBlur(8))
    base.alpha_composite(g)
    ImageDraw.Draw(base).line((x0, y, x1, y), fill=color + (255,), width=3)


def logo(base, x, y, size=1.0, anchor="l"):
    f = font("Cinzel.ttf", int(46 * size), 700)
    d = ImageDraw.Draw(base)
    text = "WATER ROAD"
    tw = d.textlength(text, font=f) + 0
    # letter-spaced
    sp = int(10 * size)
    total = sum(d.textlength(c, font=f) for c in text) + sp * (len(text) - 1)
    if anchor == "c":
        x = x - total / 2
    elif anchor == "r":
        x = x - total
    cx = x
    for c in text:
        shadow_text(base, (cx, y), c, f, CREAM, blur=6)
        cx += d.textlength(c, font=f) + sp
    glow_line(base, int(x), int(y + 62 * size), int(x + total))
    return total


def card(c, shots, out):
    src = Image.open(os.path.join(shots, c["shot"])).convert("RGB")
    im = cover(src, W, H, c.get("focus", 0.5), c.get("focus_y", 0.5))
    if c.get("blur"):
        im = im.filter(ImageFilter.GaussianBlur(c["blur"]))
    if c.get("bright"):
        im = ImageEnhance.Brightness(im).enhance(c["bright"])
    im = grade(im, c.get("grade", "warm"))
    align = c.get("align", "left")
    base = im.convert("RGBA")
    dark = Image.new("RGBA", (W, H), (6, 10, 16, 255))
    mask = gradients(W, H, align)
    base = Image.composite(dark, base, mask)
    d = ImageDraw.Draw(base)

    margin = 120
    style = c.get("style", "feature")
    if style == "quote":
        qf = font("Cinzel.ttf", 64, 600)
        bf = ImageFont.truetype(os.path.join(HERE, "NunitoSans.ttf"), 40)
        bf.set_variation_by_name("Medium")
        tagf = font("ChakraPetch-Medium.ttf", 30)
        tf = font("Cinzel.ttf", 96, 800)
        sf = font("BarlowCondensed-SemiBold.ttf", 44)
        cx = W // 2
        y = 150
        shadow_text(base, (cx, y), "◆  " + c.get("tag", "").upper() + "  ◆", tagf, CYAN, anchor="mm", blur=6)
        y += 90
        shadow_text(base, (cx, y), c["quote_title"], qf, GOLD, anchor="mm", blur=10)
        y += 80
        for line in wrap(d, c["quote"], bf, 1150):
            shadow_text(base, (cx, y), line, bf, (225, 216, 196), anchor="mm", blur=6)
            y += 56
        y += 70
        glow_line(base, cx - 200, y, cx + 200)
        y += 90
        for line in wrap(d, c["title"].upper(), tf, 1500):
            shadow_text(base, (cx, y), line, tf, CREAM, anchor="mm", blur=14)
            y += 104
        y += 10
        for line in wrap(d, c["sub"], sf, 1300):
            shadow_text(base, (cx, y), line, sf, GOLD, anchor="mm", blur=8)
            y += 54
        logo(base, W - 120, 70, 0.8, anchor="r")
    elif style == "key":
        tf = font("Cinzel.ttf", 150, 900)
        sf = font("BarlowCondensed-SemiBold.ttf", 46)
        tagf = font("ChakraPetch-Medium.ttf", 30)
        cx = W // 2
        y = H - 430
        shadow_text(base, (cx, y), c.get("tag", "").upper(), tagf, CYAN, anchor="mm", blur=6)
        sp = 18
        text = c["title"].upper()
        total = sum(d.textlength(ch, font=tf) for ch in text) + sp * (len(text) - 1)
        x = cx - total / 2
        for ch in text:
            shadow_text(base, (x, y + 40), ch, tf, CREAM, blur=14)
            x += d.textlength(ch, font=tf) + sp
        glow_line(base, int(cx - total / 2), y + 230, int(cx + total / 2))
        for i, line in enumerate(wrap(d, c["sub"], sf, 1300)):
            shadow_text(base, (cx, y + 290 + i * 56), line, sf, GOLD, anchor="mm", blur=8)
    else:
        maxw = 980
        want = len(c["title"].split("\n"))
        for size in range(96, 60, -4):
            tf = font("Cinzel.ttf", size, 800)
            tlines = wrap(d, c["title"].upper(), tf, maxw)
            if len(tlines) <= want:
                break
        sf = font("BarlowCondensed-SemiBold.ttf", 44)
        tagf = font("ChakraPetch-Medium.ttf", 34)
        slines = wrap(d, c["sub"], sf, maxw - 40)
        block = 50 + len(tlines) * 104 + 40 + len(slines) * 54
        y = H - margin - block
        if align == "right":
            x, anc = W - margin, "ra"
        elif align == "center":
            x, anc = W // 2, "ma"
        else:
            x, anc = margin, "la"
        shadow_text(base, (x, y), "◆  " + c.get("tag", "").upper(), tagf, CYAN, anchor=anc, blur=6)
        y += 50
        for line in tlines:
            shadow_text(base, (x, y), line, tf, CREAM, anchor=anc, blur=14)
            y += 104
        y += 30
        for line in slines:
            shadow_text(base, (x, y), line, sf, GOLD, anchor=anc, blur=8)
            y += 54
        # logo in the opposite top corner
        if align == "right":
            logo(base, margin, 70, 0.8)
        else:
            logo(base, W - margin, 70, 0.8, anchor="r")

    # thin frame
    ImageDraw.Draw(base).rectangle((24, 24, W - 25, H - 25), outline=(246, 238, 222, 60), width=2)
    path = os.path.join(out, c["id"] + ".jpg")
    base.convert("RGB").save(path, quality=92)
    return path


def contact(paths, out):
    tw, th = 640, 360
    cols = 3
    rows = (len(paths) + cols - 1) // cols
    sheet = Image.new("RGB", (tw * cols + 16 * (cols + 1), th * rows + 16 * (rows + 1)), (10, 12, 16))
    for i, p in enumerate(paths):
        t = Image.open(p).resize((tw, th), Image.LANCZOS)
        sheet.paste(t, (16 + (i % cols) * (tw + 16), 16 + (i // cols) * (th + 16)))
    sheet.save(os.path.join(out, "all-cards.jpg"), quality=88)


if __name__ == "__main__":
    cfg, shots, out = sys.argv[1:4]
    os.makedirs(out, exist_ok=True)
    cards = json.load(open(cfg))
    only = sys.argv[4:] or None
    paths = [card(c, shots, out) for c in cards if not only or c["id"] in only]
    if not only:
        contact(paths, out)
    print("\n".join(paths))

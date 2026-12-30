"""Draws the app icon and README banner. Needs Pillow: python assets/make_art.py"""
import math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
GOLD, BRONZE, PAGE, INK = (232, 178, 92), (150, 98, 44), (244, 226, 190), (24, 20, 18)

def vgrad(size, top, bottom):
    g = Image.new("RGB", (1, size[1]))
    for y in range(size[1]):
        t = y / max(1, size[1] - 1)
        g.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(top, bottom)))
    return g.resize(size)

def glow(img, xy, radius, color, strength):
    layer = Image.new("RGBA", img.size, color + (0,))
    ImageDraw.Draw(layer).ellipse([xy[0]-radius, xy[1]-radius, xy[0]+radius, xy[1]+radius], fill=color + (strength,))
    img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(radius * 0.55)))

def icon(small=False):
    S = 1024
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    mask = Image.new("L", (S, S), 0)
    pad = 8 if small else 40
    box = [pad, pad, S-pad, S-pad]
    ImageDraw.Draw(mask).rounded_rectangle(box, 210, fill=255)
    tile = vgrad((S, S), (62, 40, 30), (16, 14, 18)).convert("RGBA")
    glow(tile, (512, 360), 330, (255, 110, 30), 150)
    img.paste(tile, (0, 0), mask)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle(box, 210, outline=BRONZE, width=52 if small else 26)
    if not small:
        d.rounded_rectangle([pad+40, pad+40, S-pad-40, S-pad-40], 172, outline=(232, 178, 92, 70), width=5)

    # open book
    top, low, dip = 540, 800, 70
    l, r = (130, 894) if small else (180, 844)
    def curve(x0, x1, y0, y1, bend):
        return [(x0+(x1-x0)*t/40, y0+(y1-y0)*t/40 - bend*math.sin(math.pi*t/40)) for t in range(41)]
    cover = [(l-34, top+40), (512, top+dip+44), (r+34, top+40), (r+34, low+44), (512, low+dip+50), (l-34, low+44)]
    d.polygon(cover, fill=(112, 58, 30)); d.line(cover+[cover[0]], fill=BRONZE, width=10, joint="curve")
    for x0, shade in ((l, PAGE), (r, (226, 200, 154))):
        up = curve(x0, 512, top, top+dip, 58); dn = curve(x0, 512, low, low+dip, 58)
        d.polygon(up + dn[::-1], fill=shade)
        if not small:
            for k in (0.28, 0.5, 0.72):
                a, b = (x0+62, 512-46) if x0 < 512 else (x0-62, 512+46)
                y = top + (low-top)*k
                d.line(curve(a, b, y+4, y+dip-10, 46), fill=(168, 128, 82), width=15, joint="curve")
    d.line([(512, top+dip), (512, low+dip)], fill=(120, 74, 36), width=22 if small else 12)

    # gem rising from the pages
    cx, cy, w, h = 512, 352, (215 if small else 160), (255 if small else 215)
    glow(img, (cx, cy), 215, (255, 130, 40), 130)
    d = ImageDraw.Draw(img)
    t, b, L, R = (cx, cy-h), (cx, cy+h), (cx-w, cy-18), (cx+w, cy-18)
    ml, mr = (cx-w*0.36, cy+16), (cx+w*0.36, cy+16)
    for pts, c in (((t, L, ml), (255, 176, 84)), ((t, ml, mr), (255, 226, 160)), ((t, mr, R), (244, 132, 48)),
                   ((b, L, ml), (214, 84, 28)), ((b, ml, mr), (246, 128, 44)), ((b, mr, R), (158, 46, 20))):
        d.polygon(pts, fill=c)
    d.line([t, R, b, L, t], fill=(255, 214, 140), width=16 if small else 9, joint="curve")
    clear = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    return Image.composite(img, clear, mask)

def font(name, size):
    return ImageFont.truetype(os.path.join(os.environ["WINDIR"], "Fonts", name), size)

def banner(ico):
    W, H = 1600, 560
    img = vgrad((W, H), (34, 25, 22), (13, 12, 15)).convert("RGBA")
    glow(img, (300, 280), 330, (220, 90, 25), 95)
    img.alpha_composite(ico.resize((330, 330), Image.LANCZOS), (135, 115))
    d = ImageDraw.Draw(img)
    d.text((540, 168), "PoE2 Guide Overlay", font=font("georgiab.ttf", 92), fill=PAGE)
    d.line([(544, 296), (1440, 296)], fill=BRONZE, width=3)
    d.polygon([(992, 286), (1002, 296), (992, 306), (982, 296)], fill=GOLD)
    d.text((544, 322), "Any build guide, over your game, one key away.", font=font("georgia.ttf", 38), fill=(206, 184, 148))
    for x, t, w in ((544, "F9", 84), (872, "Shift + F9", 184)):
        d.rounded_rectangle([x, 402, x+w, 454], 10, fill=(46, 36, 30), outline=BRONZE, width=2)
        d.text((x+w/2, 428), t, font=font("seguisb.ttf", 27), fill=GOLD, anchor="mm")
    d.text((646, 428), "show / hide guide", font=font("segoeui.ttf", 25), fill=(170, 154, 130), anchor="lm")
    d.text((1074, 428), "open your builds", font=font("segoeui.ttf", 25), fill=(170, 154, 130), anchor="lm")
    d.rectangle([0, 0, W-1, H-1], outline=(92, 62, 34), width=4)
    return img.convert("RGB")

big, tiny = icon(), icon(small=True)
big.resize((512, 512), Image.LANCZOS).save(os.path.join(HERE, "icon.png"))
sizes = [256, 128, 64, 48, 32, 24, 20, 16]
frames = [(big if s >= 48 else tiny).resize((s, s), Image.LANCZOS) for s in sizes]
frames[0].save(os.path.join(HERE, "icon.ico"), sizes=[(s, s) for s in sizes], append_images=frames[1:])
banner(big).save(os.path.join(HERE, "banner.png"), optimize=True)

"""
Makes the Store's 16:9 Super hero art (branding/store/HeroArt-16x9-*.png): three sheets of paper on a soft sky,
each one an everyday document (an invoice, a contract being signed, a report with a highlighted line).
Same quiet look as the framed screenshots (make_store_art.py): sky blues, white paper, soft shadows.

The Store's rules for this image: no text or product name, no app screens, nothing important in the bottom third
(a gradient may cover it), the key part in the middle (some layouts crop), little empty space. So the "writing" on the
pages is grey bars, and the sheets sit in the upper middle.

    python tools/make_hero_art.py
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
from make_icons import NAVY, SKY, SKY_DEEP, SKY_LIGHT, WHITE, sky_background  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'branding' / 'store'
W, H = 3840, 2160
S = 2                       # pages are drawn twice as big, then shrunk, for smooth edges
PAGE_W, PAGE_H = 860, 1120
BAR = (222, 229, 238)       # the grey "writing"
BAR_DARK = (176, 188, 204)
TINT = (228, 242, 254)      # pale sky, for table heads and highlights


def mix(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def blank_page():
    page = Image.new('RGBA', (PAGE_W * S, PAGE_H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(page)
    d.rounded_rectangle((0, 0, PAGE_W * S - 1, PAGE_H * S - 1), radius=30 * S, fill=WHITE + (255,))
    return page, d


def bar(d, x, y, w, h=22, colour=BAR):
    d.rounded_rectangle((x * S, y * S, (x + w) * S, (y + h) * S), radius=h * S // 2, fill=colour + (255,))


def bars(d, x, y, widths, gap=58):
    for w in widths:
        bar(d, x, y, w)
        y += gap
    return y


def stroke(d, points, width, colour):
    d.line(points, fill=colour, width=width, joint='curve')
    r = width / 2
    for x, y in (points[0], points[-1]):
        d.ellipse((x - r, y - r, x + r, y + r), fill=colour)


def invoice_page():
    """A heading, who it is for, a table of lines, and a total in blue."""
    page, d = blank_page()
    bar(d, 80, 96, 300, 44, SKY_DEEP)
    bar(d, 600, 100, 180, 30, BAR_DARK)
    bars(d, 80, 196, [260, 320, 220], gap=46)
    x0, y0, x1, row = 80, 380, 780, 84
    d.rounded_rectangle((x0 * S, y0 * S, x1 * S, (y0 + row) * S), radius=16 * S, fill=TINT + (255,))
    for cx, cw in ((104, 150), (470, 80), (650, 100)):
        bar(d, cx, y0 + 30, cw, 24, mix(SKY, WHITE, 0.35))
    for r, name in enumerate([300, 240, 330, 200]):
        y = y0 + row * (r + 1)
        bar(d, 104, y + 32, name)
        bar(d, 490, y + 32, 40)
        bar(d, 670, y + 32, 80)
        d.line((x0 * S, (y + row) * S, x1 * S, (y + row) * S), fill=BAR + (255,), width=2 * S)
    bar(d, 490, 850, 120, 26, BAR_DARK)
    d.rounded_rectangle((640 * S, 832 * S, 780 * S, 894 * S), radius=16 * S, fill=SKY_DEEP + (255,))
    bar(d, 664, 852, 92, 22, WHITE)
    bars(d, 80, 960, [420, 300], gap=46)
    return page


def contract_page():
    """Paragraphs, then a line to sign on, a signature, and a tick: signed."""
    page, d = blank_page()
    bar(d, 80, 96, 420, 44, NAVY)
    y = bars(d, 80, 200, [700, 660, 690, 520])
    y = bars(d, 80, y + 40, [700, 640, 680, 700, 430])
    d.line((100 * S, 960 * S, 560 * S, 960 * S), fill=BAR_DARK + (255,), width=4 * S)
    bar(d, 100, 986, 150, 18)
    # Joined-up loops (the curve a pen makes writing "llll"), growing smaller, then a flourish back under.
    pts = []
    for i in range(320):
        t = i / 319 * math.pi * 9
        size = 1 - (i / 319) * 0.45
        pts.append(((170 + t * 12.5 - 24 * math.sin(t) * size) * S, (912 - 40 * math.cos(t) * size - 20 * size) * S))
    for i in range(1, 60):
        t = i / 59
        pts.append(((170 + math.pi * 9 * 12.5 + 30 * math.sin(t * math.pi) - t * 350) * S, (914 + 34 * math.sin(t * math.pi * 0.9)) * S))
    stroke(d, pts, 9 * S, SKY_DEEP + (255,))
    d.ellipse((640 * S, 860 * S, 770 * S, 990 * S), fill=SKY + (255,))
    stroke(d, [(675 * S, 928 * S), (698 * S, 952 * S), (738 * S, 900 * S)], 13 * S, WHITE + (255,))
    return page


def report_page():
    """A small chart, and one line picked out with a highlighter."""
    page, d = blank_page()
    bar(d, 80, 96, 360, 44, SKY)
    x0, y0, x1, y1 = 80, 200, 780, 520
    d.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), radius=22 * S, fill=TINT + (255,))
    for i, v in enumerate([0.35, 0.5, 0.42, 0.68, 0.6, 0.86]):
        bx = x0 + 60 + i * 100
        colour = SKY_DEEP if i == 5 else mix(SKY_LIGHT, WHITE, 0.15)
        d.rounded_rectangle((bx * S, (y1 - 40 - 220 * v) * S, (bx + 56) * S, (y1 - 40) * S), radius=12 * S, fill=colour + (255,))
    y = 590
    for i, w in enumerate([700, 660, 600, 690, 640, 460, 680, 540]):
        if i == 2:
            d.rounded_rectangle((68 * S, (y - 14) * S, (80 + w + 14) * S, (y + 36) * S), radius=10 * S, fill=(255, 232, 150, 255))
            bar(d, 80, y, w, colour=BAR_DARK)
        else:
            bar(d, 80, y, w)
        y += 58
    return page


def place(img, page, centre, angle, zoom=1.0):
    """Shrinks a twice-size page, turns it, and lays it down with a soft two-part shadow."""
    page = page.resize((round(page.width * zoom / S), round(page.height * zoom / S)), Image.LANCZOS)
    turned = page.rotate(angle, resample=Image.BICUBIC, expand=True)
    x = round(centre[0] - turned.width / 2)
    y = round(centre[1] - turned.height / 2)
    alpha = turned.getchannel('A')
    for strength, dy, blur in ((64, 70, 80), (48, 12, 14)):
        dark = Image.new('RGBA', turned.size, (16, 60, 116, 0))
        dark.putalpha(alpha.point(lambda v, k=strength: v * k // 255))
        layer = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        layer.paste(dark, (x, y + dy), dark)
        img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(blur)))
    img.alpha_composite(turned, (x, y))


def main():
    img = sky_background(W, H)
    # A deeper sky low down and at the sides, so the white sheets stand out and the frame isn't empty.
    depth = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(depth)
    d.ellipse((-900, 1100, 1500, 3000), fill=120)
    d.ellipse((2400, 1000, 4800, 3100), fill=130)
    d.ellipse((900, 1500, 3000, 3200), fill=125)
    img.paste(SKY + (255,), (0, 0), depth.filter(ImageFilter.GaussianBlur(300)))

    cx, cy = 1920, 860
    place(img, invoice_page(), (cx - 900, cy + 70), 8)
    place(img, report_page(), (cx + 900, cy + 70), -8)
    place(img, contract_page(), (cx, cy), 0, zoom=1.1)

    img = img.convert('RGB')
    OUT.mkdir(parents=True, exist_ok=True)
    img.save(OUT / 'HeroArt-16x9-3840x2160.png', optimize=True)
    img.resize((1920, 1080), Image.LANCZOS).save(OUT / 'HeroArt-16x9-1920x1080.png', optimize=True)
    print('Saved the hero art')


if __name__ == '__main__':
    main()

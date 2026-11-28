"""
Draws the PaperKite logo kit: the mark, the wordmark, the lockups and every file made from them.

The mark: a kite folded from one sheet of paper, caught mid-flight. The kite's two spars are the creases, so the
sheet shows as four facets, each catching the light differently, and a short tail trails behind it.
PaperKite is the publisher; Papery (the folded page that is a "P") is its app. Same sky blues, same soft corners,
a different shape.

Everything is described once (the numbers below) and written out as SVG and PNG:
  svg/                     masters: mark (colour, one-colour dark and white, on sky), lockups (colour and white)
  png/mark/...             16 to 1024: transparent, on white, white on sky
  png/lockup-*/            512, 1024 and 2048 wide: transparent, on white, on dark
  favicon/, social/        favicon.ico, touch icons, avatar, banners, link preview image
  preview.png              one sheet showing the kit

Shapes are drawn four times too big and shrunk with LANCZOS, so edges come out smooth.
The wordmark is Segoe UI Variable Display Semibold; the SVGs carry it as outlines (needs fontTools; without it
the SVGs fall back to live text). Needs Python 3 with Pillow.

    python paperkite/make_paperkite.py
"""
import io
import math
import struct
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = Path(__file__).resolve().parent
FONT = r'C:\Windows\Fonts\SegUIVar.ttf'
FONT_STYLE = 'Semibold Display'
FONT_AXES = {'wght': 600, 'opsz': 36}
SS = 4  # supersampling

# ---------------------------------------------------------------- colours
SKY_LIGHT = (86, 190, 255)     # #56BEFF  top of a sky plate
SKY = (31, 156, 240)           # #1F9CF0  the brand colour
SKY_DEEP = (11, 111, 204)      # #0B6FCC  bottom of a sky plate
SKY_TEXT = (10, 104, 192)      # #0A68C0  "Kite" on white (5.6:1)
SKY_ON_DARK = (91, 187, 255)   # #5BBBFF  "Kite" on ink
INK = (13, 27, 42)             # #0D1B2A
WHITE = (255, 255, 255)

# The four facets, lit from the upper left: (upper left, upper right, lower left, lower right).
FACETS = ((138, 211, 255), (63, 172, 247), (26, 141, 228), (11, 103, 196))   # #8AD3FF #3FACF7 #1A8DE4 #0B67C4
TAIL = (26, 141, 228)                                                        # #1A8DE4
# On a sky plate the kite is white, and the facets are how much of the white shows.
FACETS_ON_SKY = (1.0, 0.86, 0.74, 0.58)


def hexc(c):
    return '#%02X%02X%02X' % tuple(c)


# ---------------------------------------------------------------- the mark, as numbers
# The kite upright, before it is tilted: top, right, bottom, left, and where the spars cross.
TOP, RIGHT, BOTTOM, LEFT, CROSS = (0, -46), (29, -13), (0, 44), (-29, -13), (0, -13)
CORNER = 3.2          # outer corners are slightly soft, like Papery's sheet
TILT = 24             # degrees clockwise: flying up and to the right
# The tail hangs from the bottom tip (it starts just inside, so it joins the rounded corner): one cubic curve (upright coordinates), drawn as a round-ended stroke.
TAIL_CURVES = [((0, 41), (0, 55), (-9.5, 54), (-9.5, 66))]
TAIL_WIDTH = 3.6
GAP = 3.4             # the creases, on the one-colour mark
GAP_SMALL = 6.0       # ... at 24 pixels and below


def _rot(p, deg=TILT):
    a = math.radians(deg)
    return (p[0] * math.cos(a) - p[1] * math.sin(a), p[0] * math.sin(a) + p[1] * math.cos(a))


def _unit(a, b):
    d = math.hypot(b[0] - a[0], b[1] - a[1])
    return ((b[0] - a[0]) / d, (b[1] - a[1]) / d)


def _rounded(points, r, steps=10):
    """A polygon with every corner rounded to radius r, as a list of points."""
    out = []
    n = len(points)
    for i, p in enumerate(points):
        u, v = _unit(p, points[i - 1]), _unit(p, points[(i + 1) % n])
        angle = math.acos(max(-1, min(1, u[0] * v[0] + u[1] * v[1])))
        d = r / math.tan(angle / 2)
        b = _unit((0, 0), (u[0] + v[0], u[1] + v[1]))
        k = r / math.sin(angle / 2)
        c = (p[0] + b[0] * k, p[1] + b[1] * k)
        s, e = (p[0] + u[0] * d, p[1] + u[1] * d), (p[0] + v[0] * d, p[1] + v[1] * d)
        a0, a1 = math.atan2(s[1] - c[1], s[0] - c[0]), math.atan2(e[1] - c[1], e[0] - c[0])
        da = (a1 - a0 + math.pi) % (2 * math.pi) - math.pi
        out += [(c[0] + r * math.cos(a0 + da * t / steps), c[1] + r * math.sin(a0 + da * t / steps)) for t in range(steps + 1)]
    return out


def _clip(poly, p, n, d=0.0):
    """The part of `poly` at least `d` beyond point p in direction n."""
    def side(q):
        return (q[0] - p[0]) * n[0] + (q[1] - p[1]) * n[1] - d
    out = []
    for i, a in enumerate(poly):
        b = poly[(i + 1) % len(poly)]
        sa, sb = side(a), side(b)
        if sa >= 0:
            out.append(a)
        if (sa >= 0) != (sb >= 0):
            t = sa / (sa - sb)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def _bezier(p0, p1, p2, p3, steps=24):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        m = 1 - t
        pts.append(tuple(m ** 3 * p0[k] + 3 * m * m * t * p1[k] + 3 * m * t * t * p2[k] + t ** 3 * p3[k] for k in (0, 1)))
    return pts


class Kite:
    """The mark in a tight frame: 100 units tall, `width` units wide. small: no tail, for 24 pixels and below."""

    def __init__(self, small=False):
        self.small = small
        outline = [_rot(p) for p in _rounded([TOP, RIGHT, BOTTOM, LEFT], CORNER)]
        curves = [] if small else [[_rot(p) for p in c] for c in TAIL_CURVES]
        tail = [p for c in curves for p in _bezier(*c)]
        half = TAIL_WIDTH / 2
        xs = [p[0] for p in outline] + [p[0] + s * half for p in tail for s in (-1, 1)]
        ys = [p[1] for p in outline] + [p[1] + s * half for p in tail for s in (-1, 1)]
        x0, y0 = min(xs), min(ys)
        k = 100 / (max(ys) - y0)
        self.k = k
        fit = lambda p: ((p[0] - x0) * k, (p[1] - y0) * k)  # noqa: E731
        self.width = (max(xs) - x0) * k
        self.outline = [fit(p) for p in outline]
        self.curves = [[fit(p) for p in c] for c in curves]
        self.tail = [fit(p) for p in tail]
        self.tail_width = TAIL_WIDTH * k
        self.cross = fit(_rot(CROSS))
        self.spine = _unit(_rot(TOP), _rot(BOTTOM))    # pointing down the kite
        self.spar = _unit(_rot(LEFT), _rot(RIGHT))     # pointing across it
        self.gap = (GAP_SMALL if small else GAP) * k

    def facets(self, gap=0.0):
        """Upper left, upper right, lower left, lower right, with `gap` left open along the creases."""
        c, (ux, uy), (vx, vy), g = self.cross, self.spine, self.spar, gap / 2
        up, down, left, right = (-ux, -uy), (ux, uy), (-vx, -vy), (vx, vy)
        return [_clip(_clip(self.outline, c, a, g), c, b, g) for a, b in ((up, left), (up, right), (down, left), (down, right))]

    def layers(self):
        """The colour mark as overlapping layers (whole, upper half, left half, upper left), so no seams show."""
        c, (ux, uy), (vx, vy) = self.cross, self.spine, self.spar
        upper = _clip(self.outline, c, (-ux, -uy))
        left = _clip(self.outline, c, (-vx, -vy))
        return [self.outline, upper, left, _clip(upper, c, (-vx, -vy))]


# Which facet shows through each of those layers, in drawing order.
LAYER_FACET = (3, 1, 2, 0)


def _poly_path(pts):
    return 'M ' + ' L '.join(f'{x:.2f},{y:.2f}' for x, y in pts) + ' Z'


def _tail_path(kite):
    d = ''
    for i, (p0, p1, p2, p3) in enumerate(kite.curves):
        if i == 0:
            d += f'M {p0[0]:.2f},{p0[1]:.2f} '
        d += f'C {p1[0]:.2f},{p1[1]:.2f} {p2[0]:.2f},{p2[1]:.2f} {p3[0]:.2f},{p3[1]:.2f} '
    return d.strip()


# ---------------------------------------------------------------- the mark, as pixels

def _stroke(draw, pts, width, fill):
    r = width / 2
    for (ax, ay), (bx, by) in zip(pts, pts[1:]):      # a row of discs: smoother than Pillow's wide lines
        n = max(1, math.ceil(math.hypot(bx - ax, by - ay) / max(0.5, r / 4)))
        for i in range(n + 1):
            x, y = ax + (bx - ax) * i / n, ay + (by - ay) * i / n
            draw.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def kite_image(height, style='colour', small=None):
    """The mark alone, `height` pixels tall, tight. style: colour, on-sky (white facets), or a flat (r, g, b)."""
    small = height <= 24 if small is None else small
    kite = Kite(small)
    s = max(SS, math.ceil(400 / height))
    k = height * s / 100
    w, h = math.ceil(kite.width * k), height * s
    sc = lambda pts: [(x * k, y * k) for x, y in pts]  # noqa: E731

    if style == 'colour':
        img = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        if kite.tail:
            _stroke(d, sc(kite.tail), kite.tail_width * k, TAIL + (255,))
        for layer, facet in zip(kite.layers(), LAYER_FACET):
            d.polygon(sc(layer), fill=FACETS[facet] + (255,))
    else:
        mask = Image.new('L', (w, h), 0)
        d = ImageDraw.Draw(mask)
        if style == 'on-sky':
            if kite.tail:
                _stroke(d, sc(kite.tail), kite.tail_width * k, 225)
            d.polygon(sc(kite.outline), fill=round(255 * FACETS_ON_SKY[3]))
            for facet, alpha in zip(kite.facets(), FACETS_ON_SKY):
                d.polygon(sc(facet), fill=round(255 * alpha))
            colour = WHITE
        else:
            if kite.tail:
                _stroke(d, sc(kite.tail), kite.tail_width * k, 255)
            for facet in kite.facets(kite.gap):
                d.polygon(sc(facet), fill=255)
            colour = style
        img = Image.merge('RGBA', (*Image.new('RGB', (w, h), colour).split(), mask))
    return img.resize((max(1, round(w / s)), height), Image.LANCZOS)


def gradient(w, h, c0, c1, p0=(0.1, 0.0), p1=(0.9, 1.0)):
    """A straight blend from c0 at p0 to c1 at p1 (both as fractions of the box)."""
    n = 160
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    length = dx * dx + dy * dy
    ramp = Image.new('L', (n, n))
    ramp.putdata([round(255 * max(0.0, min(1.0, (((x + 0.5) / n - p0[0]) * dx + ((y + 0.5) / n - p0[1]) * dy) / length)))
                  for y in range(n) for x in range(n)])
    ramp = ramp.resize((w, h), Image.BICUBIC)
    return Image.composite(Image.new('RGB', (w, h), c1), Image.new('RGB', (w, h), c0), ramp)


def sky_plate(w, h):
    """The sky: light at the upper left, deep at the lower right, with a soft glow along the top."""
    img = gradient(w, h, SKY_LIGHT, SKY_DEEP)
    glow = Image.new('L', (w, h), 0)
    ImageDraw.Draw(glow).ellipse((-0.3 * w, -0.8 * h, 1.3 * w, 0.4 * h), fill=40)
    img.paste(WHITE, (0, 0), glow.filter(ImageFilter.GaussianBlur(min(w, h) * 0.2)))
    return img.convert('RGBA')


def place(img, layer, cx, cy):
    img.alpha_composite(layer, (round(cx - layer.width / 2), round(cy - layer.height / 2)))


def mark(size, style='colour', background=None, fill=None):
    """A square with the mark centred. background: None (clear), a colour, or 'sky'. fill: mark height / size."""
    small = size <= 24
    fill = fill or (0.92 if small else 0.84)
    if background == 'sky':
        img = sky_plate(size * 2, size * 2).resize((size, size), Image.LANCZOS)
    else:
        img = Image.new('RGBA', (size, size), (tuple(background) + (255,)) if background else (0, 0, 0, 0))
    place(img, kite_image(max(1, round(size * fill)), style, small), size / 2, size / 2)
    return img


# ---------------------------------------------------------------- the wordmark
WORD = 'PaperKite'
SPLIT = 5              # "Paper" in ink, "Kite" in sky
TRACKING = -0.012      # em


def _face(size):
    f = ImageFont.truetype(FONT, size)
    f.set_variation_by_name(FONT_STYLE)
    return f


def _advances():
    """Where each letter starts and the full width, in em, with kerning and tracking."""
    f = _face(2000)
    xs = [f.getlength(WORD[:i]) / 2000 + i * TRACKING for i in range(len(WORD))]
    return xs, f.getlength(WORD) / 2000 + (len(WORD) - 1) * TRACKING


LETTER_X, WORD_WIDTH = _advances()
CAP = 1434 / 2048      # cap height, em


def glyph_paths(x, baseline, size):
    """Each letter of the wordmark as SVG path data, or None without fontTools."""
    try:
        from fontTools.pens.svgPathPen import SVGPathPen
        from fontTools.pens.transformPen import TransformPen
        from fontTools.ttLib import TTFont
    except ImportError:
        return None
    font = TTFont(FONT)
    glyphs = font.getGlyphSet(location=FONT_AXES)
    cmap = font.getBestCmap()
    k = size / font['head'].unitsPerEm
    out = []
    for ch, lx in zip(WORD, LETTER_X):
        pen = SVGPathPen(glyphs, ntos=lambda v: f'{v:.2f}'.rstrip('0').rstrip('.'))
        glyphs[cmap[ord(ch)]].draw(TransformPen(pen, (k, 0, 0, -k, x + lx * size, baseline)))
        out.append(pen.getCommands())
    return out


# ---------------------------------------------------------------- lockups
# Units: the mark is 100 tall. Clear space on every side is a third of the mark's height.
CLEAR = 100 / 3
SCHEMES = {            # mark style, "Paper", "Kite"
    'colour': ('colour', INK, SKY_TEXT),
    'white': (WHITE, WHITE, WHITE),
    'on-dark': ('colour', WHITE, SKY_ON_DARK),
    'on-sky': ('on-sky', WHITE, WHITE),
    'ink': (INK, INK, INK),
}


def layout(kind):
    """Where things sit, without clear space: (width, height, mark x, mark y, text x, baseline, text size)."""
    kite = Kite()
    if kind == 'horizontal':
        size = 60
        tx = kite.width + 21
        return tx + WORD_WIDTH * size + 1, 100, 0, 0, tx, 50 + CAP * size / 2 + 1, size
    size = 38
    w = max(kite.width, WORD_WIDTH * size)
    base = 100 + 24 + CAP * size
    return w, base + 0.5, (w - kite.width) / 2 + 3, 0, (w - WORD_WIDTH * size) / 2, base, size


def lockup(kind, width, scheme='colour', background=None):
    """A lockup `width` pixels wide including its clear space. background: None, a colour or 'sky'."""
    lw, lh, mx, my, tx, base, size = layout(kind)
    k = width * SS / (lw + 2 * CLEAR)
    w, h = width * SS, round((lh + 2 * CLEAR) * k)
    if background == 'sky':
        img = sky_plate(w // SS, h // SS).resize((w, h), Image.BICUBIC)
    else:
        img = Image.new('RGBA', (w, h), (tuple(background) + (255,)) if background else (0, 0, 0, 0))
    style, paper, kite_colour = SCHEMES[scheme]
    o = CLEAR * k
    img.alpha_composite(kite_image(round(100 * k), style, small=False), (round(o + mx * k), round(o + my * k)))
    text = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(text)
    face = _face(size * k)
    for i, ch in enumerate(WORD):
        d.text((o + (tx + LETTER_X[i] * size) * k, o + base * k), ch, font=face, anchor='ls',
               fill=tuple(paper if i < SPLIT else kite_colour) + (255,))
    img.alpha_composite(text)
    return img.resize((width, round(h / SS)), Image.LANCZOS)


# ---------------------------------------------------------------- SVG

def _svg_kite(kite, style, dx=0.0, dy=0.0):
    """The mark as SVG elements. style: colour, on-sky, or a hex colour for the one-colour mark."""
    g = f'<g transform="translate({dx:.2f},{dy:.2f})">' if dx or dy else '<g>'
    tail = _tail_path(kite)
    rows = [g]
    if style == 'colour':
        rows.append(f'  <path d="{tail}" fill="none" stroke="{hexc(TAIL)}" stroke-width="{kite.tail_width:.2f}" stroke-linecap="round"/>')
        for layer, facet in zip(kite.layers(), LAYER_FACET):
            rows.append(f'  <path d="{_poly_path(layer)}" fill="{hexc(FACETS[facet])}"/>')
    elif style == 'on-sky':
        # Layered whites that add up to the four strengths in FACETS_ON_SKY, so no seams show.
        a_all, a_up, a_left, _ = FACETS_ON_SKY[3], FACETS_ON_SKY[1], FACETS_ON_SKY[2], FACETS_ON_SKY[0]
        alphas = (a_all, 1 - (1 - a_up) / (1 - a_all), 1 - (1 - a_left) / (1 - a_all), 1.0)
        rows.append(f'  <path d="{tail}" fill="none" stroke="#FFFFFF" stroke-opacity="0.88" stroke-width="{kite.tail_width:.2f}" stroke-linecap="round"/>')
        for layer, a in zip(kite.layers(), alphas):
            rows.append(f'  <path d="{_poly_path(layer)}" fill="#FFFFFF" fill-opacity="{a:.3f}"/>')
    else:
        rows.append(f'  <path d="{tail}" fill="none" stroke="{style}" stroke-width="{kite.tail_width:.2f}" stroke-linecap="round"/>')
        rows.append(f'  <path d="{" ".join(_poly_path(f) for f in kite.facets(kite.gap))}" fill="{style}"/>')
    rows.append('</g>')
    return '\n'.join('  ' + r for r in rows)


def _svg(w, h, body, defs=''):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w:.2f} {h:.2f}" width="{w * 4:.0f}" height="{h * 4:.0f}">\n'
            f'{defs}{body}\n</svg>\n')


SKY_DEFS = (f'  <defs><linearGradient id="sky" x1="0.1" y1="0" x2="0.9" y2="1"><stop offset="0" stop-color="{hexc(SKY_LIGHT)}"/>'
            f'<stop offset="1" stop-color="{hexc(SKY_DEEP)}"/></linearGradient></defs>\n')


def write_svgs():
    d = OUT / 'svg'
    d.mkdir(parents=True, exist_ok=True)
    kite = Kite()
    # Marks sit centred in a 100 x 100 square, 84 tall, as in the PNGs.
    k = 0.84
    scaled = lambda style: (f'  <g transform="translate({50 - kite.width * k / 2:.2f},8) scale({k})">\n'  # noqa: E731
                            f'{_svg_kite(kite, style)}\n  </g>')
    for name, style in (('paperkite-mark', 'colour'), ('paperkite-mark-mono-dark', hexc(INK)), ('paperkite-mark-mono-white', '#FFFFFF')):
        (d / f'{name}.svg').write_text(_svg(100, 100, scaled(style)), encoding='utf-8')
    (d / 'paperkite-mark-on-sky.svg').write_text(
        _svg(100, 100, '  <rect width="100" height="100" fill="url(#sky)"/>\n' + scaled('on-sky'), SKY_DEFS), encoding='utf-8')

    for kind in ('horizontal', 'stacked'):
        lw, lh, mx, my, tx, base, size = layout(kind)
        m = 2  # a hair of margin so nothing touches the edge; clear space is the user's job (see README)
        paths = glyph_paths(tx + m, base + m, size)
        for scheme in ('colour', 'white', 'on-dark'):
            style, paper, kite_colour = SCHEMES[scheme]
            style = style if isinstance(style, str) else hexc(style)
            body = _svg_kite(kite, style, mx + m, my + m)
            if paths:
                body += f'\n  <path d="{" ".join(paths[:SPLIT])}" fill="{hexc(paper)}"/>'
                body += f'\n  <path d="{" ".join(paths[SPLIT:])}" fill="{hexc(kite_colour)}"/>'
            else:
                body += (f'\n  <text x="{tx + m:.2f}" y="{base + m:.2f}" font-family="Segoe UI Variable Display, Segoe UI, sans-serif" '
                         f'font-weight="600" font-size="{size}" letter-spacing="{TRACKING * size:.2f}" fill="{hexc(paper)}">'
                         f'{WORD[:SPLIT]}<tspan fill="{hexc(kite_colour)}">{WORD[SPLIT:]}</tspan></text>')
            (d / f'paperkite-lockup-{kind}-{scheme}.svg').write_text(_svg(lw + 2 * m, lh + 2 * m, body), encoding='utf-8')


# ---------------------------------------------------------------- files

def write_ico(path, frames):
    """A multi-size .ico with PNG frames."""
    blobs = []
    for im in frames:
        buf = io.BytesIO()
        im.save(buf, 'PNG')
        blobs.append((im.width, buf.getvalue()))
    out = struct.pack('<HHH', 0, 1, len(blobs))
    offset = 6 + 16 * len(blobs)
    for size, data in blobs:
        b = 0 if size >= 256 else size
        out += struct.pack('<BBBBHHII', b, b, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    Path(path).write_bytes(out + b''.join(data for _, data in blobs))


def ghost_kite(img, height, cx, cy, strength=0.16):
    """A very large, very faint kite, for depth on a sky plate."""
    k = kite_image(height, 'on-sky', small=True)
    k.putalpha(k.getchannel('A').point(lambda a: round(a * strength)))
    place(img, k, cx, cy)


def banner(w, h, lockup_width, ghost=True):
    img = sky_plate(w, h)
    if ghost:
        ghost_kite(img, round(h * 1.35), w * 0.95, h * 0.56)
    place(img, lockup('horizontal', lockup_width, 'on-sky'), w / 2, h / 2)
    return img.convert('RGB')


def avatar(size):
    """Square, safe when cropped to a circle or a rounded square: the mark sits well inside."""
    return mark(size, 'on-sky', 'sky', fill=0.58).convert('RGB')


def preview():
    """One sheet showing the kit."""
    w, h = 2400, 1970
    img = Image.new('RGBA', (w, h), (246, 248, 251, 255))
    d = ImageDraw.Draw(img)
    label = _face(26)
    quiet = (96, 110, 128, 255)

    def card(box, fill):
        d.rounded_rectangle(box, radius=28, fill=fill, outline=(226, 231, 238, 255), width=2)

    def cap(text, x, y):
        d.text((x, y), text, font=label, fill=quiet)

    # Row 1: the mark three ways.
    for i, (bg, style, name) in enumerate(((WHITE, 'colour', 'Colour'), ('sky', 'on-sky', 'On sky'), (INK, 'colour', 'On ink'), (WHITE, INK, 'One colour'))):
        x = 60 + i * 580
        tile = mark(480, style, bg)
        m = Image.new('L', (480, 480), 0)
        ImageDraw.Draw(m).rounded_rectangle((0, 0, 479, 479), radius=28, fill=255)
        img.paste(tile, (x, 60), m)
        d.rounded_rectangle((x, 60, x + 479, 539), radius=28, outline=(226, 231, 238, 255), width=2)
        cap(name, x, 556)

    # Row 2: lockups.
    y = 640
    card((60, y, 1220, y + 420), WHITE + (255,))
    place(img, lockup('horizontal', 1000), 640, y + 210)
    cap('Horizontal lockup', 60, y + 436)
    card((1260, y, 1780, y + 420), WHITE + (255,))
    place(img, lockup('stacked', 420), 1520, y + 210)
    cap('Stacked', 1260, y + 436)
    card((1820, y, 2340, y + 420), INK + (255,))
    place(img, lockup('stacked', 420, 'on-dark'), 2080, y + 210)
    cap('On ink', 1820, y + 436)

    # Row 3: dark and sky lockups, small sizes.
    y = 1160
    card((60, y, 800, y + 300), INK + (255,))
    place(img, lockup('horizontal', 640, 'on-dark'), 430, y + 150)
    tile = sky_plate(740, 300)
    m = Image.new('L', (740, 300), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, 739, 299), radius=28, fill=255)
    img.paste(tile, (840, y), m)
    place(img, lockup('horizontal', 640, 'on-sky'), 1210, y + 150)
    card((1620, y, 2340, y + 300), WHITE + (255,))
    x = 1660
    for s in (128, 64, 48, 32, 24, 16):
        img.alpha_composite(mark(s), (x, y + 180 - s))
        x += s + 30
    x = 1660
    for s in (64, 48, 32, 24, 16):
        img.alpha_composite(mark(s, 'on-sky', 'sky'), (x, y + 270 - s))
        x += s + 24
    for s in (64, 48, 32, 24, 16):
        img.alpha_composite(mark(s, INK), (x + 40, y + 270 - s))
        x += s + 24
    cap('Lockups on ink and on sky', 60, y + 316)
    cap('16 to 128 pixels', 1620, y + 316)

    # Row 4: colours and social.
    y = 1560
    swatches = [(SKY, 'Sky', WHITE), (SKY_LIGHT, 'Sky light', INK), (SKY_DEEP, 'Sky deep', WHITE), (SKY_TEXT, 'Sky text', WHITE), (INK, 'Ink', WHITE)]
    for i, (c, name, on) in enumerate(swatches):
        x = 60 + i * 236
        d.rounded_rectangle((x, y, x + 216, y + 216), radius=24, fill=c + (255,))
        d.text((x + 20, y + 140), name, font=label, fill=on + (255,))
        d.text((x + 20, y + 172), hexc(c), font=label, fill=on + (255,))
    for i, c in enumerate(FACETS):
        x = 60 + i * 295
        d.rounded_rectangle((x, y + 240, x + 275, y + 320), radius=20, fill=c + (255,))
        d.text((x + 20, y + 264), hexc(c), font=label, fill=(INK if i == 0 else WHITE) + (255,))
    cap('Colours, and the four facets', 60, y + 336)
    b = banner(1500, 500, 760).resize((960, 320), Image.LANCZOS)
    m = Image.new('L', (960, 320), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, 959, 319), radius=24, fill=255)
    img.paste(b, (1380, y), m)
    cap('Banner', 1380, y + 336)
    img.convert('RGB').save(OUT / 'preview.png', optimize=True)


def main():
    write_svgs()

    for folder, style, bg in (('transparent', 'colour', None), ('white-bg', 'colour', WHITE), ('sky-bg', 'on-sky', 'sky')):
        d = OUT / 'png' / 'mark' / folder
        d.mkdir(parents=True, exist_ok=True)
        for size in (16, 24, 32, 48, 64, 128, 256, 512, 1024):
            im = mark(size, style, bg)
            (im if bg is None else im.convert('RGB')).save(d / f'paperkite-mark-{size}.png', optimize=True)
    d = OUT / 'png' / 'mark' / 'mono'
    d.mkdir(parents=True, exist_ok=True)
    for name, colour in (('dark', INK), ('white', WHITE)):
        for size in (32, 128, 512):
            mark(size, colour).save(d / f'paperkite-mark-mono-{name}-{size}.png', optimize=True)

    for kind in ('horizontal', 'stacked'):
        d = OUT / 'png' / f'lockup-{kind}'
        d.mkdir(parents=True, exist_ok=True)
        for width in (512, 1024, 2048):
            lockup(kind, width).save(d / f'paperkite-{kind}-transparent-{width}.png', optimize=True)
            lockup(kind, width, 'white').save(d / f'paperkite-{kind}-white-transparent-{width}.png', optimize=True)
            lockup(kind, width, 'colour', WHITE).convert('RGB').save(d / f'paperkite-{kind}-white-bg-{width}.png', optimize=True)
            lockup(kind, width, 'on-dark', INK).convert('RGB').save(d / f'paperkite-{kind}-dark-bg-{width}.png', optimize=True)

    d = OUT / 'favicon'
    d.mkdir(parents=True, exist_ok=True)
    write_ico(d / 'favicon.ico', [mark(s) for s in (16, 32, 48)])
    mark(180, 'on-sky', 'sky', fill=0.68).convert('RGB').save(d / 'apple-touch-icon-180.png', optimize=True)
    mark(192, 'on-sky', 'sky', fill=0.62).convert('RGB').save(d / 'icon-192.png', optimize=True)   # inside the "maskable" safe zone
    mark(512, 'on-sky', 'sky', fill=0.62).convert('RGB').save(d / 'icon-512.png', optimize=True)

    d = OUT / 'social'
    d.mkdir(parents=True, exist_ok=True)
    avatar(400).save(d / 'avatar-400.png', optimize=True)
    banner(1500, 500, 760).save(d / 'banner-1500x500.png', optimize=True)
    banner(1584, 396, 700).save(d / 'banner-1584x396.png', optimize=True)
    banner(1200, 630, 820).save(d / 'og-1200x630.png', optimize=True)

    preview()
    print('PaperKite kit written to', OUT)


if __name__ == '__main__':
    main()

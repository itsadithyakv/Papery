"""
Draws Papery's mark and every icon file made from it.

The mark: a sheet of paper with its corner folded down, cut so the sheet itself is the letter P.
The folded flap sits where the P's counter would be, and a second sheet shows behind it.
On the app icon the P is white on a sky-blue plate; the "unplated" taskbar icons are the mark alone in blue.

Everything is described once, on a 100 x 100 grid (the functions below), and written out as:
  src/Papery.App/Assets/*            every PNG the MSIX package and the window need, plus Papery.ico
  branding/logo/papery-logo-N.png    16 to 1024, plus papery.ico
  branding/logo/papery-logo.svg      the master, and papery-logo-mono.svg / papery-mark.svg
  branding/store/StoreLogo-*, PosterArt-*   Store listing art (the hero art is make_hero_art.py)

Shapes are drawn four times too big and shrunk with LANCZOS, so edges come out smooth.
Needs Python 3 with Pillow.   python tools/make_icons.py
"""
import io
import math
import struct
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / 'src' / 'Papery.App' / 'Assets'
LOGO = ROOT / 'branding' / 'logo'
STORE = ROOT / 'branding' / 'store'
FONT = r'C:\Windows\Fonts\SegUIVar.ttf'

# ---------------------------------------------------------------- brand colours (see docs/DESIGN.md)
SKY_LIGHT = (86, 190, 255)     # #56BEFF  top of the plate
SKY = (31, 156, 240)           # #1F9CF0  the brand colour
SKY_DEEP = (11, 111, 204)      # #0B6FCC  bottom of the plate; text and buttons on light surfaces
SKY_INK = (7, 78, 150)         # #074E96  the flap on the mark alone
SKY_PALE = (168, 216, 252)     # #A8D8FC  the flap on the plate
NAVY = (13, 27, 42)            # #0D1B2A  headline ink
WHITE = (255, 255, 255)

SS = 4  # supersampling


# ---------------------------------------------------------------- geometry, on a 100 x 100 grid

PLATE_RADIUS = 23

# (x, y, corner radius), clockwise.
P_SHEET = [(22, 13, 5.5), (54, 13, 2.5), (76, 35, 2.5), (76, 61, 5.5), (46, 61, 2), (46, 86, 5.5), (22, 86, 5.5)]
FLAP = [(54, 13, 2.5), (76, 35, 2.5), (54, 35, 4.5)]
BACK_SHEET = [(33, 28, 5.5), (82, 28, 5.5), (82, 90, 6.5), (33, 90, 5.5)]

# The same idea with fewer, heavier parts: used at 16 to 24 pixels, where the second sheet would be mush.
P_SHEET_SMALL = [(23, 13, 5), (54, 13, 2), (79, 38, 2), (79, 62, 5), (48, 62, 2), (48, 87, 5), (23, 87, 5)]
FLAP_SMALL = [(54, 13, 2), (79, 38, 2), (54, 38, 4)]


def _unit(ax, ay, bx, by):
    d = math.hypot(bx - ax, by - ay)
    return (bx - ax) / d, (by - ay) / d


def corners(points):
    """For each corner: where its arc starts and ends, the radius, and which way it turns."""
    out = []
    n = len(points)
    for i, (x, y, r) in enumerate(points):
        px, py, _ = points[i - 1]
        nx, ny, _ = points[(i + 1) % n]
        ux, uy = _unit(x, y, px, py)
        vx, vy = _unit(x, y, nx, ny)
        angle = math.acos(max(-1, min(1, ux * vx + uy * vy)))
        d = r / math.tan(angle / 2)
        start = (x + ux * d, y + uy * d)
        end = (x + vx * d, y + vy * d)
        bx, by = _unit(0, 0, ux + vx, uy + vy)
        centre = (x + bx * r / math.sin(angle / 2), y + by * r / math.sin(angle / 2))
        sweep = 1 if (-ux) * vy - (-uy) * vx > 0 else 0
        out.append((start, end, r, centre, sweep))
    return out


def outline(points, steps=14):
    """The rounded shape as a list of points, for Pillow."""
    pts = []
    for start, end, r, (cx, cy), sweep in corners(points):
        a0 = math.atan2(start[1] - cy, start[0] - cx)
        a1 = math.atan2(end[1] - cy, end[0] - cx)
        da = (a1 - a0 + math.pi) % (2 * math.pi) - math.pi
        for k in range(steps + 1):
            a = a0 + da * k / steps
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def path_data(points):
    """The same shape as path data, which SVG and XAML both read."""
    parts = []
    for i, (start, end, r, _, sweep) in enumerate(corners(points)):
        parts.append(f"{'M' if i == 0 else 'L'} {start[0]:.2f},{start[1]:.2f}")
        parts.append(f'A {r:g},{r:g} 0 0 {sweep} {end[0]:.2f},{end[1]:.2f}')
    return ' '.join(parts) + ' Z'


# ---------------------------------------------------------------- drawing

def _gradient(size, c0, c1, p0=(0.0, 0.0), p1=(1.0, 1.0)):
    """A straight blend from c0 at p0 to c1 at p1 (both as fractions of the square)."""
    n = 128
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    length = dx * dx + dy * dy
    ramp = Image.new('L', (n, n))
    ramp.putdata([
        round(255 * max(0.0, min(1.0, (((x + 0.5) / n - p0[0]) * dx + ((y + 0.5) / n - p0[1]) * dy) / length)))
        for y in range(n) for x in range(n)])
    ramp = ramp.resize((size, size), Image.BICUBIC)
    return Image.composite(Image.new('RGB', (size, size), c1), Image.new('RGB', (size, size), c0), ramp)


def _mask(size, points, alpha=255):
    m = Image.new('L', (size, size), 0)
    k = size / 100
    ImageDraw.Draw(m).polygon([(x * k, y * k) for x, y in outline(points)], fill=alpha)
    return m


def _plate_mask(size):
    m = Image.new('L', (size, size), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size - 1, size - 1), radius=PLATE_RADIUS * size / 100, fill=255)
    return m


def mark(size, plated=True, mono=None):
    """The mark as an RGBA square. plated: on the blue plate. mono: one flat colour, no plate."""
    big = max(size * SS, 256)
    small = size <= 24
    sheet, flap = (P_SHEET_SMALL, FLAP_SMALL) if small else (P_SHEET, FLAP)
    img = Image.new('RGBA', (big, big), (0, 0, 0, 0))

    def lay(fill, mask):
        layer = fill if isinstance(fill, Image.Image) else Image.new('RGB', (big, big), fill)
        img.alpha_composite(Image.merge('RGBA', (*layer.split(), mask)))

    if mono:
        if not small:
            lay(mono, ImageChops.subtract(_mask(big, BACK_SHEET, 90), _mask(big, sheet)))
        lay(mono, ImageChops.subtract(_mask(big, sheet), _mask(big, flap)))
        lay(mono, _mask(big, flap, 130))
    elif plated:
        plate = _plate_mask(big)
        lay(_gradient(big, SKY_LIGHT, SKY_DEEP, (0.1, 0.0), (0.9, 1.0)), plate)
        # A soft light from the top edge, so the plate isn't flat.
        glow = Image.new('L', (big, big), 0)
        ImageDraw.Draw(glow).ellipse((-0.3 * big, -0.75 * big, 1.3 * big, 0.45 * big), fill=46)
        glow = glow.filter(ImageFilter.GaussianBlur(big * 0.06))
        lay(WHITE, ImageChops.multiply(glow, plate))
        if not small:
            lay(WHITE, _mask(big, BACK_SHEET, 74))
            # The front sheet throws a faint shadow on the one behind.
            shade = _mask(big, sheet, 70).filter(ImageFilter.GaussianBlur(big * 0.022))
            shade = ImageChops.offset(shade, round(big * 0.012), round(big * 0.02))
            lay(SKY_INK, ImageChops.multiply(shade, plate))
        lay(_gradient(big, WHITE, (232, 244, 255), (0.3, 0.1), (0.7, 0.9)), _mask(big, sheet))
        lay(_gradient(big, SKY_PALE, (96, 182, 246), (0.55, 0.36), (0.75, 0.16)), _mask(big, flap))
    else:
        if not small:
            lay((150, 211, 255), ImageChops.subtract(_mask(big, BACK_SHEET, 225), _mask(big, sheet)))
        lay(_gradient(big, SKY_LIGHT, SKY_DEEP, (0.2, 0.1), (0.8, 0.95)), _mask(big, sheet))
        lay(_gradient(big, SKY_INK, SKY_DEEP, (0.55, 0.36), (0.75, 0.16)), _mask(big, flap))

    return img.resize((size, size), Image.LANCZOS)


def canvas_with_mark(w, h, scale=1.0, plated=True, background=None):
    """A w x h image with the mark centred at `scale` of the shorter side."""
    img = Image.new('RGBA', (w, h), background or (0, 0, 0, 0))
    s = max(1, round(min(w, h) * scale))
    img.alpha_composite(mark(s, plated), ((w - s) // 2, (h - s) // 2))
    return img


def write_ico(path, frames):
    """A multi-size .ico with PNG frames (Windows Vista and later)."""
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
    for _, data in blobs:
        out += data
    Path(path).write_bytes(out)


# ---------------------------------------------------------------- SVG

def write_svgs():
    p, f, b = path_data(P_SHEET), path_data(FLAP), path_data(BACK_SHEET)
    hexc = lambda c: '#%02X%02X%02X' % c  # noqa: E731
    (LOGO / 'papery-logo.svg').write_text(f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">
  <defs>
    <linearGradient id="plate" x1="0.1" y1="0" x2="0.9" y2="1"><stop offset="0" stop-color="{hexc(SKY_LIGHT)}"/><stop offset="1" stop-color="{hexc(SKY_DEEP)}"/></linearGradient>
    <linearGradient id="sheet" x1="0.3" y1="0.1" x2="0.7" y2="0.9"><stop offset="0" stop-color="#FFFFFF"/><stop offset="1" stop-color="#E8F4FF"/></linearGradient>
    <linearGradient id="flap" x1="54" y1="35" x2="76" y2="13" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="{hexc(SKY_PALE)}"/><stop offset="1" stop-color="#60B6F6"/></linearGradient>
  </defs>
  <rect width="100" height="100" rx="{PLATE_RADIUS}" fill="url(#plate)"/>
  <path d="{b}" fill="#FFFFFF" fill-opacity="0.29"/>
  <path d="{p}" fill="url(#sheet)"/>
  <path d="{f}" fill="url(#flap)"/>
</svg>
''', encoding='utf-8')
    (LOGO / 'papery-mark.svg').write_text(f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100">
  <defs>
    <linearGradient id="sheet" x1="0.2" y1="0.1" x2="0.8" y2="0.95"><stop offset="0" stop-color="{hexc(SKY_LIGHT)}"/><stop offset="1" stop-color="{hexc(SKY_DEEP)}"/></linearGradient>
  </defs>
  <path d="{b}" fill="#96D3FF"/>
  <path d="{p}" fill="url(#sheet)"/>
  <path d="{f}" fill="{hexc(SKY_INK)}"/>
</svg>
''', encoding='utf-8')
    (LOGO / 'papery-logo-mono.svg').write_text(f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" fill="currentColor">
  <defs><mask id="cut"><rect width="100" height="100" fill="#FFF"/><path d="{p}" fill="#000"/></mask></defs>
  <path d="{b}" opacity="0.35" mask="url(#cut)"/>
  <path d="{p} {f}" fill-rule="evenodd"/>
  <path d="{f}" opacity="0.5"/>
</svg>
''', encoding='utf-8')


# ---------------------------------------------------------------- Store art (logos and posters)

def font(size, style):
    f = ImageFont.truetype(FONT, size)
    f.set_variation_by_name(style)
    return f


def sky_background(w, h):
    """Near-white at the top, a soft sky at the bottom, with a brighter pool of light: the backdrop of all Store art."""
    s = max(w, h)
    img = _gradient(s, (250, 252, 255), (206, 232, 252), (0.5, 0.0), (0.5, 1.0)).resize((w, h))
    pool = Image.new('L', (w, h), 0)
    ImageDraw.Draw(pool).ellipse((w * 0.15, -h * 0.5, w * 1.1, h * 0.6), fill=150)
    pool = pool.filter(ImageFilter.GaussianBlur(min(w, h) * 0.16))
    img.paste(WHITE, (0, 0), pool)
    return img.convert('RGBA')


def store_logo(size):
    """Square Store logo / box art: the mark, full bleed (the Store rounds the corners itself)."""
    big = size * 2 if size < 1024 else size
    plate = _gradient(big, SKY_LIGHT, SKY_DEEP, (0.1, 0.0), (0.9, 1.0)).convert('RGBA')
    glow = Image.new('L', (big, big), 0)
    ImageDraw.Draw(glow).ellipse((-0.3 * big, -0.75 * big, 1.3 * big, 0.45 * big), fill=46)
    plate.paste(WHITE, (0, 0), glow.filter(ImageFilter.GaussianBlur(big * 0.06)))
    # The mark's own plate is transparent here: take the sheets only, a little smaller than on the icon.
    inner = round(big * 0.84)
    sheets = mark_sheets(inner)
    plate.alpha_composite(sheets, ((big - inner) // 2, (big - inner) // 2))
    return plate.resize((size, size), Image.LANCZOS).convert('RGB')


def mark_sheets(size):
    """The white sheets of the plated mark, without the plate."""
    big = max(size * 2, 256)
    img = Image.new('RGBA', (big, big), (0, 0, 0, 0))

    def lay(fill, mask):
        layer = fill if isinstance(fill, Image.Image) else Image.new('RGB', (big, big), fill)
        img.alpha_composite(Image.merge('RGBA', (*layer.split(), mask)))

    lay(WHITE, _mask(big, BACK_SHEET, 74))
    shade = _mask(big, P_SHEET, 70).filter(ImageFilter.GaussianBlur(big * 0.022))
    lay(SKY_INK, ImageChops.offset(shade, round(big * 0.012), round(big * 0.02)))
    lay(_gradient(big, WHITE, (232, 244, 255), (0.3, 0.1), (0.7, 0.9)), _mask(big, P_SHEET))
    lay(_gradient(big, SKY_PALE, (96, 182, 246), (0.55, 0.36), (0.75, 0.16)), _mask(big, FLAP))
    return img.resize((size, size), Image.LANCZOS)


def soft_shadow(img, box, radius, blur, offset, colour=(20, 70, 130), alpha=70):
    """A blurred rounded shadow under `box` (x0, y0, x1, y1)."""
    x0, y0, x1, y1 = box
    pad = blur * 3
    layer = Image.new('RGBA', (x1 - x0 + pad * 2, y1 - y0 + pad * 2), (0, 0, 0, 0))
    ImageDraw.Draw(layer).rounded_rectangle((pad, pad, pad + x1 - x0, pad + y1 - y0), radius=radius, fill=colour + (alpha,))
    layer = layer.filter(ImageFilter.GaussianBlur(blur))
    img.alpha_composite(layer, (x0 - pad, y0 - pad + offset))


def poster(w, h):
    """9:16 poster: the icon, the name, one line."""
    img = sky_background(w, h)
    d = ImageDraw.Draw(img)
    s = round(w * 0.44)
    x, y = (w - s) // 2, round(h * 0.27)
    soft_shadow(img, (x, y, x + s, y + s), round(s * 0.23), round(s * 0.09), round(s * 0.07), alpha=85)
    img.alpha_composite(mark(s), (x, y))
    name = font(round(w * 0.165), 'Bold Display')
    line = font(round(w * 0.05), 'Regular')
    d.text((w / 2, y + s + h * 0.085), 'Papery', font=name, fill=NAVY, anchor='mm')
    d.text((w / 2, y + s + h * 0.178), 'Read, edit and sign PDFs', font=line, fill=(74, 92, 112), anchor='mm')
    return img.convert('RGB')


# ---------------------------------------------------------------- everything

def main():
    for d in (ASSETS, LOGO, STORE):
        d.mkdir(parents=True, exist_ok=True)

    for scale in (100, 200, 400):
        k = scale // 100
        canvas_with_mark(44 * k, 44 * k).save(ASSETS / f'Square44x44Logo.scale-{scale}.png')
        canvas_with_mark(150 * k, 150 * k, 0.6).save(ASSETS / f'Square150x150Logo.scale-{scale}.png')
        canvas_with_mark(310 * k, 150 * k, 0.6).save(ASSETS / f'Wide310x150Logo.scale-{scale}.png')
        canvas_with_mark(71 * k, 71 * k, 0.7).save(ASSETS / f'SmallTile.scale-{scale}.png')
        canvas_with_mark(310 * k, 310 * k, 0.5).save(ASSETS / f'LargeTile.scale-{scale}.png')
        canvas_with_mark(50 * k, 50 * k).save(ASSETS / f'StoreLogo.scale-{scale}.png')
        canvas_with_mark(620 * k, 300 * k, 0.4).save(ASSETS / f'SplashScreen.scale-{scale}.png')

    # Plain files for the app's own UI (title bar, About).
    mark(32).save(ASSETS / 'AppIcon-32.png')
    mark(64).save(ASSETS / 'AppIcon-64.png')

    # Taskbar, Start and File Explorer. "Unplated" is the mark alone, which Windows shows without a backplate.
    frames = []
    for t in (16, 20, 24, 32, 40, 48, 64, 256):
        plated = mark(t)
        plated.save(ASSETS / f'Square44x44Logo.targetsize-{t}.png')
        bare = mark(t, plated=False)
        bare.save(ASSETS / f'Square44x44Logo.targetsize-{t}_altform-unplated.png')
        bare.save(ASSETS / f'Square44x44Logo.targetsize-{t}_altform-lightunplated.png')
        frames.append(plated)
    write_ico(ASSETS / 'Papery.ico', frames)
    write_ico(LOGO / 'papery.ico', frames)

    for size in (16, 24, 32, 44, 48, 64, 128, 256, 512, 1024):
        mark(size).save(LOGO / f'papery-logo-{size}.png')
    mark(512, plated=False).save(LOGO / 'papery-mark-512.png')
    write_svgs()

    for size in (71, 150, 300, 1080, 2160):
        store_logo(size).save(STORE / f'StoreLogo-1x1-{size}x{size}.png', optimize=True)
    big = poster(1440, 2160)
    big.save(STORE / 'PosterArt-9x16-1440x2160.png', optimize=True)
    big.resize((720, 1080), Image.LANCZOS).save(STORE / 'PosterArt-9x16-720x1080.png', optimize=True)

    print('XAML path data for Controls/LogoMark.xaml:')
    print('  back :', path_data(BACK_SHEET))
    print('  sheet:', path_data(P_SHEET))
    print('  flap :', path_data(FLAP))
    print('Icons written to', ASSETS, 'and', LOGO)


if __name__ == '__main__':
    main()

"""
Turns the app screenshots in branding/screenshots into the Store images in branding/store-screenshots.

One idea per image: a short bold headline (five words at most), one quiet line under it, and the app, large.
The app sits in a glass-edged card that runs off the bottom of the frame, so what's on screen is big enough to
read when the Store shows the image small. Where the whole window would make the point tiny (a dialog, a list),
the card looks at just that part of the window (`zoom`, `left`, `top` below).

Three backdrops keep the set in one family: the first image is the hero, on deep sky with white words, made to
be clicked; the light-theme images sit on a pale sky; the dark-theme ones on a night sky.

Needs Python 3 with Pillow. Run after tools/Make-Screenshots.ps1:
    python tools/make_store_art.py
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
from make_icons import NAVY, SKY_DEEP, WHITE, _gradient, font, mark, sky_background, soft_shadow  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SHOTS = ROOT / 'branding' / 'screenshots'
OUT = ROOT / 'branding' / 'store-screenshots'

W, H = 3840, 2160
QUIET = (72, 90, 112)
SKY_ON_DARK = (91, 187, 255)
CARD_W = 3000              # the card: 78% of the frame wide
CARD_TOP = 510
RADIUS = 36

# (file, screenshot, theme, headline, the word in sky blue, the quiet line, how the card looks at the window).
# zoom 1 shows the window's full width; left and top (fractions of the screenshot) say where a zoomed card looks.
# Store order: best first. Image one is hero(), below.
SLIDES = [
    ('02-home', '01-home-tools', 'Light', 'Pick up where you left off', 'left', 'Recent files first, and a search that knows what you mean', dict(zoom=1.18, left=0.1)),
    ('03-tools-pane', '02-reading', 'Light', 'The right tool, right there', 'right', 'Find any tool by name, beside your page', dict()),
    ('04-redact', '07-redact', 'Light', 'Private stays private', 'private', 'Redaction that really removes it', dict(zoom=1.3)),
    ('05-organise', '03-organise', 'Light', 'Pages in the right order', 'order', 'Reorder, turn, delete and extract', dict(zoom=1.1, left=0.02)),
    ('06-merge', '06-merge', 'Light', 'Many files, one PDF', 'one', 'With a bookmark for each file', dict(zoom=1.3, left=0.13, top=0.045)),
    ('07-compress', '05-compress', 'Light', 'Smaller files, still sharp', 'Smaller', 'Fit under any size you choose', dict(zoom=1.5, left=0.167, top=0.145)),
    ('08-filters', '09-filters', 'Light', 'Scans, cleaned up', 'cleaned', 'Whiter paper, darker text, no shadows', dict(zoom=1.25, left=0.1, top=0.13)),
    ('09-annotate', '08-annotate', 'Dark', 'Mark up anything', 'anything', 'Highlight, draw, stamp and comment', dict()),
    ('10-present', '10-present', 'Dark', 'Present from the PDF', 'Present', 'Clicker, black screen, second screen', dict(fit=True)),
]


# ---------------------------------------------------------------- backdrops

def glow(img, box, colour, strength, blur):
    pool = Image.new('L', img.size, 0)
    ImageDraw.Draw(pool).ellipse(box, fill=strength)
    img.paste(colour, (0, 0), pool.filter(ImageFilter.GaussianBlur(blur)))


def deep_sky():
    """The hero's backdrop: the icon's own blues, with light from the upper left."""
    img = _gradient(W, (64, 174, 250), (8, 92, 184), (0.0, 0.0), (0.9, 0.62)).resize((W, H))
    glow(img, (-W * 0.35, -H * 0.9, W * 0.6, H * 0.55), WHITE, 58, 420)
    glow(img, (W * 0.55, H * 0.55, W * 1.4, H * 1.7), (5, 62, 136), 90, 420)
    return img.convert('RGBA')


def night_sky():
    """Behind dark-theme screenshots: ink, with a little blue light at the top."""
    img = _gradient(W, (19, 38, 62), (9, 18, 30), (0.5, 0.0), (0.5, 0.6)).resize((W, H))
    glow(img, (W * 0.1, -H * 0.75, W * 0.9, H * 0.35), (31, 120, 200), 70, 380)
    return img.convert('RGBA')


# ---------------------------------------------------------------- the card

def trim_capture_edge(shot):
    """Screen captures can carry a few pixels of black window border; take those off, and nothing else."""
    grey = shot.convert('L')
    w, h = grey.size

    def dark(box):
        return max(grey.crop(box).getextrema()) < 14

    left = top = 0
    right, bottom = w, h
    for _ in range(24):
        if dark((left, 0, left + 1, h)):
            left += 1
        if dark((right - 1, 0, right, h)):
            right -= 1
        if dark((0, top, w, top + 1)):
            top += 1
        if dark((0, bottom - 1, w, bottom)):
            bottom -= 1
    return shot.crop((left, top, right, bottom))


def load(shot, theme):
    return trim_capture_edge(Image.open(SHOTS / f'{shot}-{theme}.png').convert('RGB'))


def card(img, shot, x, y, w, h, scale, sx=0.0, sy=0.0, dark=False):
    """Shows the part of `shot` that starts at (sx, sy), at `scale` times its size, in a rounded card at
    (x, y, w, h), lifted by a soft shadow only: no outline or glass edge. It may run off the right and bottom."""
    part = shot.crop((round(sx), round(sy), round(sx + w / scale), round(sy + h / scale))).resize((w, h), Image.LANCZOS)
    tint = (4, 12, 24) if dark else (16, 58, 116)
    soft_shadow(img, (x + 50, y + 80, x + w - 50, y + h), RADIUS, 100, 80, colour=tint, alpha=110 if dark else 84)   # wide and soft
    soft_shadow(img, (x + 6, y + 8, x + w - 6, y + h), RADIUS, 18, 12, colour=tint, alpha=70)                         # close
    mask = Image.new('L', (w * 2, h * 2), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, w * 2 - 1, h * 2 - 1), radius=RADIUS * 2, fill=255)
    img.paste(part, (x, y), mask.resize((w, h), Image.LANCZOS))


def window(img, shot, dark, zoom=1.0, left=0.0, top=0.0, fit=False):
    """The card under the headline. It runs off the bottom of the frame unless `fit` asks for the whole screenshot."""
    if fit:
        room = H - CARD_TOP - 110
        scale = min(CARD_W / shot.width, room / shot.height)
        w, h = round(shot.width * scale), round(shot.height * scale)
        card(img, shot, (W - w) // 2, CARD_TOP, w, h, scale, dark=dark)
        return
    scale = CARD_W / shot.width * zoom
    sx, sy = left * shot.width, top * shot.height
    h = min(H - CARD_TOP + 120, round((shot.height - sy) * scale))
    card(img, shot, (W - CARD_W) // 2, CARD_TOP, CARD_W, h, scale, sx, sy, dark)


# ---------------------------------------------------------------- words

def headline(draw, text, accent, y, ink, accent_ink):
    """One centred line; one word of it in the brand blue."""
    size = 184
    while size > 96 and draw.textlength(text, font=font(size, 'Bold Display')) > W - 480:
        size -= 4
    face = font(size, 'Bold Display')
    x = (W - draw.textlength(text, font=face)) / 2
    for word in text.split(' '):
        draw.text((x, y), word, font=face, fill=accent_ink if word.strip('.,') == accent else ink, anchor='ls')
        x += draw.textlength(word + ' ', font=face)


def save(img, name):
    OUT.mkdir(parents=True, exist_ok=True)
    img.convert('RGB').save(OUT / f'{name}.png', optimize=True)
    print('Saved', name)


def slide(name, shot, theme, text, accent, below, look):
    dark = theme == 'Dark'
    img = night_sky() if dark else sky_background(W, H)
    draw = ImageDraw.Draw(img, 'RGBA')
    headline(draw, text, accent, 262, WHITE if dark else NAVY, SKY_ON_DARK if dark else SKY_DEEP)
    draw.text((W / 2, 384), below, font=font(68, 'Regular'), fill=(170, 188, 210) if dark else QUIET, anchor='ms')
    window(img, load(shot, theme), dark, **look)
    save(img, name)


# ---------------------------------------------------------------- the hero

def hero():
    """Image one, the one most people judge Papery by: what it is, not one feature. The whole window (a real
    contract just signed, the toolbar and the tools pane) beside a broad promise; free signing is the
    supporting line."""
    img = deep_sky()
    shot = load('11-signed', 'Light')

    # The whole window, so the app itself is the picture; nothing cut off.
    scale = 2304 / shot.width
    w, h = round(shot.width * scale), round(shot.height * scale)
    card(img, shot, 1440, (H - h) // 2 + 40, w, h, scale)

    draw = ImageDraw.Draw(img, 'RGBA')
    left = 170
    img.alpha_composite(mark(120), (left, 430))      # whose app this is
    draw.text((left + 120 + 32, 430 + 60), 'Papery', font=font(88, 'Semibold Display'), fill=WHITE, anchor='lm')

    big = font(200, 'Bold Display')
    draw.text((left - 6, 960), 'Read, sign,', font=big, fill=WHITE, anchor='ls')
    draw.text((left - 6, 1200), 'edit, merge.', font=big, fill=WHITE, anchor='ls')

    line = font(74, 'Regular')
    soft = (232, 244, 255)
    draw.text((left, 1420), 'Every PDF tool in one calm app.', font=line, fill=soft, anchor='ls')
    draw.text((left, 1525), 'Free to read and sign.', font=line, fill=soft, anchor='ls')
    save(img, '01-papery')


if __name__ == '__main__':
    hero()
    for row in SLIDES:
        slide(*row)

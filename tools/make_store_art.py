"""
Turns the app screenshots in branding/screenshots into the Store images in branding/store-screenshots.

One idea per image: a short bold headline (five words at most), one quiet line under it, and the whole app
window, large (two thirds of the frame wide), on a soft sky backdrop. Nothing else: no doodles, no stickers.
The window is never cropped; it gets rounded corners, a hairline edge and a soft two-part shadow.

Needs Python 3 with Pillow. Run after tools/Make-Screenshots.ps1:
    python tools/make_store_art.py
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
from make_icons import NAVY, SKY_DEEP, font, sky_background, soft_shadow  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SHOTS = ROOT / 'branding' / 'screenshots'
OUT = ROOT / 'branding' / 'store-screenshots'

W, H = 3840, 2160
QUIET = (84, 100, 120)
WINDOW_W = 2560            # two thirds of the frame
WINDOW_TOP = 452
RADIUS = 28

# (file, screenshot, theme, headline, the word in sky blue, the quiet line). Store order: best first.
SLIDES = [
    ('01-sign', '04-fill-and-sign', 'Light', 'Sign it. Send it.', 'Sign', 'Signing and filling in forms is free'),
    ('02-every-tool', '01-home-tools', 'Light', 'Every PDF tool. One app.', 'One', 'Free to read and sign. Pay once for the rest.'),
    ('03-tools-pane', '02-reading', 'Light', 'The right tool, right there', 'right', 'Find any tool by name, beside your page'),
    ('04-redact', '07-redact', 'Light', 'Private stays private', 'private', 'Redaction that really removes it'),
    ('05-organise', '03-organise', 'Light', 'Pages in the right order', 'order', 'Reorder, turn, delete and extract'),
    ('06-merge', '06-merge', 'Light', 'Many files, one PDF', 'one', 'With a bookmark for each file'),
    ('07-compress', '05-compress', 'Light', 'Smaller files, still sharp', 'Smaller', 'Fit under any size you choose'),
    ('08-filters', '09-filters', 'Light', 'Scans, cleaned up', 'cleaned', 'Whiter paper, darker text, no shadows'),
    ('09-annotate', '08-annotate', 'Dark', 'Mark up anything', 'anything', 'Highlight, draw, stamp and comment'),
    ('10-present', '10-present', 'Dark', 'Present from the PDF', 'Present', 'Clicker, black screen, second screen'),
]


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


def window(img, shot_path):
    """The whole screenshot, centred under the headline, as if it were a window lifted off the page."""
    shot = trim_capture_edge(Image.open(shot_path).convert('RGB'))
    w = WINDOW_W
    h = round(shot.height * w / shot.width)
    room = H - WINDOW_TOP - 96
    if h > room:  # a taller screenshot shrinks to fit; it is never cut
        h = room
        w = round(shot.width * h / shot.height)
    shot = shot.resize((w, h), Image.LANCZOS)
    x, y = (W - w) // 2, WINDOW_TOP

    soft_shadow(img, (x + 40, y + 60, x + w - 40, y + h), RADIUS, 90, 70, colour=(16, 62, 120), alpha=80)   # the wide, soft one
    soft_shadow(img, (x + 6, y + 6, x + w - 6, y + h), RADIUS, 16, 10, colour=(16, 50, 96), alpha=60)       # the close one
    mask = Image.new('L', (w * 2, h * 2), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, w * 2 - 1, h * 2 - 1), radius=RADIUS * 2, fill=255)
    img.paste(shot, (x, y), mask.resize((w, h), Image.LANCZOS))
    ImageDraw.Draw(img).rounded_rectangle((x, y, x + w - 1, y + h - 1), radius=RADIUS, outline=(18, 44, 78, 70), width=2)


def headline(draw, text, accent, y):
    """One centred line; one word of it in the brand blue."""
    size = 168
    while size > 96 and draw.textlength(text, font=font(size, 'Bold Display')) > W - 480:
        size -= 4
    face = font(size, 'Bold Display')
    x = (W - draw.textlength(text, font=face)) / 2
    for i, word in enumerate(text.split(' ')):
        bare = word.strip('.,')
        draw.text((x, y), word, font=face, fill=SKY_DEEP if bare == accent else NAVY, anchor='ls')
        x += draw.textlength(word + ' ', font=face)


def slide(name, shot, theme, text, accent, below):
    img = sky_background(W, H)
    draw = ImageDraw.Draw(img, 'RGBA')
    headline(draw, text, accent, 250)
    draw.text((W / 2, 362), below, font=font(64, 'Regular'), fill=QUIET, anchor='ms')
    window(img, SHOTS / f'{shot}-{theme}.png')
    OUT.mkdir(parents=True, exist_ok=True)
    img.convert('RGB').save(OUT / f'{name}.png', optimize=True)


if __name__ == '__main__':
    for row in SLIDES:
        slide(*row)
        print('Saved', row[0])

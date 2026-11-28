"""
Makes the Store's 1:1 box art (branding/store/BoxArt-1x1-*.png): the large square tile in Store collections and search.

Richer than the plain logo tile, and still the logo at a glance: the white Papery "P" sheet, lifted off a deep sky
with a soft shadow, loose sheets of paper fanned out behind it, and light falling from the upper left.
No words: the Store puts the name on it. Full bleed: the Store rounds the corners.

    python tools/make_box_art.py
"""
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
from make_icons import BACK_SHEET, FLAP, P_SHEET, SKY_DEEP, SKY_INK, SKY_LIGHT, SKY_PALE, WHITE, _gradient, _mask  # noqa: E402

OUT = Path(__file__).resolve().parent.parent / 'branding' / 'store'
SIZE = 2160


def layer(size, fill, mask):
    base = fill if isinstance(fill, Image.Image) else Image.new('RGB', (size, size), fill)
    return Image.merge('RGBA', (*base.convert('RGB').split(), mask))


def loose_sheet(size, box, angle, alpha, radius=0.035):
    """A plain sheet of paper, turned by `angle`, as a mask."""
    m = Image.new('L', (size, size), 0)
    x0, y0, x1, y1 = (round(v * size) for v in box)
    ImageDraw.Draw(m).rounded_rectangle((x0, y0, x1, y1), radius=round(radius * size), fill=alpha)
    return m.rotate(angle, resample=Image.BICUBIC, center=((x0 + x1) / 2, (y0 + y1) / 2))


def box_art(size=SIZE):
    img = _gradient(size, (98, 197, 255), (9, 98, 190), (0.05, 0.0), (0.95, 1.0)).convert('RGBA')

    # Light from the upper left, and a little weight in the lower right corner.
    light = Image.new('L', (size, size), 0)
    ImageDraw.Draw(light).ellipse((-0.45 * size, -0.55 * size, 0.85 * size, 0.6 * size), fill=62)
    img.alpha_composite(layer(size, WHITE, light.filter(ImageFilter.GaussianBlur(size * 0.16))))
    shade = Image.new('L', (size, size), 0)
    ImageDraw.Draw(shade).ellipse((0.45 * size, 0.6 * size, 1.5 * size, 1.5 * size), fill=70)
    img.alpha_composite(layer(size, (6, 62, 132), shade.filter(ImageFilter.GaussianBlur(size * 0.14))))

    # Loose sheets fanned out behind the mark: more pages, more files.
    for box, angle, alpha in (((0.30, 0.20, 0.80, 0.86), 15, 26), ((0.25, 0.20, 0.75, 0.86), -11, 34)):
        sheet = loose_sheet(size, box, angle, alpha)
        cast = ImageChops.offset(sheet.filter(ImageFilter.GaussianBlur(size * 0.02)), 0, round(size * 0.012))
        img.alpha_composite(layer(size, (7, 70, 140), cast.point(lambda a: a // 2)))
        img.alpha_composite(layer(size, WHITE, sheet))

    # The mark's own sheets, a little smaller than the tile so the fan shows around them.
    s = round(size * 0.80)
    o = (size - s) // 2
    mark = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    back = _mask(s, BACK_SHEET, 96)
    sheet, flap = _mask(s, P_SHEET), _mask(s, FLAP)

    cast = ImageChops.lighter(back.point(lambda a: a // 2), sheet)
    far = ImageChops.offset(cast.filter(ImageFilter.GaussianBlur(s * 0.045)), round(s * 0.012), round(s * 0.045))
    near = ImageChops.offset(sheet.filter(ImageFilter.GaussianBlur(s * 0.012)), round(s * 0.004), round(s * 0.012))
    mark.alpha_composite(layer(s, (5, 58, 124), far.point(lambda a: a * 100 // 255)))
    mark.alpha_composite(layer(s, WHITE, back))
    mark.alpha_composite(layer(s, SKY_INK, near.point(lambda a: a * 80 // 255)))
    mark.alpha_composite(layer(s, _gradient(s, WHITE, (226, 241, 255), (0.3, 0.1), (0.7, 0.9)), sheet))
    mark.alpha_composite(layer(s, _gradient(s, SKY_PALE, (88, 176, 244), (0.55, 0.36), (0.75, 0.16)), flap))
    # The fold throws a thin shadow on the sheet below it.
    fold = ImageChops.multiply(ImageChops.offset(flap.filter(ImageFilter.GaussianBlur(s * 0.008)), round(-s * 0.004), round(s * 0.008)),
                               ImageChops.subtract(sheet, flap))
    mark.alpha_composite(layer(s, SKY_DEEP, fold.point(lambda a: a * 70 // 255)))
    img.alpha_composite(mark, (o, o - round(size * 0.005)))
    return img.convert('RGB')


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    art = box_art()
    art.save(OUT / 'BoxArt-1x1-2160x2160.png', optimize=True)
    art.resize((1080, 1080), Image.LANCZOS).save(OUT / 'BoxArt-1x1-1080x1080.png', optimize=True)
    print('Saved box art to', OUT)

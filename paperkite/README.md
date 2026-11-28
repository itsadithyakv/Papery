# PaperKite brand kit

PaperKite is the publisher; Papery is its PDF app. This folder is the PaperKite logo, ready to use. `preview.png` shows the whole kit on one sheet.

## The mark

A kite folded from one sheet of paper, caught mid-flight. The kite's two spars are the creases, so the sheet shows as four facets, each catching the light a little differently, and a short tail trails behind. It shares Papery's sky blues and soft corners, but not its shape: Papery is a page, PaperKite is what the page became.

- **Colour**: four sky-blue facets. Use on white, light and ink backgrounds.
- **On sky**: a white kite whose facets are four strengths of white. Use on the sky gradient or on photographs of sky.
- **One colour** (ink or white): the creases become thin gaps. Use where only one ink is available: stamps, engraving, watermarks.
- At 24 pixels and below the tail drops away so the kite stays crisp.

## Colours

| Name | Hex | Use |
|---|---|---|
| Sky | `#1F9CF0` | The brand colour |
| Sky light | `#56BEFF` | Top of the sky gradient |
| Sky deep | `#0B6FCC` | Bottom of the sky gradient |
| Sky text | `#0A68C0` | "Kite" in the wordmark, and any blue text on white (5.6:1) |
| Sky on dark | `#5BBBFF` | "Kite" on ink |
| Ink | `#0D1B2A` | "Paper" in the wordmark, text, dark backgrounds |
| White | `#FFFFFF` | Backgrounds, reversed logo |
| Facets | `#8AD3FF` `#3FACF7` `#1A8DE4` `#0B67C4` | The kite, upper left to lower right. Tail: `#1A8DE4` |

The sky gradient runs from `#56BEFF` at the upper left to `#0B6FCC` at the lower right.

## Wordmark

"PaperKite", one word, capital P and K, set in **Segoe UI Variable Display Semibold** (ships with Windows 11), tracked in by 1.2%. "Paper" is ink, "Kite" is sky text; on ink it is white and `#5BBBFF`; on sky it is all white. The SVG lockups carry the letters as outlines, so they need no font. For text beside the logo use Segoe UI Variable, or Inter where Segoe isn't available.

## Lockups

- **Horizontal**: mark, then wordmark. The default.
- **Stacked**: mark above the wordmark. For squares and narrow spaces.
- **Mark alone**: avatars, favicons, anywhere the name is already beside it.

## Clear space and minimum size

- Keep clear space of **one third of the mark's height** on every side. The lockup PNGs already include it; the SVGs are trimmed tight, so add it yourself.
- Mark: no smaller than **16 px** (5 mm in print).
- Horizontal lockup: no narrower than **120 px** (30 mm). Stacked: no narrower than **88 px** (22 mm). Below that, use the mark alone.

## Do

- Use the files as they are; scale them in proportion.
- Put the colour logo on white, very light or ink backgrounds, and the white logo on the sky gradient or a calm photo.
- Give it room.

## Don't

- Don't recolour the facets, add shadows, outlines or glows, or turn the kite upright.
- Don't put the colour mark on mid blues: use the on-sky version there.
- Don't retype the wordmark in another font, split it into two words, or write "Paperkite" or "Paper Kite".
- Don't stretch, crop or tilt it, and don't place it on busy pictures.
- Don't use the Papery "P" as the PaperKite logo, or the kite as Papery's.

## Files

| Path | What |
|---|---|
| `svg/paperkite-mark.svg` | Mark, colour (master) |
| `svg/paperkite-mark-mono-dark.svg`, `-mono-white.svg` | Mark, one colour: ink `#0D1B2A`, white |
| `svg/paperkite-mark-on-sky.svg` | White mark on the sky gradient (square) |
| `svg/paperkite-lockup-horizontal-colour.svg`, `-white.svg`, `-on-dark.svg` | Horizontal lockup: for light backgrounds, all white, for ink |
| `svg/paperkite-lockup-stacked-colour.svg`, `-white.svg`, `-on-dark.svg` | Stacked lockup, the same three |
| `png/mark/transparent/` | Colour mark, no background: 16, 24, 32, 48, 64, 128, 256, 512, 1024 |
| `png/mark/white-bg/` | Colour mark on white, same sizes |
| `png/mark/sky-bg/` | White mark on sky, same sizes |
| `png/mark/mono/` | One-colour mark, ink and white, no background: 32, 128, 512 |
| `png/lockup-horizontal/`, `png/lockup-stacked/` | 512, 1024 and 2048 wide: `-transparent` (colour), `-white-transparent` (all white), `-white-bg`, `-dark-bg` |
| `favicon/favicon.ico` | 16, 32, 48 |
| `favicon/apple-touch-icon-180.png`, `icon-192.png`, `icon-512.png` | Touch and web-app icons (the mark sits inside the maskable safe zone) |
| `social/avatar-400.png` | Profile picture; safe when cropped to a circle or rounded square |
| `social/banner-1500x500.png` | X / Twitter header |
| `social/banner-1584x396.png` | LinkedIn cover |
| `social/og-1200x630.png` | Link preview image |
| `preview.png` | The kit on one sheet |
| `make_paperkite.py` | Draws everything here. `python paperkite/make_paperkite.py` (Python 3 with Pillow; fontTools for outlined letters in the SVGs) |

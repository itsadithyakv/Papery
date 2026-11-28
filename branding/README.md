# Papery branding and Store kit

Everything for the Store listing, in one place.

| Folder | What's in it |
|---|---|
| `logo/` | The Papery logo at every size from 16 to 1024 pixels, plus `papery.ico`. Masters: `papery-logo.svg` (on its plate), `papery-mark.svg` (the mark alone) and `papery-logo-mono.svg` (one colour) |
| `store/` | Store listing art: 1:1 box art (1080, 2160), 1:1 logos (71, 150, 300, 1080, 2160), 9:16 posters (720x1080, 1440x2160), 16:9 hero art (1920x1080, 3840x2160) |
| `screenshots/` | Screenshots from the real app, in dark and light, at 1800x1125 |
| `store-screenshots/` | The Store images: a short headline over the app on a soft shadow (no outline), at 3840x2160. Upload these |
| `listing/store-listing.md` | Ready-to-paste name, descriptions, features, search terms, add-on text and certification notes |
| `listing/privacy-policy.html` | The privacy policy page, published at https://itsadithyakv.github.io/papery/privacy-policy.html (see `docs/STORE-SETUP.md`) |

Which art goes where in Partner Center (Store listings › Store logos and Screenshots):

- **1:1 Box art** (the large square tile in Store collections and search): `store/BoxArt-1x1-2160x2160.png` (also `BoxArt-1x1-1080x1080.png`). The "P" sheet lifted off a deep sky, loose pages fanned behind it; no words, the Store adds the name
- **1:1 App tile icon** (300x300) and other **1:1 Store logos**: `store/StoreLogo-1x1-300x300.png`, `store/StoreLogo-1x1-150x150.png` and `store/StoreLogo-1x1-71x71.png`
- **9:16 Poster art**: `store/PosterArt-9x16-1440x2160.png` (also 720x1080)
- **16:9 Super hero art**: `store/HeroArt-16x9-3840x2160.png` (also 1920x1080). No words on purpose: the Store forbids text in this image and may fade its bottom third
- **Screenshots**: upload `store-screenshots/` in file-name order (01 to 10). `01-papery.png` must stay first: it is the one shown in search results and at the front of the carousel, so it says what Papery is rather than one feature

The mark: a sheet of paper with its corner folded down, cut so the sheet is the letter P, with a second sheet behind it. See `docs/DESIGN.md`.

Colours: sky `#1F9CF0` (brand), `#56BEFF` to `#0B6FCC` (the icon's gradient), `#0A68C0` (text on light), `#5BBBFF` (on dark), ink `#0D1B2A`. Font: Segoe UI Variable.

Store images: one benefit each, a headline of five words at most, and the app in a card 78% of the frame wide that runs off the bottom, so the screen is readable when the Store shows the image at 400 to 600 pixels. Where the whole window would make the point tiny (a dialog, a list) the card looks at just that part (`zoom`, `left`, `top` in `tools/make_store_art.py`). Three backdrops: image one is the hero (deep sky, white words, "Sign PDFs for free."), light-theme screenshots sit on pale sky, dark-theme ones on night sky. Capture the screenshots with a realistic document open (an invoice, a contract being signed, a scanned receipt), never filler text.

To remake them: `python tools/make_icons.py` (app icons, logo files, Store logos and poster), `tools/Make-Screenshots.ps1` (screenshots from the real app), then `python tools/make_store_art.py` (the Store images), `python tools/make_hero_art.py` (the hero art) and `python tools/make_box_art.py` (the box art). All need Python 3 with Pillow. `tools/Make-Branding.ps1` runs the first three Python scripts in one go; run `make_box_art.py` after it.

The publisher's own logo (PaperKite) is a separate kit in `paperkite/`.

`screenshots/11-signed-Light.png` (the contract signed and dated, used by the first Store image) is captured by hand rather than by `Make-Screenshots.ps1`: open the service agreement from `Papery.TestFiles --store-docs` in light theme at 2400x1500, scroll to the signature lines, make a typed signature "Alex Morgan" and place it with a finger drag (`tools/Touch-Papery.ps1 drag`), stamp Today's date on the line below, then capture with `tools/Drive-Papery.ps1 shot:`.

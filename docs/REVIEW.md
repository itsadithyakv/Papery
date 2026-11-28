# Papery review: November 2026

An honest review of Papery 1.0.6.0, how it's built, how it looks, and what real people would hit, then what was changed on the `polish/sky-redesign` branch (1.0.7.0) and what's still left. Line references point at the code as it was before the changes.

## The short version

Papery's engine is better than its face. Underneath it is careful work: one PDFium thread with a priority queue, atomic saves with verification and rollback, password and repair flows, 464 passing tests, and a feature list that really does close most of the gap with Acrobat. But the parts a visitor judges in ten seconds (the Store page, the icon, the first screen, the slide show) looked generic and felt unfinished. On top of that, the pricing put a paywall in front of the single most common job: signing a form.

**Why the Store page got views but no installs:**

1. **The pitch was "Free to read. Pay once for the rest."** Windows already reads PDFs for free in Edge, so the free part offered nothing new.
2. **The first useful thing almost everyone does was locked.** Signing, typing on a flat form, ticks and dates all went through `AllowSignAsync` → Pro (`DocumentView.Fill.cs:68`). Edge does all of these for free.
3. **The Store images were muddy.** A dark app on a pink background, shrunk, cut off at the bottom, showing test files ("TOP OF CONTENT", "Point 1 about…").
4. **The icon looked like every other PDF app:** a generic white file shape on a flat coral square.
5. **First run greeted people with 23 lock icons out of 25 tools.**

## How it was built

**Strong**
- `Papery.Pdf`: PDFium bindings with every call on one dedicated thread, prioritised and cancellable. Saves go to a temp file, get verified, then swap in with `File.Replace` and roll back on failure. A change made to the file by another app is detected before saving.
- Opening files: password retry, repair-to-a-copy, OneDrive placeholders, and `FileShare.ReadWrite|Delete` so Papery doesn't lock other apps out.
- 464 xUnit tests over Core and Pdf, a licence checker, and a reproducible release and screenshot pipeline.
- Accessibility thought through: automation names, High Contrast, keyboard paths, a command palette.

**Weak**
- **God classes.**
  - `DocumentView` is about 6,400 lines across 12 partial files, all sharing private state (`_document`, `_organise`, `Viewer.Tool`, the undo stacks). That's why entering the slide show forgot to clear tools, Organise and highlights: no single place owns "what mode am I in".
  - `MainWindow.xaml.cs` is 1,050 lines and `OrganiseView.xaml.cs` is 1,325.
- **MVVM in name only.** CommunityToolkit.Mvvm is referenced, but there are no ViewModels, and dialogs are built in C#. Nothing in the UI can be unit-tested, and **the app layer has zero tests**, which is where every bug below lived.
- **Pro gating was scattered** across about 32 call sites. `ToolCatalog.IsPro` existed but `RequireProAsync` ignored it, so changing what's free meant editing many files.
- **Errors were swallowed.** `App.OnUnhandledException` set `Handled = true` and only logged, so a failing button just did nothing. `Guard` always said "Something went wrong".
- **Visual tokens were half there.** Colours were centralised in `Themes/Papery.xaml` (good), but about 66 colour literals bypassed it, and corner radii used 18 different values.
- **No CI.** Tests run only when someone remembers to run them.

## What a real user would hit (before)

| Situation | What happened |
|---|---|
| Presenting a deck (F5) | The reader in a "presenting" mode: Dark/Sepia reading colours shown to the audience; a white flash and a blurry-then-sharp pop on every slide; a click started text selection; the wheel did nothing; Ctrl+wheel zoomed and cropped every later slide; the cursor never hid; B/W/full stop from a clicker did nothing; no end screen, counter or projector choice. **Ctrl+W, Ctrl+T, Ctrl+Tab, or a PDF opened from Explorer left the window stuck full screen with no tabs**, and only Alt+F4 got out. Presenting from Ctrl+K while in Organise stranded you. |
| Signing a form from an email | Every placement tool was Pro. If you paid, the attachment was in a read-only Outlook temp folder: you filled the whole form, clicked "Change it", and only then got "can't save there". |
| A half-snapped laptop window | The View toolbar clipped silently; the 280 px sidebar never got out of the way. |
| Single-page view | The page box didn't follow Page Down, arrows or thumbnail clicks (`PdfViewer.GoToPage` moved `_currentPage` before raising the event). |
| A tab restored in the background | It could show "1" in the page box while another page was on screen. |
| Opened a PDF from Explorer (most people) | Never saw Home, and had no visible way to discover tools beyond eight mode pills. |
| Touch on a Surface | Touch presses are dropped before tools see them (`PdfViewer.Interaction.cs:170`): no tapping links, placing signatures or drawing with a finger. *Not fixed yet.* |
| Dragging an attachment straight from Outlook | Refused: only `StorageItems` are accepted, and Outlook offers a FileGroupDescriptor. *Not fixed yet.* |

## Features: has, and missing

**Has (more than most rivals):** tabs, thumbnails, bookmarks, search, dark/sepia, read aloud, print with booklets and n-up, organise, merge and split, crop, compress (to a target size), scan filters, annotate and measure, edit text and pictures, whiteout, links, Bates numbers, stamps, form filling and creation, find fields automatically, Word/Excel/PowerPoint/images export, HTML and text to PDF, OCR with live selection, redaction with verification, AES-256, attachments, signature checking, certified signing, compare, batch, folder search, Explorer right-click verbs, session restore.

**Missing or weak compared with Acrobat, PDFgear, Xodo, Foxit and Edge:**
- **Touch and pen input for tools.** Edge and Xodo do this well.
- **Presenter view** (notes, next slide, timer on the laptop while the projector shows the slide).
- **A visible "Find in document" box.** Search is an icon among four.
- **One consistent Save.** Each mode has its own filled Save button.
- **Contextual tool options in the side pane.** Acrobat's strongest UX idea: the right pane becomes the tool's settings.
- **"Request signatures" / send for signing.** It needs a service, so it may never fit the no-cloud promise; say so in the listing.
- **Outlook drag-and-drop**, and **saving annotations without reloading the whole document** (slow on 200 MB scans).
- **Interrupting a long render.** One heavy scanned page stalls every tab, because there's one PDFium thread.
- **Languages other than English.**

## What changed on `polish/sky-redesign` (1.0.7.0)

All verified on screen in the dev copy (Papery.Dev) unless noted.

- **New look.** Sky-blue palette with cool neutrals, in light and dark (`docs/DESIGN.md`). New icon: a folded page that is also a "P", with a second sheet behind, crisp down to 16 px. All 48 package icons and every Store logo regenerated from one source (`tools/make_icons.py`).
- **New home screen.**
  - A search box that understands everyday words ("smaller" → Compress).
  - Recent files first, with previews and calm handling of missing files.
  - Popular jobs lead with the free ones (Sign, Fill forms, Highlight).
  - All tools grouped by task, with "Pro" as a quiet word instead of 23 lock icons.
- **Tools pane beside every document** (Acrobat-style). Every tool for this PDF by name, findable by everyday words, with Pro checked on click. It steps aside below 1100 px.
- **Slide show rebuilt** as its own surface:
  - Sharp slides at the screen's exact pixel size, centred, with the next slides drawn ahead.
  - Clicker keys, B/W black or white screen, type a number then Enter to jump, an end screen.
  - Click, tap, swipe and right-click to move; touchpad flicks move one slide at a time.
  - Links on slides work; the screen is kept awake; controls and cursor hide on their own.
  - A button moves the show to a projector; Shift+F5 starts from the beginning.
  - It can't strand the window any more.
- **Signing and filling in forms is free.** Signature, initials, text, ticks and dates. Form design, flattening and certificate signing stay Pro. `ToolCatalog.IsPro` is now the single switch.
- **Email attachments and read-only files** say so when they open, and Save goes straight to Save a copy.
- **Narrow windows.** The toolbar scrolls, and the sidebar and tools pane step aside. One-page files open without thumbnails.
- **Bug fixes.** The page box follows single-page view and restored tabs. Errors name what didn't finish ("Compressing didn't finish") instead of failing silently. Toasts and the mode bar no longer slide or bounce.
- **Store kit.**
  - 10 new framed screenshots built from realistic documents (invoice, service agreement, quarterly report), captured at near-native size.
  - Listing text leads with free signing.
  - The README opens with the product and a Store link.

## What's left, ranked

| # | What | Why | Size |
|---|---|---|---|
| 1 | **Decide on free signing, then ship 1.0.7.0** (`tools/Build-StoreUpload.ps1`, upload, paste the new listing and the 10 images from `branding/store-screenshots/`) | Nothing reaches buyers until it's uploaded. Free signing is a business decision I made overnight: it's one line to revert in `ToolCatalog.cs` (`"sign"` → `IsPro: true`) | S |
| 2 | ~~Replace the README's Store search link with the real product URL~~ Done: apps.microsoft.com/detail/9NK2Q07CQH90 | | |
| 3 | Touch and pen for tools and links (`PdfViewer.Interaction.cs:170`, `:209`) | Surface and tablet users can't sign with a finger | M |
| 4 | Visible "Find in document" box and one Save button (DESIGN.md steps 4–5) | Discoverability; fewer filled buttons fighting for attention | M |
| 5 | Make the tools pane contextual (DESIGN.md step 2) | Acrobat's best idea: options beside the page instead of in flyouts | L |
| 6 | Mark Pro-only buttons inside mode toolbars (Add field, Find fields, Flatten, Draw tools) | People shouldn't discover Pro by hitting a dialog | S |
| 7 | CI (GitHub Actions: build, test, licence check) and a few UI tests through the existing `Drive-Papery.ps1` steps | Regressions like the slide show ones would have been caught | M |
| 8 | Split `DocumentView` into per-mode controllers that own their state | The root cause of the mode leaks | L |
| 9 | Outlook drag-and-drop (FileGroupDescriptor); saving annotations without a full reload; interruptible rendering | Large-file and email workflows | M–L |
| 10 | Consider renaming to "Papery: PDF Reader, Sign & Edit" | The current name is fine now that signing is free; "Reader" is what people search for | S |

## Added after the review

- **A Store rating, asked rarely and at the right moment**: Windows' own rating dialog after the third file saved or made (signed, merged, exported...), not in the first two days, at most twice, four months apart, never again after rating. Rules in `Papery.Core/Nudges/NudgePolicy.cs`, with tests.
- **An offer to open PDFs with Papery by default**: one calm line above the page when someone opens their third PDF and Papery isn't the default, with a button to the right Settings page (apps can't make themselves the default). At most twice, three weeks apart; restored tabs don't count. Also in Ctrl+K as "Make Papery the default PDF app".

## Not verified

- Moving a slide show to a second screen (no second display was connected), and physical clickers (keys were sent through Windows input).
- High Contrast with the new theme (the theme keeps HC's system-colour dictionary).
- A Store purchase, and the trimmed Release package. Everything was tested in the Debug dev copy.

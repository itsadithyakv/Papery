# Papery design

## Direction

Calm, cool and precise: white paper on quiet blue-grey surfaces, one sky blue, hairline borders, generous space.
One thing stands out on each screen (the main action); everything else is quiet until you reach for it.
Colours live in `src/Papery.App/Themes/Papery.xaml`. The keys still say `PaperyCoral…` (historical name, sky-blue value); new code uses `PaperyAccent…`.

**Palette**

| Role | Light | Dark | Key |
|---|---|---|---|
| Brand sky (icon, tints, Store art) | `#1F9CF0` | `#3AA9F5` | `PaperyBrandBrush` |
| Accent text and icons | `#0A68C0` (5.3:1 on surface, 4.9:1 on tint) | `#5BBBFF` (8.0:1 on surface) | `PaperyCoralBrush` / `PaperyAccentBrush` |
| Filled button | `#0B6FCC`, white text (5.0:1) | `#5BBBFF`, black text (10:1) | `SystemAccentColorDark1` / `Light2` |
| Button hover / pressed | `#0B6FCC` at 90% / 80% (WinUI default) | `#5BBBFF` at 90% / 80% | accent ramp |
| Subtle tint (selected pill, badges) | `#1F9CF0` at 12% | `#5BBBFF` at 16% | `PaperyCoralSubtleBrush` |
| Tint border | `#1F9CF0` at 40% | `#5BBBFF` at 40% | `PaperyAccentBorderBrush` |
| Window chrome (tab strip) | `#EAEEF3` | `#12151A` | `PaperyChromeBrush` |
| Page surface | `#F6F8FB` | `#1A1E24` | `PaperySurfaceBrush` |
| Sidebar | `#F0F3F7` | `#16191F` | `PaperySidebarBrush` |
| Card | `#FFFFFF` | `#21262E` | `PaperyCardBrush` |
| Card border, divider | `#E2E7EE` | `#2F3540`, `#2A303A` | `PaperyCardBorderBrush`, `PaperyDividerBrush` |
| Toolbar separator | `#C3CAD4` | `#4A5361` | `PaperyToolbarSeparatorBrush` |
| Canvas behind pages | `#E4E9EF` | `#0D1014` | `PaperyCanvasBrush` |
| Hover / pressed wash | `#0D2A4A` at 6% / 10% | `#EAF2FF` at 8% / 5% | `PaperyHoverBrush`, `PaperyPressedBrush` |
| Accent ramp | `#A9DBFB` `#7CC7F8` `#4FB3F5` **`#1F9CF0`** `#0B6FCC` `#085BA8` `#064680` | `#8FD1FF` `#5BBBFF` `#6CC2FF` **`#5BBBFF`** `#3FA6EE` `#2B8AD0` `#1E6CA8` | `SystemAccentColorLight3…Dark3` |
| Icon gradient, headline ink | `#56BEFF` to `#0B6FCC`; ink `#0D1B2A` | same | `tools/make_icons.py` |

High Contrast uses only system colours; that dictionary is unchanged in shape.

**Type** (Segoe UI Variable): screen title 20 semibold; section title 13 semibold, secondary colour; body 14; strong body 14 semibold; caption 12; toolbar label 11; badge 11 semibold. Sentence case. Few words.

**Corners**: small controls and toolbar buttons 8; buttons, tool rows, chips 10; cards 14; large panels and overlays 18; mode pills stay fully round.

**Elevation**: flat. Cards are a 1px hairline on a slightly darker surface; no drop shadows inside the window. Shadows belong to things that float (menus, dialogs, toasts) and come from WinUI.

**Spacing**: a 4px grid. 8 between related things, 12 inside cards, 20 to 24 between sections, 24 at the window edge. Hit targets at least 36.

**Icons**: Segoe Fluent Icons, 16px, one weight, always with a word beside or under them. Tool-family colour only on the tool's own icon; everything else is text colour, or sky when selected.

**Motion**: a 120ms fade when a screen arrives. Nothing floats, slides or bounces. Hover changes a border or a wash, never position.

**Logo**: a sheet of paper with its corner folded down, cut so the sheet itself is the letter P. The folded flap sits where the P's counter would be, and a second sheet shows behind (layers, pages, more than one file). White on a sky gradient plate for the app icon; the mark alone, in blue, where Windows shows icons without a plate. Below 24px the second sheet drops away so the P stays crisp. One source: `tools/make_icons.py` draws every file and prints the path data used by `Controls/LogoMark.xaml`.

## How people really use it

Design for these, not for the demo:

- **Most people never see Home.** They double-click a PDF. The document view must be good on its own: the next step has to be visible there.
- **They come back to the same few files.** Recent files are first on Home, and searchable.
- **They arrive with a task and look for a word.** "Sign", "merge", "make it smaller". Every tool shows its name; search understands everyday words ("smaller" finds Compress).
- **The window is small.** 1366 x 768 at 125% is about 1090 x 570 of usable space; half-snapped it is about 540 wide. Search, Open, recent files and popular tools fit in that height; every row wraps or trims.
- **First run has no recent files.** The empty state says what to do and is itself the button.
- **File names are long and ugly.** Two lines, then an ellipsis; no ".pdf"; folder name under it; full path in the tooltip.
- **Some tools need Pro.** A small "Pro" tag says so before the click. No walls, no red, no lock icons shouting.
- **Store screenshots show real documents**: an invoice, a contract being signed, a scanned receipt. Never filler text.

## Home screen (done, `Views/HomeView.xaml`)

One row: mark, "Papery", a search box ("What do you want to do?": tools by everyday word, and recent files), Help, Settings, and **Open**, the only filled button. Then **Recent** (compact cards with a first-page preview, two rows at most, or the empty state). Then **Popular** (six cards: Edit, Sign, Merge, Compress, Organise pages, PDF to Word). Then every tool by name in four columns: Organise, Edit & annotate, Convert, Protect & sign (two columns, then one, as the window narrows). Shortcut chips are a quiet footer. Dragging a file over the window outlines the whole window; nothing moves.

## Document view: rework plan (`Views/DocumentView.xaml`)

Goal: someone who opened a PDF from Explorer can see what they can do next, find a tool by its word, and finish without hunting. Keep the Word-style short labels under toolbar icons.

1. **Quick tools pane on the right (new).** Add a third column to the grid that holds `Sidebar` and `Viewer`: a 264px panel, `PaperySidebarBrush`, 1px left divider. Contents: a search box at the top (same matching as Home; move `SearchWords` and `Search` from `HomeView.xaml.cs` into `ToolCatalog` so both use it), then a short list of `ToolRowStyle` buttons: Edit, Sign, Fill forms, Highlight, Organise pages, Merge, Compress, Convert, Protect, Redact, each with a "Pro" tag (`PaperyBadgeStyle`) when locked. Clicking a row switches `Modes` to the right mode and starts the tool: the same handlers the toolbars already call. A toggle button "Tools" in `TopActions` shows or hides it; remember the choice in settings; default open at 1100px wide or more, closed below that, and never open when the window is under 800 (pages come first).
2. **The pane becomes contextual.** When a mode other than View is active, the pane shows that mode's options instead of the list: for Annotate the colour, thickness and opacity; for Sign the saved signatures; for Compress the size choices; for Protect the password fields. Start with a header ("Sign", a back arrow to the list) and move options that today live in flyouts into it one mode at a time. Flyouts keep working meanwhile.
3. **One row of chrome when reading.** Today `ModeBar` and `ToolbarArea` stack two rows before the page. In View mode, fold the page number, zoom and layout controls into the right of `ModeBar` (or a slim 40px row) so the page starts higher on a 768px screen. The second row appears only for modes that need it.
4. **Search you can see.** `SearchButton` is an icon among four. Make it a visible search box in `ModeBar` (about 220px, placeholder "Find in document", Ctrl+F focuses it) that collapses to the icon below 900px. Results stay in `SearchPanel` in the left sidebar; show the "3 of 17" count beside the box.
5. **One primary action.** Each mode toolbar has its own Save (`ViewSave`, `AnnotateSave`, `FillSave`, `EditSave`), all in `PaperyPrimaryButtonStyle`. Keep exactly one filled button on screen: Save when there are unsaved changes (otherwise it is `PaperySecondaryButtonStyle` and disabled), in the same place, far right, in every mode.
6. **Left sidebar.** Keep `Sidebar` (thumbnails, bookmarks, search, comments) on the left; closed by default for one-page files. Selected thumbnail: 2px `PaperyAccentBrush` ring, no fill.
7. **Next-step bar after a task.** When a tool finishes ("Signed", "Merged 3 files", "Now 1.2 MB"), the toast offers the next likely step as a button: Save a copy, Share, Show in folder.
8. **Pro, calmly.** Locked tools in the pane and in toolbars carry the "Pro" tag; clicking opens the existing Pro dialog with the tool's name in the title. No disabled buttons without a reason.
9. **Small windows.** Under 800px: both panes closed, labels under toolbar icons stay but the toolbars scroll sideways (already the case for Convert and Tools; do the same for the rest).

## Handoff for the engineer

Things outside the files this pass could touch:

- `Commands/ToolCatalog.cs`: the Sign family colour is still coral `#E5533D`; change it to indigo `#5B6CE0` so no coral is left. Consider Pages `#2F8FE0`. Move the search words and `Search` here (see plan 1).
- `Controls/PillBar.cs`, `Controls/PdfViewer.cs`, `Views/Annotate/AnnotationPicker.cs`, `Views/DocumentView.xaml` line 41: comments say "coral"; the brushes already follow the theme. `PillBar`'s sliding blob breaks the "no sliding" rule: make it change in place.
- `Controls/Toast.xaml`, `Controls/TourOverlay.xaml`, `Views/HelpView.xaml`, `Views/MergeView.xaml`, `Views/CropEditor.xaml`: check for coral literals or wording on screen.
- `Views/DocumentView.Annotate.cs`: the "Coral" swatch is a highlight colour for the user's notes, not the brand; leave it.
- `Services/Motion.cs`: `Pop` (a bounce) is no longer used by Home. `Controls/Toast.xaml.cs` still calls it; replace that with the fade so nothing bounces, then remove `Pop`.
- `Package.appxmanifest`: tile `BackgroundColor` is `transparent`; fine. Check the splash screen background against the new icon.
- `MainWindow.xaml.cs`: Home no longer has a greeting; it has `SearchBox`. Make Ctrl+K or Ctrl+F on the Home tab focus it (`home.FocusSearch()` needs adding).
- Home was built and compiles but has **not been seen on screen**. Check: Light, Dark and High Contrast; widths 540, 900 and 1400; first run with no recent files; a long file name; dragging a file over the window; the search list; the tour (its steps now point at `SearchBox`, `RecentArea`, `PopularGrid`, `ToolGrid`).
- `tools/Make-Screenshots.ps1` and `tools/Papery.TestFiles`: re-capture every screenshot from the new build with realistic documents (invoice, contract with a signature line, scanned receipt, a long report), then run `python tools/make_store_art.py`. The current framed images still show the old coral app inside the window.
- `branding/listing/store-listing.md` and `docs/STORE-SETUP.md`: mention of coral or of the old logo, if any.

<#
.SYNOPSIS
    Remakes everything in branding/ that is drawn (not captured): the logo at every size, the Store logos,
    the poster, the hero art and the framed Store screenshots.

.DESCRIPTION
    The drawing lives in three Python scripts (Python 3 with Pillow):
        tools/make_icons.py      the mark: app icons, branding/logo, Store logos and poster
        tools/make_hero_art.py   the 16:9 hero art (no text, as the Store asks)
        tools/make_box_art.py    the 1:1 box art (no text)
        tools/make_store_art.py  the framed Store screenshots, from branding/screenshots
    Run:  powershell -ExecutionPolicy Bypass -File tools/Make-Branding.ps1
#>
$ErrorActionPreference = 'Stop'
foreach ($script in 'make_icons.py', 'make_hero_art.py', 'make_box_art.py', 'make_store_art.py') {
    python (Join-Path $PSScriptRoot $script)
    if ($LASTEXITCODE -ne 0) { throw "$script failed. It needs Python 3 with Pillow (pip install pillow)." }
}
Write-Host "Done: $(Join-Path (Split-Path $PSScriptRoot -Parent) 'branding')" -ForegroundColor Green

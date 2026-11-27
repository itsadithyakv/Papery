<#
.SYNOPSIS
    Draws the Papery app icon at every size the MSIX package and the window need.

.DESCRIPTION
    The drawing itself lives in tools/make_icons.py (Python 3 with Pillow), which writes the PNGs into
    src/Papery.App/Assets, a multi-size Papery.ico, the logo files in branding/logo and the Store logos
    and poster in branding/store. This script just runs it, so the old command still works:
        powershell -ExecutionPolicy Bypass -File tools/Make-Icons.ps1
#>
$ErrorActionPreference = 'Stop'
python (Join-Path $PSScriptRoot 'make_icons.py')
if ($LASTEXITCODE -ne 0) { throw 'make_icons.py failed. It needs Python 3 with Pillow (pip install pillow).' }

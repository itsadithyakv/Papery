<#
.SYNOPSIS
    Makes the Store screenshots by working the real app through accessibility, no mouse or display needed.
    Run after tools/Run-Papery.ps1 has registered a Debug build. Pro is switched on for the shots, so no lock icons show.
#>
param([ValidateSet('Dark', 'Light')] [string] $Theme = 'Dark')

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$out = Join-Path $repo 'branding\screenshots'
New-Item -ItemType Directory -Force $out | Out-Null
$files = Join-Path $repo 'PaperyTestFiles'
$drive = Join-Path $PSScriptRoot 'Drive-Papery.ps1'
# Captured near the Store frame's window width (2560), so the framed images are never blown up and soft.
$size = 'size:2400x1500'

function Stop-App { Get-Process Papery -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$repo\*" } | Stop-Process -Force; Start-Sleep -Seconds 2 }

function Start-App([string[]] $arguments) {
    Stop-App
    if ($arguments) { Start-Process papery-dev.exe -ArgumentList $arguments } else { Start-Process papery-dev.exe }
    Start-Sleep -Seconds 6
}

function Drive([string[]] $steps) {
    $ErrorActionPreference = 'Continue' # one missed step shouldn't lose the whole set
    & powershell -NoProfile -ExecutionPolicy Bypass -File $drive @steps 2>&1 | Where-Object { "$_" -match 'Nothing named|Exception|Saved' } | ForEach-Object { "  $_" }
}

function Shot([string] $name) { return "shot:$(Join-Path $out "$name.png")" }

# The app's theme comes from its settings file, so set it there and put it back afterwards.
$packageName = 'Papery.Dev'
$settingsFile = Join-Path $env:LOCALAPPDATA "Packages\$((Get-AppxPackage $packageName).PackageFamilyName)\LocalState\settings.json"
Stop-App
$settingsBefore = Get-Content $settingsFile -Raw

# The app's saved state (recent files, settings) changes during the shots, so it is all put back afterwards.
$stateFolder = Split-Path $settingsFile
$stateBackup = New-Item -ItemType Directory -Force (Join-Path $env:TEMP 'papery-shots-state')
Copy-Item (Join-Path $stateFolder '*.json') $stateBackup -Force
$settings = $settingsBefore | ConvertFrom-Json
$settings.Theme = $Theme
$settings | Add-Member -NotePropertyName DebugLicenseMode -NotePropertyValue 'ForcePro' -Force
# Each shot starts clean: no tabs from last time, no recent files but the ones opened for the shots.
$settings | Add-Member -NotePropertyName ReopenLastSession -NotePropertyValue $false -Force
Remove-Item (Join-Path $stateFolder 'state.json') -ErrorAction SilentlyContinue
$settings | ConvertTo-Json -Depth 8 | Set-Content $settingsFile -Encoding utf8

# Work on copies, so the test files stay as they are. The everyday documents (an invoice, an agreement, a report)
# come from: dotnet run --project tools/Papery.TestFiles -c Release -- --store-docs
# Not in Temp: Papery rightly says a file there is a temporary copy, which shouldn't be in every shot.
$scratch = New-Item -ItemType Directory -Force (Join-Path $repo '.shots\Documents')
Copy-Item (Join-Path $files '*.pdf') $scratch -Force
Copy-Item (Join-Path $files 'store\*.pdf') $scratch -Force
$q = { param($n) '"' + (Join-Path $scratch $n) + '"' }
$invoice = 'Invoice INV-2041 Harbor & Pine.pdf'
$agreement = 'Service agreement - Maple Street Bakery.pdf'
$report = 'Q3 2026 report.pdf'

Write-Host 'Home'
# Real recent files make the home screen look like someone's own, so the three documents are opened first.
Start-App @((& $q $report), (& $q $agreement), (& $q $invoice))
Drive @($size, 'wait:2', 'size:2390x1490', 'wait:1', $size, 'wait:3', 'key:Ctrl+T', 'wait:4', (Shot "01-home-tools-$Theme"))

Write-Host 'Reading, with the tools pane'
Start-App @((& $q $invoice))
Drive @($size, 'wait:2', 'size:2390x1490', 'wait:1', $size, 'wait:4', (Shot "02-reading-$Theme"))

Write-Host 'Organise'
Start-App @((& $q $report))
Drive @($size, 'wait:2', 'select:Organise', 'wait:4', (Shot "03-organise-$Theme"))

Write-Host 'Fill and sign'
# The signature menu sometimes opens too late for the next step, so this one gets a few tries.
foreach ($try in 1..3) {
    Start-App @((& $q $agreement))
    $missed = Drive @($size, 'wait:1', 'select:Fill and Sign', 'wait:4', 'click:Sign', 'wait:4', 'click:New signature', 'wait:4', 'select:Type', 'wait:1', 'type:Your name=Alex Morgan', 'wait:2', (Shot "04-fill-and-sign-$Theme")) | Where-Object { "$_" -match 'Nothing named' }
    if (-not $missed) { break }
    Write-Host "  trying again ($try)"
}

Write-Host 'Compress'
Start-App @((& $q 'scanned-document.pdf'))
Drive @($size, 'wait:1', 'select:Tools', 'wait:2', 'click:Compress', 'wait:10', (Shot "05-compress-$Theme"))

Write-Host 'Filters'
Start-App @((& $q 'scanned-document.pdf'))
Drive @($size, 'wait:1', 'select:Tools', 'wait:2', 'click:Filters', 'wait:5', 'select:Black and white', 'wait:4', 'select:Clean document', 'wait:5', (Shot "09-filters-$Theme"))

Write-Host 'Merge'
Start-App (@('--merge', (& $q $invoice), (& $q $agreement), (& $q $report)))
Drive @($size, 'wait:2', 'size:2390x1490', 'wait:1', $size, 'wait:8', (Shot "06-merge-$Theme"))

Write-Host 'Redact'
Start-App @((& $q 'redaction-test.pdf'))
Drive @($size, 'wait:1', 'select:Protect', 'wait:2', 'click:Find what to remove', 'wait:2', 'toggle:Email addresses', 'toggle:Phone numbers', 'click:Mark them', 'wait:4', (Shot "07-redact-$Theme"))

Write-Host 'Annotate'
Start-App @((& $q $report))
Drive @($size, 'wait:1', 'key:Next', 'wait:1', 'select:Annotate', 'wait:3', (Shot "08-annotate-$Theme"))

Write-Host 'Present'
Start-App @((& $q $report))
Drive @($size, 'wait:2', 'key:F5', 'wait:2', 'key:Right', 'wait:3', (Shot "10-present-$Theme"), 'key:Escape')

Stop-App
Copy-Item (Join-Path $stateBackup '*.json') $stateFolder -Force
Remove-Item $stateBackup -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $scratch -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "Done: $out" -ForegroundColor Green

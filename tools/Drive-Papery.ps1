<#
.SYNOPSIS
    Presses Papery's buttons through Windows UI Automation and captures its window, with no mouse or display needed.

.DESCRIPTION
    Used for checks and for making Store screenshots. Each step is one of:
      click:Name       invoke the first element with that accessible name
      toggle:Name      toggle the first element with that name
      select:Name      select the first item with that name (pills, tabs, list items)
      type:Name=text   put text into the named box
      wait:seconds     wait
      shot:file.png    capture the window to a PNG (works without a visible desktop)
      list             print the names of everything on screen
      size:WxH         resize the window
      value:Name=n     set a slider to n
      key:Name         press a key in Papery (a System.Windows.Forms.Keys name, e.g. Right, Next (Page Down), F5,
                       Escape, B, D3; Shift+F5 for a chord). Brings the window to the front first

    Example:
      powershell -File tools/Drive-Papery.ps1 "select:Tools" "click:Compress" "wait:4" "shot:C:\temp\compress.png"
#>
param([Parameter(ValueFromRemainingArguments = $true)][string[]] $Steps)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class PaperyWin {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int command);
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int ht, bool repaint);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
}
'@

# Only a copy running from this repo, never an installed Papery someone may be using.
$repoRoot = Split-Path $PSScriptRoot -Parent
$process = Get-Process Papery -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.Path -like "$repoRoot\*" } | Select-Object -First 1
if (-not $process) { throw 'The development copy of Papery is not running.' }
$hwnd = $process.MainWindowHandle
$root = [Windows.Automation.AutomationElement]::FromHandle($hwnd)
$tree = [Windows.Automation.TreeScope]::Descendants

function Find-Named([string] $name) {
    $condition = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, $name)
    # Dialogs and flyouts live in popups that aren't always under the window, so look there too.
    $found = $root.FindFirst($tree, $condition)
    if ($found) { return $found }
    $desktop = [Windows.Automation.AutomationElement]::RootElement
    $pid2 = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ProcessIdProperty, $process.Id)
    foreach ($w in $desktop.FindAll([Windows.Automation.TreeScope]::Children, $pid2)) {
        $found = $w.FindFirst($tree, $condition)
        if ($found) { return $found }
    }
    throw "Nothing named '$name'."
}

function Get-Pattern($element, $pattern) {
    $result = $null
    if ($element.TryGetCurrentPattern($pattern, [ref] $result)) { return $result }
    return $null
}

foreach ($step in $Steps) {
    $parts = $step -split ':', 2
    $verb = $parts[0]
    $arg = if ($parts.Count -gt 1) { $parts[1] } else { '' }
    switch ($verb) {
        'wait' { Start-Sleep -Milliseconds ([int]([double]$arg * 1000)) }
        'size' {
            $wh = $arg -split 'x'
            [void][PaperyWin]::ShowWindow($hwnd, 9) # out of maximised first, or the size wouldn't take
            [void][PaperyWin]::MoveWindow($hwnd, 0, 0, [int]$wh[0], [int]$wh[1], $true)
        }
        'click' {
            $e = Find-Named $arg
            $invoke = Get-Pattern $e ([Windows.Automation.InvokePattern]::Pattern)
            if ($invoke) { $invoke.Invoke() }
            else {
                $toggle = Get-Pattern $e ([Windows.Automation.TogglePattern]::Pattern)
                if ($toggle) { $toggle.Toggle() }
                else { (Get-Pattern $e ([Windows.Automation.SelectionItemPattern]::Pattern)).Select() }
            }
        }
        'key' {
            [void][PaperyWin]::SetForegroundWindow($hwnd)
            Start-Sleep -Milliseconds 120
            $names = $arg -split '\+'
            $codes = foreach ($n in $names) {
                switch ($n) { 'Shift' { 0x10 } 'Ctrl' { 0x11 } 'Alt' { 0x12 } default { [int][Enum]::Parse([System.Windows.Forms.Keys], $n) } }
            }
            foreach ($c in $codes) { [PaperyWin]::keybd_event([byte]$c, 0, 0, [UIntPtr]::Zero) }
            [array]::Reverse($codes)
            foreach ($c in $codes) { [PaperyWin]::keybd_event([byte]$c, 0, 2, [UIntPtr]::Zero) }
            Start-Sleep -Milliseconds 150
        }
        'value' {
            $nv = $arg -split '=', 2
            (Get-Pattern (Find-Named $nv[0]) ([Windows.Automation.RangeValuePattern]::Pattern)).SetValue([double]$nv[1])
        }
        'toggle' { (Get-Pattern (Find-Named $arg) ([Windows.Automation.TogglePattern]::Pattern)).Toggle() }
        'select' { (Get-Pattern (Find-Named $arg) ([Windows.Automation.SelectionItemPattern]::Pattern)).Select() }
        'type' {
            $nv = $arg -split '=', 2
            (Get-Pattern (Find-Named $nv[0]) ([Windows.Automation.ValuePattern]::Pattern)).SetValue($nv[1])
        }
        'list' {
            foreach ($e in $root.FindAll($tree, [Windows.Automation.Condition]::TrueCondition)) {
                if ($e.Current.Name) { "{0}: {1}" -f $e.Current.ControlType.ProgrammaticName.Replace('ControlType.', ''), $e.Current.Name }
            }
        }
        'shot' {
            $r = New-Object PaperyWin+RECT
            [void][PaperyWin]::GetWindowRect($hwnd, [ref] $r)
            $bitmap = New-Object System.Drawing.Bitmap(($r.R - $r.L), ($r.B - $r.T))
            $g = [System.Drawing.Graphics]::FromImage($bitmap)
            $dc = $g.GetHdc()
            [void][PaperyWin]::PrintWindow($hwnd, $dc, 2) # 2 = full content, including what the GPU draws
            $g.ReleaseHdc($dc)
            $g.Dispose()
            $bitmap.Save($arg, [System.Drawing.Imaging.ImageFormat]::Png)
            $bitmap.Dispose()
            "Saved $arg"
        }
        default { throw "Unknown step: $step" }
    }
}

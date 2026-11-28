<#
.SYNOPSIS
    Sends real touch input (Windows touch injection) to the screen, for checking Papery's finger gestures
    on a PC without a touch screen. Coordinates are screen pixels.

.EXAMPLE
    powershell -File tools/Touch-Papery.ps1 tap 800 600
    powershell -File tools/Touch-Papery.ps1 doubletap 800 600
    powershell -File tools/Touch-Papery.ps1 hold 800 600
    powershell -File tools/Touch-Papery.ps1 drag 800 900 800 400
    powershell -File tools/Touch-Papery.ps1 pinch 1200 800 100 300      # fingers from 100 px apart to 300 px apart
    powershell -File tools/Touch-Papery.ps1 twofingerdrag 1200 900 1200 500
    powershell -File tools/Touch-Papery.ps1 circle 800 600 200 120          # one finger round an ellipse
#>
param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('tap', 'doubletap', 'hold', 'drag', 'pinch', 'twofingerdrag', 'circle')][string]$Gesture,
    [Parameter(ValueFromRemainingArguments = $true)][int[]]$Numbers
)
$ErrorActionPreference = 'Stop'
$numbers = $Numbers

Add-Type @'
using System; using System.Runtime.InteropServices; using System.Threading;
public static class PaperyTouch {
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINTER_INFO {
    public int pointerType; public uint pointerId; public uint frameId; public uint pointerFlags;
    public IntPtr sourceDevice; public IntPtr hwndTarget; public POINT ptPixelLocation; public POINT ptHimetricLocation;
    public POINT ptPixelLocationRaw; public POINT ptHimetricLocationRaw; public uint dwTime; public uint historyCount;
    public int InputData; public uint dwKeyStates; public ulong PerformanceCount; public int ButtonChangeType; }
  [StructLayout(LayoutKind.Sequential)] public struct POINTER_TOUCH_INFO {
    public POINTER_INFO pointerInfo; public uint touchFlags; public uint touchMask; public RECT rcContact; public RECT rcContactRaw;
    public uint orientation; public uint pressure; }
  [DllImport("user32.dll", SetLastError = true)] static extern bool InitializeTouchInjection(uint max, uint mode);
  [DllImport("user32.dll", SetLastError = true)] static extern bool InjectTouchInput(uint count, [In] POINTER_TOUCH_INFO[] contacts);
  const uint DOWN = 0x10000, UPDATE = 0x20000, UP = 0x40000, INRANGE = 0x2, INCONTACT = 0x4;
  static bool ready;
  static POINTER_TOUCH_INFO Make(uint id, int x, int y, uint flags) {
    var c = new POINTER_TOUCH_INFO();
    c.pointerInfo.pointerType = 2; // PT_TOUCH
    c.pointerInfo.pointerId = id; c.pointerInfo.pointerFlags = flags;
    c.pointerInfo.ptPixelLocation.X = x; c.pointerInfo.ptPixelLocation.Y = y;
    c.touchMask = 0x7; c.orientation = 90; c.pressure = 32000;
    c.rcContact.L = x - 2; c.rcContact.R = x + 2; c.rcContact.T = y - 2; c.rcContact.B = y + 2;
    return c;
  }
  static void Send(params POINTER_TOUCH_INFO[] c) {
    if (!ready) { if (!InitializeTouchInjection(10, 3)) throw new Exception("touch injection not available: " + Marshal.GetLastWin32Error()); ready = true; }
    if (!InjectTouchInput((uint)c.Length, c)) throw new Exception("InjectTouchInput failed: " + Marshal.GetLastWin32Error());
  }
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  // Windows only lets the active app hand over the foreground; a key press (F24, which nothing uses) counts as user input and lifts the lock.
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  public static void BringToFront(IntPtr h) { if (GetForegroundWindow() == h) return; keybd_event(0x87, 0, 0, UIntPtr.Zero); keybd_event(0x87, 0, 2, UIntPtr.Zero); SetForegroundWindow(h); }
  public static void Tap(int x, int y) { Send(Make(0, x, y, DOWN | INRANGE | INCONTACT)); Thread.Sleep(40); Send(Make(0, x, y, UP)); }
  public static void Hold(int x, int y) { Send(Make(0, x, y, DOWN | INRANGE | INCONTACT)); for (int i = 0; i < 40; i++) { Thread.Sleep(25); Send(Make(0, x, y, UPDATE | INRANGE | INCONTACT)); } Send(Make(0, x, y, UP)); }
  public static void Drag(int x1, int y1, int x2, int y2, int steps) {
    Send(Make(0, x1, y1, DOWN | INRANGE | INCONTACT));
    for (int i = 1; i <= steps; i++) { Thread.Sleep(12); Send(Make(0, x1 + (x2 - x1) * i / steps, y1 + (y2 - y1) * i / steps, UPDATE | INRANGE | INCONTACT)); }
    Send(Make(0, x2, y2, UP));
  }
  // One finger round an ellipse centred on (cx, cy): a pen-style loop.
  public static void Circle(int cx, int cy, int rx, int ry) {
    int steps = 48; double a0 = -1.2;
    Func<int, POINT> at = i => { double a = a0 + (2 * Math.PI * 1.08) * i / steps; var p = new POINT(); p.X = cx + (int)(rx * Math.Cos(a)); p.Y = cy + (int)(ry * Math.Sin(a)); return p; };
    var s = at(0); Send(Make(0, s.X, s.Y, DOWN | INRANGE | INCONTACT));
    for (int i = 1; i <= steps; i++) { Thread.Sleep(12); var p = at(i); Send(Make(0, p.X, p.Y, UPDATE | INRANGE | INCONTACT)); }
    var e = at(steps); Send(Make(0, e.X, e.Y, UP));
  }
  // Two fingers: each moves from (ax,ay)->(bx,by) for finger 0 and (cx,cy)->(dx,dy) for finger 1.
  public static void Two(int ax, int ay, int bx, int by, int cx, int cy, int dx, int dy, int steps) {
    Send(Make(0, ax, ay, DOWN | INRANGE | INCONTACT), Make(1, cx, cy, DOWN | INRANGE | INCONTACT));
    for (int i = 1; i <= steps; i++) { Thread.Sleep(12);
      Send(Make(0, ax + (bx - ax) * i / steps, ay + (by - ay) * i / steps, UPDATE | INRANGE | INCONTACT),
           Make(1, cx + (dx - cx) * i / steps, cy + (dy - cy) * i / steps, UPDATE | INRANGE | INCONTACT)); }
    Send(Make(0, bx, by, UP), Make(1, dx, dy, UP));
  }
}
'@

# Touch lands on whatever window is on top at that point, so the development copy comes to the front first.
$repo = Split-Path $PSScriptRoot -Parent
$app = Get-Process Papery -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.Path -like "$repo\*" } | Select-Object -First 1
if ($app) { [PaperyTouch]::BringToFront($app.MainWindowHandle); Start-Sleep -Milliseconds 300 }

switch ($Gesture) {
    'tap' { [PaperyTouch]::Tap($numbers[0], $numbers[1]) }
    'doubletap' { [PaperyTouch]::Tap($numbers[0], $numbers[1]); Start-Sleep -Milliseconds 90; [PaperyTouch]::Tap($numbers[0], $numbers[1]) }
    'hold' { [PaperyTouch]::Hold($numbers[0], $numbers[1]) }
    'drag' { [PaperyTouch]::Drag($numbers[0], $numbers[1], $numbers[2], $numbers[3], 30) }
    'pinch' {
        $cx = $numbers[0]; $cy = $numbers[1]; $from = [int]($numbers[2] / 2); $to = [int]($numbers[3] / 2)
        [PaperyTouch]::Two($cx - $from, $cy, $cx - $to, $cy, $cx + $from, $cy, $cx + $to, $cy, 30)
    }
    'circle' { [PaperyTouch]::Circle($numbers[0], $numbers[1], $numbers[2], $numbers[3]) }
    'twofingerdrag' {
        [PaperyTouch]::Two($numbers[0] - 60, $numbers[1], $numbers[2] - 60, $numbers[3], $numbers[0] + 60, $numbers[1], $numbers[2] + 60, $numbers[3], 30)
    }
}
"touch $Gesture done"

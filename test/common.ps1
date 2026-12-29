# Shared part: opens five test windows and a manager that only handles those (--only TestWin).
# A regular Hochkant-Manager must not be running. Needs a portrait monitor.
$P = Split-Path $PSScriptRoot
if (-not $Exe) { $Exe = "$P\build\app\HochkantManager.exe" }
$log = "$P\build\test-$PID.log"
Add-Type -ReferencedAssemblies System.Drawing @"
using System; using System.Text; using System.Drawing; using System.Runtime.InteropServices;
public class T {
 delegate bool E(IntPtr h, IntPtr l); delegate bool M(IntPtr m, IntPtr d, IntPtr r, IntPtr l);
 [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Ri,B; }
 [StructLayout(LayoutKind.Sequential)] struct MI { public int Size; public R Mon, Work; public uint F; }
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32.dll")] static extern bool EnumWindows(E p, IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr d, IntPtr c, M p, IntPtr l);
 [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MI i);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
 [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
 [DllImport("user32.dll")] static extern void NotifyWinEvent(uint e, IntPtr h, int o, int c);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] static extern void mouse_event(uint f, uint x, uint y, uint d, IntPtr e);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R v, int s);
 static void Aware() { SetThreadDpiAwarenessContext((IntPtr)(-4)); }
 public static string Name(IntPtr h) { var s=new StringBuilder(99); GetWindowText(h,s,99); return s.ToString(); }
 public static IntPtr Find(int pid, string t) { IntPtr r=IntPtr.Zero; EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==pid && Name(h)==t){ r=h; return false; } return true; },IntPtr.Zero); return r; }
 public static R Frame(IntPtr h) { Aware(); R r; DwmGetWindowAttribute(h,9,out r,16); return r; }
 public static R Portrait() { Aware(); R w=new R(); EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,(m,d,c,l)=>{ var i=new MI(); i.Size=Marshal.SizeOf(i); GetMonitorInfo(m,ref i); if(i.Mon.B-i.Mon.T>i.Mon.Ri-i.Mon.L){ w=i.Work; return false; } return true; },IntPtr.Zero); return w; }
 // Titles of the windows on top, read from top to bottom
 public static string Shown() { Aware(); var w=Portrait(); string all="",last=""; for(int y=w.T+45;y<w.B;y+=60){ var n=Name(GetAncestor(WindowFromPoint(new Point(w.Ri-200,y)),2)); if(n!=last){ all+=(all==""?"":" ")+n; last=n; } } return all; }
 public static void Drag(IntPtr h, int x, int y, int w, int t) { Aware(); NotifyWinEvent(0xA,h,0,0); SetWindowPos(h,IntPtr.Zero,x,y,w,t,0x14); NotifyWinEvent(0xB,h,0,0); }
 public static void Click(int x, int y) { Aware(); Point o; GetCursorPos(out o); SetCursorPos(x,y); System.Threading.Thread.Sleep(40); mouse_event(2,0,0,0,IntPtr.Zero); mouse_event(4,0,0,0,IntPtr.Zero); System.Threading.Thread.Sleep(40); SetCursorPos(o.X,o.Y); }
}
"@
$area = [T]::Portrait()
if ($area.B -eq 0) { throw 'No portrait monitor found' }
$tw = Start-Process "$P\build\test\TestWin.exe" -ArgumentList 5, ($area.L + 80), ($area.T + 90) -PassThru
$script:failed = 0
function Wait-For([scriptblock]$Condition, [int]$Ms = 5000) {
    $t = [Diagnostics.Stopwatch]::StartNew()
    while ($t.ElapsedMilliseconds -lt $Ms) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 40 }
    return $false
}
function Check([string]$Name, [bool]$Ok, [string]$Detail) {
    if ($Ok) { "ok    $Name" } else { $script:failed++; "FAIL  $Name  $Detail" }
}
# The expected windows must appear and still be there once the manager has settled
function Expect([string]$Name, [string]$Windows) {
    $ok = Wait-For { [T]::Shown() -eq $Windows } 2500
    Start-Sleep -Milliseconds 550
    $now = [T]::Shown()
    Check $Name ($ok -and $now -eq $Windows) "expected '$Windows', got '$now'"
}
function Post($h, $msg, $x, $y, $w = 0) { [void][T]::PostMessage($h, $msg, [IntPtr]$w, [IntPtr](($y -shl 16) -bor $x)) }
function Press($h) { Post $h 0x201 16 16 1; Post $h 0x202 16 16 }
function Click($h) { $f = [T]::Frame($h); [T]::Click(($f.L + $f.Ri) / 2, ($f.T + $f.B) / 2) }
function Show($h, $cmd) { [void][T]::ShowWindow($h, $cmd) }
function Visible($h) { [T]::IsWindowVisible($h) }
function Finish {
    Stop-Process -Id $m.Id, $tw.Id -ErrorAction SilentlyContinue
    if ($script:failed) { "$script:failed FAILED"; Get-Content $log -Encoding UTF8 } else { 'all passed' }
    Remove-Item $log -ErrorAction SilentlyContinue
}
$w = @{}
[void](Wait-For { 1..5 | ForEach-Object { $w["T$_"] = [T]::Find($tw.Id, "T$_") }; -not ($w.Values -contains [IntPtr]::Zero) })
$m = Start-Process $Exe -ArgumentList '--only', 'TestWin', '--log', "`"$log`"" -PassThru
[void](Wait-For { [T]::Find($m.Id, 'Hochkant order list') -ne [IntPtr]::Zero -and (Test-Path $log) } 15000)
$prev = [T]::Find($m.Id, 'Hochkant previous'); $next = [T]::Find($m.Id, 'Hochkant next')
$multi = [T]::Find($m.Id, 'Hochkant multi view'); $count = [T]::Find($m.Id, 'Hochkant 2 or 3 windows')
$orderButton = [T]::Find($m.Id, 'Hochkant order'); $list = [T]::Find($m.Id, 'Hochkant order list')

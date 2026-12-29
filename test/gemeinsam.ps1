# Gemeinsamer Teil: startet fünf Testfenster und den Manager, der nur diese verwaltet (--only TestWin).
# Ein normal laufender Hochkant-Manager muss vorher beendet sein.
$P = Split-Path $PSScriptRoot
if (-not $Exe) { $Exe = "$P\build\app\HochkantManager.exe" }
$log = "$P\build\test.log"; if (Test-Path $log) { Clear-Content $log }
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public class T { public delegate bool E(IntPtr h, IntPtr l);
 [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Ri,B; }
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
 [DllImport("user32.dll")] static extern bool EnumWindows(E p, IntPtr l);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
 [DllImport("user32.dll")] public static extern void NotifyWinEvent(uint e, IntPtr h, int o, int c);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(System.Drawing.Point p);
 [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out System.Drawing.Point p);
 [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint x, uint y, uint d, IntPtr e);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R v, int s);
 public static void Aware() { SetThreadDpiAwarenessContext((IntPtr)(-4)); }
 public static string Name(IntPtr h) { var s=new StringBuilder(99); GetWindowText(h,s,99); return s.ToString(); }
 public static IntPtr Find(uint pid, string t) { IntPtr r=IntPtr.Zero; EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==pid && Name(h)==t){ r=h; return false;} return true; },IntPtr.Zero); return r; }
 public static string Frame(IntPtr h) { Aware(); R r; DwmGetWindowAttribute(h,9,out r,16); return r.L+","+r.T+" "+(r.Ri-r.L)+"x"+(r.B-r.T); }
 public static string Top(int x, int y) { Aware(); return Name(GetAncestor(WindowFromPoint(new System.Drawing.Point(x,y)),2)); }
 public static void Move(IntPtr h, int x, int y, int w, int t) { Aware(); NotifyWinEvent(0xA,h,0,0); SetWindowPos(h,IntPtr.Zero,x,y,w,t,0x14); NotifyWinEvent(0xB,h,0,0); }
 public static void Click(int x, int y) { Aware(); System.Drawing.Point o; GetCursorPos(out o); SetCursorPos(x,y); System.Threading.Thread.Sleep(60); mouse_event(2,0,0,0,IntPtr.Zero); mouse_event(4,0,0,0,IntPtr.Zero); System.Threading.Thread.Sleep(60); SetCursorPos(o.X,o.Y); }
}
"@ -ReferencedAssemblies System.Drawing
$tw = Start-Process "$P\build\test\TestWin.exe" -ArgumentList 5,-1000,-150 -PassThru; Start-Sleep 2
$m = Start-Process $Exe -ArgumentList '--only','TestWin','--log',"`"$log`"" -PassThru; Start-Sleep 2
$w = @{}; 1..5 | % { $w["T$_"] = [T]::Find($tw.Id, "T$_") }
$L=[T]::Find($m.Id,'Hochkant zurück'); $Ri=[T]::Find($m.Id,'Hochkant weiter'); $Mu=[T]::Find($m.Id,'Hochkant Multi-Ansicht'); $Co=[T]::Find($m.Id,'Hochkant 2 oder 3 Fenster')
function State($t) { Start-Sleep -Milliseconds 800
  "== $t"; "   sichtbar oben/mitte/unten: " + ((-60,650,1500 | % { [T]::Top(-700,$_) }) -join ' / ') + " | Pfeile $([T]::IsWindowVisible($L)) $([T]::IsWindowVisible($Ri)) Multi-Knopf $([T]::IsWindowVisible($Mu)) | Fokus $([T]::Name([T]::GetForegroundWindow()))"
  "   " + ((1..5 | % { "T$_ " + [T]::Frame($w["T$_"]) + $(if([T]::IsZoomed($w["T$_"])){' max'}) }) -join ' ; ') }
function Press($h) { [void][T]::PostMessage($h,0x201,[IntPtr]1,[IntPtr]0x100010); [void][T]::PostMessage($h,0x202,[IntPtr]0,[IntPtr]0x100010) }

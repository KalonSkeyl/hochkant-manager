param([string]$Exe)
. "$PSScriptRoot\gemeinsam.ps1"
Add-Type 'using System; using System.Runtime.InteropServices; public class Sw { [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt); }'
try {
 State 'Start'
 $hid = 1..5 | % { "T$_" } | ? { $_ -notin (-60,650,1500 | % { [T]::Top(-700,$_) }) } | select -First 1
 [Sw]::SwitchToThisWindow($w[$hid], $true); State "Verdecktes $hid wie per Alt+Tab geholt (Multi)"
 Press $L; State 'Zurueck auf Seite 1'
 $v = [T]::Top(-700,-60); [T]::Move($w[$v],-1000,1300,1080,300); State "$v nach unten umsortiert"
 $v = [T]::Top(-700,-60); [T]::Move($w[$v],-1087,-243,1094,907); State "Trennlinie unter $v auf 900"
 $v = [T]::Top(-700,1500); [void][T]::ShowWindow($w[$v],3); State "Single $v"
 [Sw]::SwitchToThisWindow($w[$hid], $true); State "Verdecktes $hid geholt (Single)"
 [void][T]::ShowWindow($w[$hid],6); State "$hid in Single minimiert"
} finally { Stop-Process -Id $m.Id,$tw.Id -ErrorAction SilentlyContinue; '--- Log'; Get-Content $log -Encoding UTF8 }

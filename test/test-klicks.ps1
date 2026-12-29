param([string]$Exe)
. "$PSScriptRoot\gemeinsam.ps1"
function Lines { @(Get-Content $log -Encoding UTF8 | ? { $_ -match 'zeigt' }).Count }
try {
 foreach ($d in 1400,1400,1400,700,700,300,300,150,150,150) {
  $n=Lines; $p0=New-Object System.Drawing.Point; [void][T]::GetCursorPos([ref]$p0)
  $under=[T]::Top(-22,695)
  [T]::Click(-22,695); $p1=New-Object System.Drawing.Point; [void][T]::GetCursorPos([ref]$p1)
  Start-Sleep -Milliseconds $d
  "Pause $d | unter Klickpunkt: $under | geblaettert: $((Lines)-$n) | Maus vorher $p0 nachher $p1"
 }
 $n=Lines; 1..6 | % { Press $Ri; Start-Sleep -Milliseconds 80 }; Start-Sleep -Milliseconds 500; "6 schnelle Nachrichten-Klicks: $((Lines)-$n) Seitenwechsel"
} finally { Stop-Process -Id $m.Id,$tw.Id -ErrorAction SilentlyContinue }

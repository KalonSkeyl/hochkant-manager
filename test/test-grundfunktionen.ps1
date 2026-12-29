param([string]$Exe)
. "$PSScriptRoot\gemeinsam.ps1"
try {
 State 'Start'
 "Pfeil-Rahmen: L $([T]::Frame($L)) R $([T]::Frame($Ri))"
 [T]::Click(-22,695); State 'Echter Klick rechts: Seite 2'
 [T]::Click(-22,695); State 'Echter Klick rechts: wieder Seite 1'
 $v = [T]::Top(-700,650); [void][T]::ShowWindow($w[$v],3); State "Maximieren $v -> Single"
 "Multi-Knopf: $([T]::Frame($Mu))"
 Press $Ri; State 'Single weiter'
 Press $L; Start-Sleep -Milliseconds 700; Press $L; State 'Single 2x zurueck'
 Press $Mu; State 'Multi-Knopf'
 $v = [T]::Top(-700,650); [void][T]::ShowWindow($w[$v],3); Start-Sleep 1; [void][T]::ShowWindow($w[$v],9); State "Maximieren und Wiederherstellen $v"
 $v = [T]::Top(-700,-60); [void][T]::ShowWindow($w[$v],6); State "Minimiert $v"
 [void][T]::ShowWindow($w[$v],9); State "Zurueckgeholt $v"
 $v = [T]::Top(-700,650); [T]::Move($w[$v],300,300,700,500); State "Weggezogen $v auf Hauptmonitor"
 [T]::Move($w[$v],-900,1200,700,300); State "Zurueckgezogen $v"
 $v = [T]::Top(-700,-60); $f=([T]::Frame($w[$v]) -split '[ ,x]'); [T]::Move($w[$v],-1087,-243,1094,907); State "Trennlinie unter $v auf 900 gezogen"
 [void][T]::PostMessage($w['T1'],0x10,[IntPtr]0,[IntPtr]0); [void][T]::PostMessage($w['T2'],0x10,[IntPtr]0,[IntPtr]0); State 'T1 T2 geschlossen'
} finally {
 Stop-Process -Id $m.Id,$tw.Id -ErrorAction SilentlyContinue
 "--- Log"; Get-Content $log -Encoding UTF8
}

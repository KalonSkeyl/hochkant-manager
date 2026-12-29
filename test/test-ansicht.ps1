param([string]$Exe)
. "$PSScriptRoot\gemeinsam.ps1"
function S2($t){ State $t | select -First 2; "   2/3-Knopf $([T]::IsWindowVisible($Co)) $([T]::Frame($Co))" }
try {
 S2 'Start, erwartet T3 T4 T5'
 Press $Co; S2 '2er: erwartet obere zwei T3 T4'
 Press $Ri; S2 'weiter: erwartet T5 T2'
 Press $Ri; S2 'weiter: erwartet T1 allein'
 Press $Ri; S2 'weiter: erwartet T3 T4'
 Press $L; S2 'zurueck: erwartet T1'
 Press $L; S2 'zurueck: erwartet T5 T2'
 Press $Co; S2 '3er: erwartet T3 T4 T5 (Seite mit T5)'
 Press $Ri; S2 'weiter: erwartet T2 T1'
 Press $Co; S2 '2er von Seite 2: erwartet T2 T1'
 Press $L; S2 'zurueck: erwartet T5 T2'
 $v=[T]::Top(-700,1300); [void][T]::ShowWindow($w[$v],3); S2 "Single $v"
 Press $Mu; Start-Sleep -Milliseconds 100; Press $Co; S2 'Doppelklick auf Multi: bleibt 2er, T5 T2'
 $v=[T]::Top(-700,-60); [T]::Move($w[$v],-1000,1100,800,500); S2 "$v nach unten sortiert: erwartet T2 T5"
} finally { Stop-Process -Id $m.Id,$tw.Id -ErrorAction SilentlyContinue; Get-Content $log -Encoding UTF8 }

param([string]$Exe)
. "$PSScriptRoot\common.ps1"
function Turns { @(Get-Content $log -Encoding UTF8 | Where-Object { $_ -match 'per page, shows' }).Count }
try {
    Expect 'start' 'T3 T4 T5'
    foreach ($pause in 600, 600, 300, 300, 150, 150, 150, 150) {
        $n = Turns; Click $next; Start-Sleep -Milliseconds $pause
        Check "mouse click, $pause ms" ((Turns) - $n -eq 1) "$((Turns) - $n) page turns"
    }
    $n = Turns; 1..6 | ForEach-Object { Press $next; Start-Sleep -Milliseconds 80 }; Start-Sleep -Milliseconds 300
    Check 'six quick clicks' ((Turns) - $n -eq 6) "$((Turns) - $n) page turns"
} finally { Finish }
exit $failed

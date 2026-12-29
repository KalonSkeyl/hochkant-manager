param([string]$Exe)
. "$PSScriptRoot\common.ps1"
try {
    Expect 'start' 'T3 T4 T5'
    Press $count; Expect 'two per page keeps the upper two' 'T3 T4'
    Press $next; Expect 'next' 'T5 T2'
    Press $next; Expect 'last page' 'T1'
    Press $next; Expect 'wraps to the start' 'T3 T4'
    Press $prev; Expect 'wraps to the end' 'T1'
    Press $prev; Expect 'previous' 'T5 T2'
    Press $count; Expect 'three per page, page of the top window' 'T3 T4 T5'
    Press $next; Expect 'next' 'T2 T1'
    Press $count; Expect 'two per page from page two' 'T2 T1'
    Press $prev; Expect 'previous' 'T5 T2'
    Show $w.T2 3; Expect 'single' 'T2'
    Press $multi; Start-Sleep -Milliseconds 100; Press $count; Expect 'double click on multi keeps two per page' 'T5 T2'
    [T]::Drag($w.T5, $area.L + 80, $area.B - 530, 800, 500); Expect 'dragged below its neighbour' 'T2 T5'
} finally { Finish }
exit $failed

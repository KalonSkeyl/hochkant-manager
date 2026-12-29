param([string]$Exe)
. "$PSScriptRoot\common.ps1"
try {
    Expect 'start' 'T3 T4 T5'
    Click $next; Expect 'mouse click: next page' 'T2 T1'
    Click $next; Expect 'mouse click: wraps to first page' 'T3 T4 T5'
    Show $w.T4 3; Expect 'maximize shows a single window' 'T4'
    Check 'single: multi button only' ((Visible $multi) -and -not (Visible $count) -and -not (Visible $orderButton))
    Press $next; Expect 'single: next' 'T5'
    Press $prev; Expect 'single: previous' 'T4'
    Press $prev; Expect 'single: previous again' 'T3'
    Press $multi; Expect 'multi button' 'T3 T4 T5'
    Show $w.T4 3; Expect 'maximize' 'T4'
    Show $w.T4 9; Expect 'restore returns to multi' 'T3 T4 T5'
    Show $w.T3 6; Expect 'minimized window makes room' 'T4 T5 T2'
    Show $w.T3 9; Expect 'restored window returns to its place' 'T3 T4 T5'
    [T]::Drag($w.T4, 300, 300, 700, 500); Expect 'dragged to another monitor' 'T3 T5 T2'
    [T]::Drag($w.T4, $area.L + 100, $area.B - 400, 700, 300); Expect 'dragged back to the bottom' 'T3 T5 T4'
    [T]::Drag($w.T3, $area.L - 7, $area.T, $area.Ri - $area.L + 14, 907); Expect 'divider dragged' 'T3 T5 T4'
    $h = [T]::Frame($w.T3); Check 'divider position' ([Math]::Abs($h.B - $h.T - 900) -le 8) "$($h.B - $h.T)"
    Post $w.T1 0x10 0 0; Post $w.T2 0x10 0 0; Expect 'two windows closed' 'T3 T5 T4'
    Check 'no arrows with a single page' (-not (Visible $prev) -and -not (Visible $next))
} finally { Finish }
exit $failed

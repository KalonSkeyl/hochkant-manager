param([string]$Exe)
. "$PSScriptRoot\common.ps1"
try {
    Expect 'start' 'T3 T4 T5'
    [T]::SwitchToThisWindow($w.T1, $true); Expect 'Alt+Tab to a covered window turns the page' 'T2 T1'
    Press $prev; Expect 'previous' 'T3 T4 T5'
    [T]::Drag($w.T3, $area.L + 80, $area.B - 330, 900, 300); Expect 'dragged to the bottom' 'T4 T5 T3'
    Show $w.T3 3; Expect 'single' 'T3'
    [T]::SwitchToThisWindow($w.T1, $true); Expect 'Alt+Tab in single view' 'T1'
    Show $w.T1 6; Expect 'minimized in single view, neighbour takes over' 'T2'
} finally { Finish }
exit $failed

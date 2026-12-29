param([string]$Exe, [string]$Screenshot)
. "$PSScriptRoot\common.ps1"
$perPage = 3
# Same geometry as OrderList.cs; $Part: 0 = upper edge, 0.5 = middle, 1 = lower edge of the row
function RowY([int]$Row, [double]$Part) {
    $s = [T]::GetDpiForWindow($list) / 96
    [int](($s * (8 + ([Math]::Floor($Row / $perPage) + 1) * 24 + $Row * 40)) + $s * 36 * $Part)
}
function DragRow([int]$From, [int]$To, [double]$Part, [switch]$Hold) {
    $a = RowY $From 0.5; $b = RowY $To $Part
    Post $list 0x201 100 $a 1; Post $list 0x200 100 ([int](($a + $b) / 2)) 1; Post $list 0x200 100 $b 1
    if (-not $Hold) { Post $list 0x202 100 $b }
}
try {
    Expect 'start' 'T3 T4 T5'
    Check 'order button visible' (Visible $orderButton)
    Click $orderButton; Check 'mouse click opens the list' (Wait-For { Visible $list } 1500)
    DragRow 4 0 0.5; Expect 'swap across pages' 'T1 T4 T5'
    Check 'list stays open' (Visible $list)
    Press $next; Expect 'swapped window is on page two' 'T2 T3'
    Press $prev; Expect 'back' 'T1 T4 T5'
    DragRow 3 1 0; Expect 'move between two windows' 'T1 T2 T4'
    DragRow 0 1 0.5; Expect 'swap on the same page' 'T2 T1 T4'
    DragRow 2 2 0.6; Expect 'dropped on itself changes nothing' 'T2 T1 T4'
    if ($Screenshot) {
        DragRow 0 4 0.5 -Hold; Start-Sleep -Milliseconds 200
        $f = [T]::Frame($list); $b = New-Object Drawing.Bitmap ($f.Ri - $f.L), ($f.B - $f.T)
        $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][T]::PrintWindow($list, $dc, 2); $g.ReleaseHdc($dc); $b.Save($Screenshot)
    } else { DragRow 0 4 0.5 -Hold }
    Post $list 0x100 0 0 0x1B; Start-Sleep -Milliseconds 100; Post $list 0x202 100 (RowY 4 0.5)
    Expect 'Esc cancels the drag' 'T2 T1 T4'; Check 'list still open' (Visible $list)
    $perPage = 2; Press $count; Expect 'two per page with open list' 'T2 T1'
    DragRow 2 0 0.5; Expect 'swap with two per page' 'T4 T1'
    Post $w.T5 0x10 0 0; Expect 'window closed with open list' 'T4 T1'
    DragRow 3 0 0.5; Expect 'list was refreshed' 'T3 T1'
    Show $w.T1 3; Expect 'single' 'T1'; Check 'single view closes the list' (-not (Visible $list))
    Press $multi; Expect 'multi' 'T3 T1'
    Click $orderButton; Check 'list opens again' (Wait-For { Visible $list } 1500)
    Click $w.T1; Check 'click elsewhere closes the list' (Wait-For { -not (Visible $list) } 1500)
    Start-Sleep -Milliseconds 600; Press $orderButton; [void](Wait-For { Visible $list } 1500); Start-Sleep -Milliseconds 700
    Press $orderButton; Check 'button closes the list' (Wait-For { -not (Visible $list) } 1500)
} finally { Finish }
exit $failed

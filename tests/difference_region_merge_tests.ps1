$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$helperPath = Join-Path $repositoryRoot 'src\AntiDupl.NET.WinForms\GUIControl\DifferenceRegionMerger.cs'
if (-not (Test-Path -LiteralPath $helperPath -PathType Leaf)) {
    throw "Difference-region helper was not found: $helperPath"
}

if (-not ('AntiDupl.NET.WinForms.DifferenceRegionMerger' -as [type])) {
    Add-Type -Path $helperPath -ErrorAction Stop
}

function Assert-Equal([int]$actual, [int]$expected, [string]$message) {
    if ($actual -ne $expected) {
        throw "$message (expected=$expected, actual=$actual)"
    }
}

# Four-direction neighbours always belong to one connected region.
$fourDirection = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $true),
    $null,
    8, 4, 2, 1, 4, 4, 2)
Assert-Equal $fourDirection.Count 1 'Four-direction adjacent cells were not merged.'
Assert-Equal $fourDirection[0].Count 2 'The four-direction region lost a marked cell.'
Write-Output 'PASS horizontal four-direction adjacency is merged.'
$verticalDirection = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $true),
    $null,
    4, 8, 1, 2, 4, 4, 2)
Assert-Equal $verticalDirection.Count 1 'Vertical four-direction adjacent cells were not merged.'
Write-Output 'PASS vertical four-direction adjacency is merged.'

# Pixel-level continuity uses the configured preview threshold, not a looser
# arbitrary colour test. At 99.90, a grayscale delta of 9 qualifies; 8 does not.
$firstPixelFragments = [byte[][]]::new(1)
$secondPixelFragments = [byte[][]]::new(1)
$firstPixelFragments[0] = [byte[]]@(0, 0, 0, 0)
$secondPixelFragments[0] = [byte[]]@(9, 8, 10, 0)
$pixelRectangles = [System.Drawing.Rectangle[]]@(
    [System.Drawing.Rectangle]::new(0, 0, 2, 2))
$thresholdMask = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::BuildDifferencePixelMask(
    $firstPixelFragments,
    $secondPixelFragments,
    $pixelRectangles,
    2, 2, 99.90)
Assert-Equal $thresholdMask[0] 1 'Pixel delta 9 should qualify for a 99.90 similarity threshold.'
Assert-Equal $thresholdMask[1] 0 'Pixel delta 8 should not qualify for a 99.90 similarity threshold.'
Assert-Equal $thresholdMask[2] 1 'Pixel delta 10 should qualify for a 99.90 similarity threshold.'
Assert-Equal $thresholdMask[3] 0 'Identical pixels should not be marked as differences.'
Write-Output 'PASS diagonal continuity mask observes the configured grayscale-difference threshold.'

# A diagonal contact by itself is not enough.
$diagonalOnly = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $false, $false, $true),
    $null,
    8, 8, 2, 2, 4, 4, 2)
Assert-Equal $diagonalOnly.Count 2 'Diagonal-only cells merged without pixel continuity.'
Write-Output 'PASS diagonal-only contact stays separate without a pixel path.'
$isolatedCornerMask = [byte[]]::new(64)
$isolatedCornerMask[2 * 8 + 3] = [byte]1
$isolatedCornerMask[5 * 8 + 4] = [byte]1
$diagonalIsolated = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $false, $false, $true),
    $isolatedCornerMask,
    8, 8, 2, 2, 4, 4, 2)
Assert-Equal $diagonalIsolated.Count 2 'Disconnected pixel changes incorrectly joined diagonal cells.'
Write-Output 'PASS isolated corner pixels do not create a false diagonal merge.'

# The two diagonal cells merge only when a four-connected difference path crosses
# the local corner neighbourhood. The path is intentionally narrow and local.
$cornerMask = [byte[]]::new(64)
$cornerPath = @(
    @(3, 2),
    @(3, 3),
    @(3, 4),
    @(4, 4),
    @(4, 5)
)
foreach ($pixel in $cornerPath) {
    $maskIndex = ([int]$pixel[1] * 8) + [int]$pixel[0]
    $cornerMask[$maskIndex] = [byte]1
}
$diagonalConnected = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $false, $false, $true),
    $cornerMask,
    8, 8, 2, 2, 4, 4, 2)
Assert-Equal $diagonalConnected.Count 1 'Diagonal cells with real pixel continuity were not merged.'
Assert-Equal $diagonalConnected[0].Count 2 'The diagonal region contains an unexpected cell.'
Write-Output 'PASS down-right diagonal contact merges only with four-connected pixel continuity.'

# Exercise the opposite diagonal orientation (top-right to bottom-left).
$oppositeCornerMask = [byte[]]::new(64)
$oppositeCornerPath = @(
    @(4, 2),
    @(4, 3),
    @(4, 4),
    @(3, 4),
    @(2, 4)
)
foreach ($pixel in $oppositeCornerPath) {
    $maskIndex = ([int]$pixel[1] * 8) + [int]$pixel[0]
    $oppositeCornerMask[$maskIndex] = [byte]1
}
$oppositeDiagonal = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($false, $true, $true, $false),
    $oppositeCornerMask,
    8, 8, 2, 2, 4, 4, 2)
Assert-Equal $oppositeDiagonal.Count 1 'Top-right/bottom-left cells with pixel continuity were not merged.'
Write-Output 'PASS down-left diagonal contact uses the correct corner quadrants.'

# An unchanged cell between two highlighted cells remains a real gap.
$separated = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    [bool[]]@($true, $false, $true),
    $null,
    12, 4, 3, 1, 4, 4, 2)
Assert-Equal $separated.Count 2 'Separate regions were incorrectly bridged across a gap.'
Write-Output 'PASS non-adjacent regions remain separate.'

# A large grid of marked cells is represented by one region, not 64 tiny regions.
$denseGrid = [bool[]]::new(64)
for ($i = 0; $i -lt $denseGrid.Length; ++$i) {
    $denseGrid[$i] = $true
}
$denseRegions = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::Merge(
    $denseGrid,
    $null,
    32, 32, 8, 8, 4, 4, 2)
Assert-Equal $denseRegions.Count 1 'A connected 8x8 difference grid was not grouped as one region.'
Assert-Equal $denseRegions[0].Count 64 'The dense region lost marked cells.'
Write-Output 'PASS region-count logic handles dense mosaics.'

# Two edge-adjacent cells should have no visible line at their shared edge.
$adjacentCells = [System.Collections.Generic.List[System.Drawing.Rectangle]]::new()
$adjacentCells.Add([System.Drawing.Rectangle]::new(0, 0, 10, 10))
$adjacentCells.Add([System.Drawing.Rectangle]::new(10, 0, 10, 10))
$adjacentOutline = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::BuildBoundarySegments($adjacentCells)
Assert-Equal $adjacentOutline.Count 6 'Two adjacent cells still expose their shared internal edge.'
Write-Output 'PASS adjacent cells expose only their combined outer contour.'

# L-shaped regions keep their outline; the common internal edges are removed.
$lShape = [System.Collections.Generic.List[System.Drawing.Rectangle]]::new()
$lShape.Add([System.Drawing.Rectangle]::new(0, 0, 10, 10))
$lShape.Add([System.Drawing.Rectangle]::new(10, 0, 10, 10))
$lShape.Add([System.Drawing.Rectangle]::new(0, 10, 10, 10))
$outline = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::BuildBoundarySegments($lShape)
Assert-Equal $outline.Count 8 'The L-shaped outline contains internal or missing edges.'
Write-Output 'PASS irregular L-shaped regions keep their true external contour.'

# A ring keeps both its external contour and the inner hole contour.
$ring = [System.Collections.Generic.List[System.Drawing.Rectangle]]::new()
for ($y = 0; $y -lt 3; ++$y) {
    for ($x = 0; $x -lt 3; ++$x) {
        if ($x -ne 1 -or $y -ne 1) {
            $ring.Add([System.Drawing.Rectangle]::new($x * 10, $y * 10, 10, 10))
        }
    }
}
$ringOutline = [AntiDupl.NET.WinForms.DifferenceRegionMerger]::BuildBoundarySegments($ring)
Assert-Equal $ringOutline.Count 16 'The ring lost its inner or outer contour.'
Write-Output 'PASS enclosed normal areas remain unfilled and retain an inner contour.'

Write-Output 'ALL DIFFERENCE REGION MERGE TESTS PASSED'

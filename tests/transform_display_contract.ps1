$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-Source([string] $relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required source file is missing: $relativePath"
    }
    return [System.IO.File]::ReadAllText($path)
}

function Require-Source([string] $source, [string] $fragment, [string] $description) {
    if (-not $source.Contains($fragment)) {
        throw "Source contract failed: $description"
    }
    Write-Host "PASS $description"
}

function Forbid-Source([string] $source, [string] $fragment, [string] $description) {
    if ($source.Contains($fragment)) {
        throw "Source contract failed: $description"
    }
    Write-Host "PASS $description"
}

$resultRowSetter = Read-Source 'src/AntiDupl.NET.WinForms/ResultRowSetter.cs'
$columnWidthPersistence = Read-Source 'src/AntiDupl.NET.WinForms/GUIControl/ResultColumnWidthPersistence.cs'
$doubleCell = Read-Source 'src/AntiDupl.NET.WinForms/DataGridViewDoubleTextBoxCell.cs'
$resultStorage = Read-Source 'src/AntiDupl/adResultStorage.cpp'
$result = Read-Source 'src/AntiDupl/adResult.cpp'
$resultHeader = Read-Source 'src/AntiDupl/adResult.h'
$resultFilter = Read-Source 'src/AntiDupl/adDuplResultFilter.cpp'
$resultFilterHeader = Read-Source 'src/AntiDupl/adDuplResultFilter.h'
$publicApi = Read-Source 'src/AntiDupl/AntiDupl.h'
$progressPanel = Read-Source 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
$orientationTests = Read-Source 'tests/native_transform_orientation.cpp'
$managedResult = Read-Source 'src/AntiDupl.NET.Core/CoreResult.cs'

Require-Source $resultRowSetter 'Path.GetPathRoot(normalized)' 'Short directory labels retain the drive or UNC root.'
Require-Source $resultRowSetter 'parts.Length - 2' 'Short directory labels retain the final two parent folders.'
Require-Source $resultRowSetter 'root + "...\\" + tail' 'Short directory labels abbreviate the middle of the path.'
Require-Source $resultRowSetter 'GetTransformToolTip(result.transform' 'The transform column supplies direction-aware tooltip text.'
Require-Source $resultRowSetter '第 1 張圖片旋轉 90°' 'Traditional Chinese tooltip identifies the first image and its rotation.'
Require-Source $resultRowSetter '不會修改原始圖片' 'Transform tooltip states that original files are not modified.'
Require-Source $resultRowSetter 'if ((int)transform < 0)' 'The WinForms layer handles the native uncertain-transform sentinel.'
Require-Source $resultRowSetter '方向不確定' 'Traditional Chinese UI explains why the angle is not asserted.'
Require-Source $resultRowSetter 'GetTransformDisplayText(CoreDll.TransformType transform)' 'The result grid has a dedicated visible direction-label formatter.'
Require-Source $resultRowSetter 'new DataGridViewTextBoxCell();' 'The transform result is rendered as readable text rather than an icon-only cell.'
Require-Source $resultRowSetter 'transformCell.Value = GetTransformDisplayText(result.transform);' 'The transform text is assigned from the native direction result.'
Require-Source $resultRowSetter '第1張：旋轉90°' 'The visible Traditional Chinese label says which image needs a 90-degree turn.'
Require-Source $resultRowSetter '第1張：水平翻轉＋270°' 'The visible Traditional Chinese label describes a horizontal mirror plus 270-degree rotation.'
Require-Source $resultRowSetter 'Image 1: Horizontal flip + 270°' 'The visible fallback label identifies the horizontal mirror and 270-degree rotation.'
Require-Source $resultRowSetter 'return traditionalChinese ? "方向不確定" : "Uncertain";' 'Unresolved directions remain explicit instead of inventing an angle.'
Require-Source $resultRowSetter 'first image in the canonical' 'The formatter documents that the label refers to the canonical first image.'

# Transform values are row data, not column headings. A long transform label
# must never become a non-shrinkable minimum for the entire result column.
Require-Source $columnWidthPersistence 'TextRenderer.MeasureText(' 'Result column minimum widths are measured with the active UI font.'
Require-Source $columnWidthPersistence 'string header = column.Name ?? string.Empty;' 'Result column minimum measurement uses the localized header only.'
Require-Source $columnWidthPersistence 'column.MinimumWidth = minimumWidth;' 'Each result column retains a minimum large enough for its header.'
Forbid-Source $columnWidthPersistence 'GetTransformTextMinimumWidth' 'The old longest-transform-label minimum-width calculation must remain removed.'
Forbid-Source $columnWidthPersistence 'Horizontal flip + 270°' 'English transform row text must not force the column minimum wider.'
Forbid-Source $columnWidthPersistence '第1張：水平翻轉＋270°' 'Traditional Chinese transform row text must not force the column minimum wider.'

Require-Source $resultRowSetter 'FileDirectory].ToolTipText = result.first.path' 'The first file-directory cell retains the complete path in its tooltip.'
Require-Source $resultRowSetter 'SecondFileDirectory].ToolTipText = result.second.path' 'The second file-directory cell retains the complete path in its tooltip.'
Require-Source $doubleCell 'm_toolTipTextOverride' 'Paired directory cells support an explicit full-path tooltip.'
Require-Source $doubleCell 'ToolTipText = m_toolTipTextOverride' 'Paired directory cells show the full-path tooltip even when short text fits.'

$orientationIndex = $resultStorage.IndexOf('pResult->OrientByPath();', [System.StringComparison]::Ordinal)
$deduplicationIndex = $resultStorage.IndexOf('m_pDuplResultFilter->AlreadyHas(pResult)', [System.StringComparison]::Ordinal)
if ($orientationIndex -lt 0 -or $deduplicationIndex -lt 0 -or $orientationIndex -ge $deduplicationIndex) {
    throw 'Source contract failed: pair direction must be canonicalized before duplicate-result filtering.'
}
Write-Host 'PASS Pair direction is canonicalized before transform de-duplication.'

Require-Source $resultHeader 'bool IsTransformGeometricallyPlausible(TTransformType candidate) const;' 'The result model declares the transform geometry check.'
Require-Source $result 'firstIsLandscape != secondIsLandscape' 'Quarter-turn directions require swapped landscape/portrait orientation.'
Require-Source $result 'firstIsLandscape == secondIsLandscape' 'Straight/half-turn directions require matching landscape/portrait orientation.'
Require-Source $result 'IsTransformGeometricallyPlausible(transform) ?' 'Native API export prevents unsupported transform directions from reaching clients.'
Require-Source $publicApi 'AD_TRANSFORM_UNCERTAIN = -1' 'The native API documents the uncertain-transform result value.'
Require-Source $publicApi 'AD_TRANSFORM_TURN_0 = 0' 'The established transform enum values retain their original numeric assignments.'
Require-Source $publicApi 'AD_TRANSFORM_MIRROR_TURN_270 = 7' 'The final established transform enum value remains unchanged.'
Require-Source $publicApi 'AD_TRANSFORM_SIZE' 'The transform enum size sentinel remains available to existing code.'
Require-Source $managedResult 'The value -1 means that the pair is' 'Managed result XML documentation explains the uncertain-transform sentinel.'
Require-Source $resultFilter 'pResult->difference < entry.transformDifferences[candidateTransform]' 'Each transform retains its lowest observed difference score.'
Require-Source $resultFilter 'bestDifference + TRANSFORM_DIFFERENCE_TIE_TOLERANCE' 'Scores inside the existing non-identical-pixel floor are treated as indistinguishable for direction.'
Require-Source $resultFilter 'plausibleCandidateCount != 1' 'A direction is reported only when exactly one near-best transform is geometrically plausible.'
Require-Source $resultFilter 'if(bestDifference == (std::numeric_limits<double>::max)())' 'Invalid transform candidates cannot leak an infinite score into results.'
Require-Source $resultFilter 'entry.result->transform = resolvedTransform' 'The uniquely plausible near-best transform is the only angle reported.'
Require-Source $resultFilter 'entry.result->difference = bestDifference' 'The result retains the absolute minimum difference independently of its reported direction.'
Require-Source $resultFilterHeader 'double transformDifferences[AD_TRANSFORM_SIZE]' 'The de-duplication entry retains the best score for each transform.'
Require-Source $orientationTests 'RunSameAspectQuarterTurnGuardTest' 'A same-aspect portrait quarter-turn candidate has an explicit geometry-guard regression case.'
Require-Source $orientationTests 'RunSymmetricImageMinimumDifferenceFloorTieTest' 'Symmetric images whose equivalent directions differ only by the minimum-score floor are covered by a regression test.'
Require-Source $orientationTests 'same-aspect-portrait-quarter-turn-guard' 'The same-aspect orientation regression uses its own isolated synthetic fixture.'
Require-Source $orientationTests 'constexpr std::uint32_t width = 256u;' 'The orientation-guard fixture uses a defined portrait width.'
Require-Source $orientationTests 'constexpr std::uint32_t height = squareSide * 2u;' 'The orientation-guard fixture keeps both source images portrait at a 2:1 height-to-width ratio.'
Require-Source $orientationTests 'WriteBitmap(firstPath, width, height,' 'The first synthetic portrait fixture is written at its intended source dimensions.'
Require-Source $orientationTests 'WriteBitmap(secondPath, width, height,' 'The second synthetic portrait fixture uses the same source dimensions.'
Require-Source $orientationTests 'AD_COMPARING_BLOCK_SSIM, 1.0, true, label, &bestDifference' 'The geometry guard runs with a valid strict BlockSSIM threshold and captures its actual match difference.'
Require-Source $orientationTests 'bestDifference <= 0.01' 'The geometry guard verifies that the transformed candidate is a near-exact match.'
Require-Source $orientationTests 'actual == AD_TRANSFORM_UNCERTAIN' 'The geometry guard requires a retained duplicate pair with an uncertain direction.'
Require-Source $orientationTests 'AD_COMPARING_BLOCK_SSIM, 5.0' 'Real sample self-rotation coverage remains enabled at its previous threshold.'
Require-Source $orientationTests 'AD_COMPARING_BLOCK_SSIM, 20.0' 'The original distinct-page negative test remains enabled.'

# The progress path is display-only: a borderless Label avoids the TextBox
# bottom edge and scrollbar, while AutoEllipsis and the tooltip preserve access.
Require-Source $progressPanel 'm_pathLabel = new Label();' 'The progress path uses a simple label instead of an editable text box.'
Require-Source $progressPanel 'm_pathLabel.AutoSize = false;' 'The path label fills the measured row without changing the table layout width.'
Require-Source $progressPanel 'm_pathLabel.AutoEllipsis = true;' 'Long paths are shortened visually on one line rather than wrapping.'
Require-Source $progressPanel 'm_pathLabel.BorderStyle = BorderStyle.None;' 'The path row has no bottom or surrounding border line.'
Require-Source $progressPanel 'm_pathLabel.TextAlign = ContentAlignment.MiddleLeft;' 'The path is aligned to the left and vertically centered.'
Require-Source $progressPanel 'm_pathLabel.Text = m_fullPath;' 'The complete unmodified source path is retained by the label during layout measurement.'
Require-Source $progressPanel 'm_pathLabel.Text = display;' 'The display label receives the full path string without manual truncation.'
Require-Source $progressPanel 'm_pathToolTip.SetToolTip(m_pathLabel, m_fullPath)' 'The exact original path remains available through the tooltip.'
Require-Source $progressPanel 'm_pathLabel.Visible = false;' 'The optional path row starts hidden before a path is active.'
Require-Source $progressPanel 'm_pathLabel.Visible = hasPath;' 'The optional path row is shown only while a non-empty path is active.'
Require-Source $progressPanel 'm_fullPath = nextPath;' 'The full source path is retained independently from the display control.'
Require-Source $progressPanel 'MeasurePathTextWidth(string fullPath, Font font)' 'The preferred dialog width is based on measured path text.'
Require-Source $progressPanel 'GetMaximumContentWidth()' 'Path-driven width growth is capped against the monitor work area.'
Require-Source $progressPanel 'MAX_DIALOG_WORK_AREA_RATIO = 0.88;' 'The progress dialog is kept within 88 percent of the monitor work-area width.'
Forbid-Source $progressPanel 'm_pathTextBox' 'The replaced TextBox field must not remain in the current implementation.'
Forbid-Source $progressPanel 'ScrollBars.Horizontal' 'The path field must not reserve a horizontal scrollbar or its bottom edge.'
Forbid-Source $progressPanel 'WrapPathToLines' 'The former manual multi-line path formatting is removed.'
Require-Source $progressPanel 'm_totalLabel.Text = m_totalPrefix + m_totalCount.ToString();' 'The total counter value is displayed with its meaning.'
Require-Source $progressPanel 'm_processedLabel.Text = m_processedPrefix + m_processedCount.ToString();' 'The processed counter value is displayed with its meaning.'
Require-Source $progressPanel 'ColumnStyle(SizeType.Percent, 100F)' 'The progress bar receives all remaining row width.'
Require-Source $progressPanel 'ColumnStyle(SizeType.AutoSize)' 'The two progress counters use content-based columns.'
Forbid-Source $progressPanel 'ColumnStyle(SizeType.Percent, 40F)' 'The old arbitrary 40-percent progress split must not return.'
Require-Source $progressPanel 'private const int MINIMUM_PROGRESS_WIDTH = 200;' 'The progress bar retains a readable 200-pixel logical minimum.'
Require-Source $progressPanel 'private const int MINIMUM_PATH_DISPLAY_WIDTH = 600;' 'The progress panel has a wider baseline before measuring path length.'
Require-Source $progressPanel 'm_pathLabel.MinimumSize = new Size(0, m_pathLabel.Height);' 'The path row enforces its height without forcing an unlimited width.'
Require-Source $progressPanel 'm_tableLayoutPanel.SetColumnSpan(m_pathLabel, 3);' 'The path occupies the full row beneath the counters and progress bar.'
Require-Source $progressPanel 'm_observedPathTextWidth = Math.Max(m_observedPathTextWidth, measuredPathWidth);' 'Progress dialog width grows for longer paths without shrinking between files.'

$configuration = Read-Source 'src/AntiDupl/adConfig.h'
Require-Source $configuration 'TRANSFORM_DIFFERENCE_TIE_TOLERANCE = MIN_DIFFERENCE_OF_DIFFERENT_PIXELS' 'Direction tie tolerance is derived from the existing minimum-difference floor, not an arbitrary score threshold.'

& (Join-Path $PSScriptRoot 'ui_progress_column_width_contract.ps1')
if (-not $?) {
    throw 'Progress dialog and result column width contract tests failed.'
}

Write-Host 'ALL TRANSFORM DISPLAY AND DIRECTION CONTRACTS PASSED'

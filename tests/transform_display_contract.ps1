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

$resultRowSetter = Read-Source 'src/AntiDupl.NET.WinForms/ResultRowSetter.cs'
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
Require-Source $resultRowSetter 'root + "...\\\\" + tail' 'Short directory labels abbreviate the middle of the path.'
Require-Source $resultRowSetter 'GetTransformToolTip(result.transform' 'The transform column supplies direction-aware tooltip text.'
Require-Source $resultRowSetter '第 1 張圖片旋轉 90°' 'Traditional Chinese tooltip identifies the first image and its rotation.'
Require-Source $resultRowSetter '不會修改原始圖片' 'Transform tooltip states that original files are not modified.'
Require-Source $resultRowSetter 'if ((int)transform < 0)' 'The WinForms layer handles the native uncertain-transform sentinel.'
Require-Source $resultRowSetter '方向不確定' 'Traditional Chinese UI explains why the angle is not asserted.'
Require-Source $resultRowSetter 'graphics.DrawIcon(SystemIcons.Question' 'Uncertain transform has a visible question-mark indicator scaled to the other transform icons.'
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

Require-Source $progressPanel 'GetDisplayPath(string fullPath)' 'The progress dialog abbreviates long paths instead of resizing to their full length.'
Require-Source $progressPanel 'Path.GetPathRoot(normalized)' 'Progress path display preserves drive or UNC share roots.'
Require-Source $progressPanel 'parts.Length - 3, 3' 'Progress path display keeps the last two folders and filename.'
Require-Source $progressPanel 'm_pathToolTip.SetToolTip(m_pathLabel, fullPath)' 'The progress panel keeps the complete path accessible by tooltip.'
Require-Source $progressPanel 'new ColumnStyle(SizeType.Percent, 40F)' 'The progress column uses 40 percent of the available width.'
Require-Source $progressPanel 'new ColumnStyle(SizeType.Percent, 60F)' 'The path column uses 60 percent of the available width.'
Require-Source $progressPanel 'private const int MINIMUM_PROGRESS_WIDTH = 120;' 'The progress bar retains its defined minimum width.'
Require-Source $progressPanel 'private const int MINIMUM_PATH_WIDTH = 160;' 'The path label retains its defined minimum width.'
Require-Source $progressPanel 'm_complexProgressBar.MinimumSize = new Size(MINIMUM_PROGRESS_WIDTH, 0);' 'The progress bar applies the minimum width to its control.'
Require-Source $progressPanel 'm_pathLabel.MinimumSize = new Size(MINIMUM_PATH_WIDTH, 0);' 'The path label applies the minimum width to its control.'

$configuration = Read-Source 'src/AntiDupl/adConfig.h'
Require-Source $configuration 'TRANSFORM_DIFFERENCE_TIE_TOLERANCE = MIN_DIFFERENCE_OF_DIFFERENT_PIXELS' 'Direction tie tolerance is derived from the existing minimum-difference floor, not an arbitrary score threshold.'

Write-Host 'ALL TRANSFORM DISPLAY CONTRACT TESTS PASSED'

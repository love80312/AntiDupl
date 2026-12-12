$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-RepositoryText([string]$relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required UI source file was not found: $relativePath"
    }
    return Get-Content -LiteralPath $path -Raw
}

function Assert-Contains([string]$text, [string]$pattern, [string]$message) {
    if ($text -notmatch $pattern) {
        throw $message
    }
}

function Assert-NotContains([string]$text, [string]$pattern, [string]$message) {
    if ($text -match $pattern) {
        throw $message
    }
}

$mainToolStrip = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainToolStrip.cs'
$algorithmList = [regex]::Match(
    $mainToolStrip,
    '(?s)ALGORITHMS\s*=\s*\{(?<entries>.*?)\};'
)
if (-not $algorithmList.Success) {
    throw 'MainToolStrip does not declare the toolbar algorithm list.'
}

$expectedAlgorithms = @(
    'SquaredSum',
    'SSIM',
    'LocalColor',
    'BlockSSIM',
    'Hybrid'
)
foreach ($algorithm in $expectedAlgorithms) {
    if ($algorithmList.Groups['entries'].Value -notmatch "AlgorithmComparing\.$algorithm\b") {
        throw "MainToolStrip algorithm list is missing $algorithm."
    }
}

Assert-Contains $mainToolStrip 'AlgorithmDisplayName\(Strings strings, AlgorithmComparing algorithm\)' `
    'MainToolStrip must resolve every toolbar label from the localized algorithm resources.'
Assert-Contains $mainToolStrip 'CoreOptionsForm_AlgorithmComparingLabeledComboBox_BlockSSIM' `
    'MainToolStrip is missing the localized Block SSIM label.'
Assert-Contains $mainToolStrip 'CoreOptionsForm_AlgorithmComparingLabeledComboBox_Hybrid' `
    'MainToolStrip is missing the localized Hybrid label.'
Assert-Contains $mainToolStrip 'foreach\s*\(AlgorithmComparing algorithm in ALGORITHMS\)' `
    'MainToolStrip must populate the combo box from the complete algorithm list.'
Write-Output 'PASS toolbar exposes all five implemented algorithms and localized labels.'

$statusStrip = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'
Assert-NotContains $statusStrip 'Width\s*/\s*3' `
    'MainStatusStrip must not force every label into a fixed one-third width.'
Assert-Contains $statusStrip 'label\.AutoSize\s*=\s*true' `
    'MainStatusStrip labels must size to their actual localized text.'
Assert-Contains $statusStrip 'HorizontalStackWithOverflow' `
    'MainStatusStrip must allow items to overflow into the accessible overflow menu.'
Assert-Contains $statusStrip 'label\.Overflow\s*=\s*ToolStripItemOverflow\.AsNeeded' `
    'MainStatusStrip labels must use the standard overflow behavior.'
Assert-Contains $statusStrip 'ShowItemToolTips\s*=\s*true' `
    'MainStatusStrip must expose full text through tooltips when space is limited.'
Write-Output 'PASS status labels auto-size and retain full text through ToolTips/overflow.'

$mainForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/MainForm.cs'
Assert-Contains $mainForm 'DEFAULT_WIDTH\s*=\s*1180' `
    'Main form default width must be the revised 1180 logical-pixel target.'
Assert-Contains $mainForm 'DEFAULT_HEIGHT\s*=\s*720' `
    'Main form default height must be the revised 720 logical-pixel target.'
Assert-Contains $mainForm 'workingArea\.Width\s*\*\s*0\.78' `
    'Main form width must be capped to 78 percent of the monitor working area.'
Assert-Contains $mainForm 'workingArea\.Height\s*\*\s*0\.80' `
    'Main form height must be capped to 80 percent of the monitor working area.'
Assert-Contains $mainForm 'FitWindowSize\(m_options\.mainFormOptions\.size,\s*workingArea\)' `
    'Saved main form sizes must also be constrained for the current display.'
$mainFormOptions = Read-RepositoryText 'src/AntiDupl.NET.WinForms/MainFormOptions.cs'
Assert-Contains $mainFormOptions 'return\s+MainForm\.DefaultWindowSize\(\)' `
    'MainFormOptions must use the same display-aware default-size calculation.'
Write-Output 'PASS main form defaults and restored dimensions are constrained to the current work area.'

$settingsForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.cs'
foreach ($algorithm in $expectedAlgorithms) {
    if ($settingsForm -notmatch "AlgorithmComparing\.$algorithm\b") {
        throw "CoreOptionsForm is missing $algorithm."
    }
}
Assert-Contains $settingsForm 'checkTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Compare options page must remain scrollable when DPI or localized text increases its height.'
Assert-Contains $settingsForm 'MaximumSize\s*=\s*new\s+System\.Drawing\.Size\(availableWidth,\s*0\)' `
    'Algorithm description must wrap to the available tab width.'
$settingsLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.Layout.cs'
Assert-Contains $settingsLayout 'protected\s+override\s+void\s+OnShown' `
    'Options dialog must apply its final display constraints when it is shown.'
Assert-Contains $settingsLayout 'workingArea\.Height\s*\*\s*0\.84' `
    'Options dialog must be capped to 84 percent of the current working-area height.'
Assert-Contains $settingsLayout 'FormatDescriptionForReading' `
    'Options descriptions must receive readable paragraph spacing.'
Assert-Contains $settingsLayout 'TextChanged\s*\+=' `
    'Algorithm description spacing must be reapplied when the selected algorithm changes.'
Assert-Contains $settingsLayout 'new\s+Padding\(8,\s*10,\s*8,\s*14\)' `
    'Option description labels must retain readable outer paragraph spacing.'
Write-Output 'PASS options dialog is work-area limited and description paragraphs are spaced on load and selection changes.'

$startupForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/StartFinishForm.cs'
Assert-Contains $startupForm 'ClientSize\s*=\s*new\s+Size\(500,\s*520\)' `
    'Startup components dialog must use the reduced initial height.'
Assert-Contains $startupForm 'workingArea\.Height\s*\*\s*0\.80' `
    'Startup dialog must be capped to 80 percent of the working-area height.'
Assert-Contains $startupForm 'm_aboutProgramPanel\.AutoScroll\s*=\s*true' `
    'Startup information must remain accessible when the dialog is reduced.'
Assert-Contains $startupForm 'AutoScrollMinSize\s*=\s*new\s+Size\(\s*0,' `
    'Startup panel must calculate its vertical scroll extent.'
Write-Output 'PASS startup dialog leaves screen space while retaining scroll access to its content.'

$pathsForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CorePathsForm.cs'
Assert-Contains $pathsForm 'm_searchCheckedList\.HorizontalScrollbar\s*=\s*true' `
    'Search path list must expose a horizontal scrollbar for long paths.'
Assert-Contains $pathsForm 'm_ignoreListBox\.HorizontalScrollbar\s*=\s*true' `
    'Ignore path list must expose a horizontal scrollbar for long paths.'
Assert-Contains $pathsForm 'AdjustWidthToPaths\(' `
    'Path dialog must measure localized button widths and path content.'
Write-Output 'PASS path lists support long paths and the dialog adjusts to localized actions.'

$hotKeysForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectHotKeysForm.cs'
Assert-Contains $hotKeysForm 'hotKeysPanel\.AutoScroll\s*=\s*true' `
    'Hotkey dialog must allow scrolling when content exceeds the available height.'

$horizontalColumns = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectHorizontalColumnsForm.cs'
$verticalColumns = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectVerticalColumnsForm.cs'
Assert-Contains $horizontalColumns 'columnsTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Horizontal column selector must scroll when content exceeds the monitor working area.'
Assert-Contains $verticalColumns 'columnsTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Vertical column selector must scroll when content exceeds the monitor working area.'
Write-Output 'PASS hotkey and column-selection dialogs keep overflow content reachable.'

# About and search dialogs must retain their content when the display is scaled.
$aboutForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/AboutProgramForm.cs'
Assert-Contains $aboutForm 'AutoScaleMode\s*=\s*AutoScaleMode\.Dpi' `
    'About dialog must scale its controls with the display DPI.'
Assert-Contains $aboutForm 'm_aboutProgramPanel\.AutoScroll\s*=\s*true' `
    'About dialog must keep all component/version rows reachable.'
Assert-Contains $aboutForm 'RowStyle\(SizeType\.Percent,\s*100F\)' `
    'About dialog content must use a viewport rather than an AutoSize row that pushes the button offscreen.'
Assert-Contains $aboutForm 'UpdateAboutProgramScrollExtent' `
    'About dialog must calculate the full scrollable content extent.'
$searchForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs'
Assert-Contains $searchForm 'AutoScaleMode\s*=\s*AutoScaleMode\.Dpi' `
    'Search progress dialog must scale its controls with the display DPI.'
Assert-Contains $searchForm 'FitToWorkingArea\(' `
    'Search progress dialog must fit inside the active monitor working area.'
Assert-Contains $searchForm 'RowStyle\(SizeType\.AutoSize\)' `
    'Search progress buttons must use an AutoSize row so their lower edges are not clipped.'
$previewBase = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewBase.cs'
Assert-NotContains $previewBase 'm_toolStripPanel\.BackColor\s*=\s*SystemColors\.Control' `
    'Dynamically created result preview toolbars must not retain the default Windows grey background.'
Assert-Contains $previewBase 'm_toolStripPanel\.BackColor\s*=\s*ThemeColors\.ToolStripBackground' `
    'Result preview toolbar panel must use the selected application theme.'
Assert-Contains $previewBase 'm_buttonLayout\.BackColor\s*=\s*panelBackground' `
    'Empty preview button-layout space must use the selected application theme.'
Write-Output 'PASS about/search dialogs scale and retain content; dynamically created preview buttons use the active theme.'

# Difference-marker source contracts protect the grouping and drawing behaviour.
$pairPreview = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewDuplPair.cs'
$picturePanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/PictureBoxPanel.cs'
$regionMerger = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/DifferenceRegionMerger.cs'
Assert-Contains $pairPreview 'DifferenceRegionMerger\.Merge\(' `
    'Pair preview must group marked fragments into connected regions.'
Assert-Contains $pairPreview 'regions\.Count\s*>\s*Math\.Max\(0,\s*m_options\.resultsOptions\.NotHighlightMaxFragments\)' `
    'The display suppression limit must count connected regions instead of raw cells.'
Assert-NotContains $pairPreview 'rectangles\.Count\s*>\s*m_options\.resultsOptions\.NotHighlightMaxFragments' `
    'The old all-or-nothing raw-fragment suppression gate must be removed.'
Assert-Contains $picturePanel 'DifferenceRegionMerger\.BuildBoundarySegments\(scaledRectangles\)' `
    'PictureBoxPanel must cache the merged external contour.'
Assert-Contains $picturePanel 'graphics\.DrawLine\(outerPen,\s*x1,\s*y1,\s*x2,\s*y2\)' `
    'PictureBoxPanel must draw outer contour segments rather than every cell rectangle.'
Assert-NotContains $picturePanel 'graphics\.DrawRectangle\(' `
    'Per-cell rectangle outlines would reintroduce visible internal grid lines.'
Assert-Contains $picturePanel 'graphics\.FillRectangle\(fillBrush,\s*drawRectangle\)' `
    'Difference fills must remain confined to the actual marked cells.'
Assert-Contains $regionMerger 'HasFourConnectedCornerPath' `
    'Diagonal merging must be gated by a four-connected pixel path.'
Assert-Contains $regionMerger 'if\s*\(x\s*>\s*0\s*&&\s*markedFragments\[index\s*-\s*1\]\)' `
    'Four-direction horizontal adjacency must always merge.'
Write-Output 'PASS difference-region grouping and external-contour rendering source contracts.'

& (Join-Path $PSScriptRoot 'difference_region_merge_tests.ps1')
if (-not $?) {
    throw 'Difference-region merge regression tests failed.'
}

Write-Output 'ALL WINFORMS UI AND DIFFERENCE REGION CONTRACT TESTS PASSED'
Write-Output 'NOTE: These tests verify source contracts and merge geometry; they do not replace interactive screenshot testing at real Windows DPI settings.'

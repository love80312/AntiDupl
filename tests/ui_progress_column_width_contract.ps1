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
    Write-Output "PASS $message"
}

function Assert-NotContains([string]$text, [string]$pattern, [string]$message) {
    if ($text -match $pattern) {
        throw $message
    }
    Write-Output "PASS $message"
}

$searchForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs'
Assert-NotContains $searchForm 'new\s+Size\(\s*860\s*,' `
    'Search progress must not retain the former fixed 860-pixel initial width.'
Assert-Contains $searchForm 'ClientSize\s*=\s*new\s+Size\(1,\s*1\)' `
    'Search progress may start from a neutral initial size before content measurement.'
Assert-Contains $searchForm 'ProgressDialogLayout\.FitToWorkingArea\(' `
    'Search progress must use the shared measured sizing helper.'
Assert-Contains $searchForm 'm_mainForm\s*\);' `
    'Search progress must use the main form as its monitor and centering reference.'
Assert-Contains $searchForm 'mainTableLayoutPanel\.AutoSize\s*=\s*true' `
    'Search progress root must size itself from its content.'
Assert-Contains $searchForm 'mainTableLayoutPanel\.RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\)' `
    'Search progress rows must not reserve unused percentage height.'
Write-Output 'PASS search progress uses compact content-first sizing.'

$progressLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressDialogLayout.cs'
Assert-Contains $progressLayout 'root\.AutoSize\s*=\s*true' `
    'Shared progress dialog root must measure its child content.'
Assert-Contains $progressLayout 'root\.RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\)' `
    'Both progress and button rows must use natural content height.'
Assert-Contains $progressLayout 'layout\.GetPreferredSize\(Size\.Empty\)' `
    'Dialog sizing must use the current measured preferred size.'
Assert-Contains $progressLayout 'if\s*\(!form\.IsHandleCreated\)' `
    'The neutral one-pixel size is allowed only during the initial pre-handle measurement.'
Assert-NotContains $progressLayout 'form\.ClientSize\s*=\s*new Size\(1,\s*1\)\s*;\s*layout\.PerformLayout' `
    'Visible progress dialogs must not be reset to one pixel before every reflow.'
Assert-NotContains $progressLayout 'root\.RowStyles\.Add\(new RowStyle\(SizeType\.Percent,\s*100F\)\)' `
    'The progress content row must not reserve elastic blank height.'
Write-Output 'PASS shared progress dialogs reflow from preferred content without repeated one-pixel resets.'

$progressPanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Assert-Contains $progressPanel 'label\.AutoSize\s*=\s*false' `
    'Counter labels must not use AutoSize together with Dock Fill.'
Assert-Contains $progressPanel 'label\.Dock\s*=\s*DockStyle\.Fill' `
    'Counter labels must fill their explicitly measured cells.'
Assert-Contains $progressPanel 'style\.SizeType\s*=\s*SizeType\.Absolute' `
    'Counter and path columns must be converted to explicit measured widths.'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*100F\)' `
    'Only the progress bar may consume the remaining flexible width.'
Assert-Contains $progressPanel 'SetAbsoluteColumnWidth\(0,\s*counterWidth\)' `
    'The total counter column must use the measured counter width.'
Assert-Contains $progressPanel 'SetAbsoluteColumnWidth\(1,\s*counterWidth\)' `
    'The current counter column must use the measured counter width.'
Assert-Contains $progressPanel 'm_pathLabel\.AutoEllipsis\s*=\s*true' `
    'A bounded path column must ellipsize instead of forcing the dialog wider.'
Assert-Contains $progressPanel 'm_pathLabel\.MinimumSize\s*=\s*new Size\(m_pathColumnWidth,\s*0\)' `
    'The optional path label must apply its measured width.'
Assert-Contains $progressPanel 'Math\.Min\(MaximumPathWidth\(\),\s*m_pathLabel\.PreferredSize\.Width\)' `
    'The optional path column must remain bounded by the DPI-aware width cap.'
Assert-Contains $progressPanel 'm_pathLabel\.Margin\.Horizontal' `
    'The path margin must be included exactly once in the minimum width.'
Assert-Contains $progressPanel 'm_pathLabel\.Visible\s*=\s*false' `
    'The path column must collapse when there is no active path.'
Assert-Contains $progressPanel 'MeasureCounterWidth\(' `
    'Counter widths must follow the current displayed digit count.'
Assert-Contains $progressPanel 'GetPreferredSize\(Size proposedSize\)' `
    'Progress panel preferred height must match its measured row instead of Panel default height.'
Assert-Contains $progressPanel 'if\s*\(minimumSizeChanged\)\s*RequestContainingDialogLayout\(\)' `
    'The containing dialog must reflow only when its measured minimum dimensions change.'
Assert-Contains $progressPanel 'm_pathToolTip\.Dispose\(\)' `
    'The progress panel must release its ToolTip component.'
Write-Output 'PASS progress counters remain visible, the progress bar takes leftover space, and path width is bounded.'

$columnWidths = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultColumnWidthPersistence.cs'
Assert-NotContains $columnWidths 'GetTransformTextMinimumWidth|水平翻轉\+270°|Horizontal flip \+ 270°' `
    'Transform-column minimum width must not be based on the longest possible row value.'
Assert-Contains $columnWidths 'TextRenderer\.MeasureText\(\s*header' `
    'Column minimums must be measured from the localized header text.'
Assert-Contains $columnWidths 'column\.MinimumWidth\s*=\s*minimumWidth' `
    'The measured header width must remain the lower bound for a column.'
Assert-Contains $columnWidths 'if\s*\(autoFit\)\s*column\.Width\s*=\s*minimumWidth' `
    'Automatic sizing must use the header-only width as its baseline.'
Assert-Contains $columnWidths 'PersistCurrentWidths\(\)' `
    'Switching to manual sizing must continue to persist all current widths.'
Assert-Contains $columnWidths 'AllowUserToOrderColumns\s*=\s*false' `
    'Dragging a header must not unexpectedly reorder a result column out of view.'

$resultsGrid = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsListView.cs'
Assert-Contains $resultsGrid 'AllowUserToResizeColumns\s*=\s*true' `
    'Disabling header reordering must not disable column-divider resizing.'

$resultRows = Read-RepositoryText 'src/AntiDupl.NET.WinForms/ResultRowSetter.cs'
Assert-Contains $resultRows 'transformCell\.ToolTipText\s*=\s*GetTransformToolTip' `
    'The full transformation explanation must remain available through the existing tooltip.'
Write-Output 'PASS transform column can shrink to its header while retaining its full tooltip explanation.'
Write-Output 'ALL PROGRESS DIALOG AND RESULT COLUMN WIDTH CONTRACTS PASSED'

# Run the focused regression checks for the fixes in this package.
& (Join-Path $PSScriptRoot 'ui_path_and_progress_layout_contract.ps1')
if (-not $?) {
    throw 'Path and progress layout source-contract tests failed.'
}

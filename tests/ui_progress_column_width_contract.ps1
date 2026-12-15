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
Assert-Contains $progressLayout 'NormalizeContentSizedChildLayout\(childLayout\)' `
    'Nested content-sized button tables must be normalized before measuring the dialog.'
Assert-Contains $progressLayout 'button\.MinimumSize\s*=\s*new Size\(' `
    'Progress dialog buttons must retain a consistent DPI-aware minimum touch target.'
Write-Output 'PASS shared progress dialogs reflow from measured content and normalize their button row.'

$progressPanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Assert-Contains $progressPanel 'label\.AutoSize\s*=\s*false' `
    'Counter labels must not use AutoSize together with Dock Fill.'
Assert-Contains $progressPanel 'label\.Dock\s*=\s*DockStyle\.Fill' `
    'Counter labels must fill their explicitly measured cells.'
Assert-Contains $progressPanel 'style\.SizeType\s*=\s*SizeType\.Absolute' `
    'Counter columns must use explicit measured widths.'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*100F\)' `
    'Only the progress bar may consume the remaining flexible width.'
Assert-Contains $progressPanel 'SetAbsoluteColumnWidth\(0,\s*counterWidth\)' `
    'The total counter column must use the measured counter width.'
Assert-Contains $progressPanel 'SetAbsoluteColumnWidth\(1,\s*counterWidth\)' `
    'The processed counter column must use the measured counter width.'
Assert-Contains $progressPanel 'm_pathLabel\s*=\s*new Label\(\)' `
    'The progress path uses a borderless label instead of a framed text box.'
Assert-NotContains $progressPanel 'm_pathTextBox|ScrollBars\.Horizontal|HorizontalScrollBarHeight' `
    'The progress path has no bottom horizontal scrollbar.'
Assert-Contains $progressPanel 'm_pathLabel\.TextAlign\s*=\s*ContentAlignment\.MiddleLeft' `
    'The borderless path label remains a single left-aligned visual line.'
Assert-Contains $progressPanel 'm_pathLabel\.AutoEllipsis\s*=\s*true' `
    'Long paths cannot wrap into an unwanted second line.'
Assert-Contains $progressPanel 'm_pathLabel\.BorderStyle\s*=\s*BorderStyle\.None' `
    'The path row has no trailing border line.'
Assert-Contains $progressPanel 'm_pathLabel\.Text = m_fullPath' `
    'The label displays the entire path without manual line breaks.'
Assert-Contains $progressPanel 'GetMaximumContentWidth\(' `
    'Path-based width expansion is limited to the available screen area.'
Assert-Contains $progressPanel 'Math\.Floor\(workingArea\.Width \* MAX_DIALOG_WORK_AREA_RATIO\)' `
    'The expanded dialog width is based on the active monitor work area.'
Assert-Contains $progressPanel 'm_pathLabel\.MinimumSize\s*=\s*new Size\(0,\s*m_pathLabel\.Height\)' `
    'The path row must enforce only its height, never a path-derived minimum width.'
Assert-Contains $progressPanel 'm_pathLabel\.Visible\s*=\s*false' `
    'The path row must collapse when there is no active path.'
Assert-Contains $progressPanel 'SetColumnSpan\(m_pathLabel,\s*3\)' `
    'The path row must use the full width beneath the counters and progress bar.'
Assert-Contains $progressPanel 'MeasureCounterWidth\(' `
    'Counter widths must follow their currently displayed digit count and localized labels.'
Assert-Contains $progressPanel 'GetPreferredSize\(Size proposedSize\)' `
    'Progress panel preferred size must match its measured rows instead of Panel default height.'
Assert-Contains $progressPanel 'if\s*\(preferredSizeChanged\)\s*RequestContainingDialogLayout\(\)' `
    'The containing dialog must reflow when the optional path row appears or disappears.'
Assert-Contains $progressPanel 'm_pathToolTip\.Dispose\(\)' `
    'The progress panel must release its ToolTip component.'
Assert-NotContains $progressPanel '2147483647|int\.MaxValue' `
    'Progress counters must not reserve the maximum integer width when current counts are small.'
Write-Output 'PASS labelled progress counters and complete tooltip-backed path keep a stable width.'

$columnWidths = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultColumnWidthPersistence.cs'
Assert-NotContains $columnWidths 'GetTransformTextMinimumWidth|水平翻轉\+270°|Horizontal flip \+ 270°' `
    'Transform-column minimum width must not be based on the longest possible row value.'
Assert-Contains $columnWidths 'TextRenderer\.MeasureText\(\s*header' `
    'Column minimums must be measured from the localized header text.'
Assert-Contains $columnWidths 'column\.MinimumWidth\s*=\s*minimumWidth' `
    'The measured header width must remain the lower bound for a column.'
Assert-Contains $columnWidths 'COMPACT_HEADER_EXTRA_WIDTH\s*=\s*18' `
    'Difference, image type, blockiness, blurring and file-size headings use a smaller trailing allowance.'
Assert-Contains $columnWidths 'DEFAULT_HEADER_EXTRA_WIDTH\s*=\s*28' `
    'Other headings retain their original 28-pixel allowance.'
Assert-Contains $columnWidths 'GetHeaderExtraWidth\(column\.Index\)' `
    'The narrower allowance is selected per result-column identity.'
Assert-Contains $columnWidths 'column\.DefaultCellStyle\.Alignment\s*=\s*DataGridViewContentAlignment\.MiddleRight' `
    'Image filename extensions are right-aligned in their cells.'
Assert-Contains $columnWidths 'column\.HeaderCell\.Style\.Alignment\s*=\s*DataGridViewContentAlignment\.MiddleRight' `
    'The image-type header is right-aligned with the extension values.'
Assert-Contains $columnWidths 'm_resultsOptions\.AutoFitColumnHeaders\s*&&\s*!m_resizingColumn' `
    'Programmatic generic-width resets are reduced back to the compact auto-fit width.'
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

& (Join-Path $PSScriptRoot 'ui_path_and_progress_layout_contract.ps1')
if (-not $?) {
    throw 'Path and progress layout source-contract tests failed.'
}
# The Native Runtime workflow already invokes transform_display_contract.ps1,
# which calls this progress/column contract. Keep the themed status-strip
# visibility regression in that existing CI path instead of leaving it orphaned.
& (Join-Path $PSScriptRoot 'ui_status_strip_visibility_contract.ps1')
if (-not $?) {
    throw 'Status strip visibility and theme contract tests failed.'
}

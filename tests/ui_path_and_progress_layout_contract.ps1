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

$progressPanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Assert-Contains $progressPanel 'InitFactory\.Layout\.Create\(3,\s*2\)' `
    'The progress panel uses a three-column counter/bar row and a separate path row.'
Assert-Contains $progressPanel 'RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\);\s*m_tableLayoutPanel\.RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\)' `
    'Both progress and path rows measure to their actual content height.'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*100F\)' `
    'The progress bar receives the remaining horizontal space.'
Assert-Contains $progressPanel 'Controls\.Add\(m_pathLabel,\s*0,\s*1\)' `
    'The current path is placed below the counters and progress bar.'
Assert-Contains $progressPanel 'SetColumnSpan\(m_pathLabel,\s*3\)' `
    'The path row spans the full progress-panel width without reserving its own column.'
Assert-Contains $progressPanel 'm_pathLabel\.AutoEllipsis\s*=\s*true' `
    'Long paths are shortened visually instead of widening the dialog.'
Assert-Contains $progressPanel 'm_pathLabel\.MinimumSize\s*=\s*new Size\(0,\s*m_pathRowHeight\)' `
    'The path row enforces height only and cannot force a larger dialog width.'
Assert-Contains $progressPanel 'int minimumWidth\s*=\s*counterWidth\s*\*\s*2\s*\+\s*minimumProgressWidth\s*\+\s*margins' `
    'The progress dialog minimum width is calculated without the current path.'
Assert-NotContains $progressPanel 'minimumWidth\s*=.*m_pathColumnWidth|minimumWidth\s*=.*pathWidth' `
    'The full or shortened path must never control the progress dialog minimum width.'
Assert-Contains $progressPanel 'TextRenderer\.MeasureText\(display,\s*m_pathLabel\.Font' `
    'Path shortening uses the active font metrics.'
Assert-Contains $progressPanel 'int\s+pathWidth\s*=\s*m_pathColumnWidth\s*;' `
    'Path text width is measured from the actual second-row client width.'
Assert-Contains $progressPanel 'm_pathLabel\.Margin\.Horizontal' `
    'Path text measurement subtracts the path label margins exactly once.'
Assert-Contains $progressPanel 'pathWidth\s*-\s*pathMargins\s*-\s*m_pathLabel\.Padding\.Horizontal' `
    'Path text measurement separately accounts for its outer margin and inner padding.'
Assert-Contains $progressPanel 'SizeFromClientSize\(clientContentSize\)' `
    'The panel minimum size includes its border and client-area padding.'
Assert-Contains $progressPanel 'GetPreferredSize\(Size proposedSize\)' `
    'The progress panel reports its measured outer size to AutoSize parents.'
Assert-Contains $progressPanel 'm_pathToolTip\.SetToolTip\(m_pathLabel,\s*m_fullPath\)' `
    'The exact unshortened path remains available through the tooltip.'
Assert-Contains $progressPanel 'OnDpiChangedAfterParent' `
    'Progress and path row heights are recalculated after DPI changes.'
Assert-Contains $progressPanel 'if\s*\(minimumSizeChanged\)\s*RequestContainingDialogLayout\(\)' `
    'The containing dialog is refitted when the path row appears or disappears.'

$progressLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressDialogLayout.cs'
Assert-Contains $progressLayout 'root\.Dock\s*=\s*DockStyle\.None' `
    'The progress root is detached from the form client-size feedback loop.'
Assert-Contains $progressLayout 'childLayout\.AutoSize' `
    'Only content-sized nested tables are normalized.'
Assert-Contains $progressLayout 'column\.SizeType\s*==\s*SizeType\.Percent' `
    'Percentage spacer columns are converted before measuring an AutoSize button row.'
Assert-Contains $progressLayout 'row\.SizeType\s*==\s*SizeType\.Percent' `
    'Percentage rows are converted before measuring an AutoSize button row.'
Assert-Contains $progressLayout 'layout\.GetPreferredSize\(Size\.Empty\)' `
    'The dialog is sized from the preferred size of its actual content.'
Assert-Contains $progressLayout 'Math\.Min\(requestedHeight,\s*maxClientHeight\)' `
    'The measured dialog remains constrained to the active monitor work area.'

$pathsForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CorePathsForm.cs'
Assert-Contains $pathsForm 'pathButtonsTableLayoutPanel\.AutoSize\s*=\s*true' `
    'The path action row measures its buttons instead of retaining the default table height.'
Assert-Contains $pathsForm 'pathButtonsTableLayoutPanel\.Dock\s*=\s*DockStyle\.None' `
    'The path action table is not stretched to fill the AutoSize row.'
Assert-Contains $pathsForm 'mainButtonsTableLayoutPanel\.AutoSize\s*=\s*true' `
    'The bottom OK/Cancel table measures its actual buttons.'
Assert-Contains $pathsForm 'mainButtonsTableLayoutPanel\.Dock\s*=\s*DockStyle\.None' `
    'The bottom button table does not contribute the factory default height.'
Assert-Contains $pathsForm 'mainButtonsTableLayoutPanel\.Anchor\s*=\s*AnchorStyles\.Top\s*\|\s*AnchorStyles\.Right' `
    'The bottom buttons stay right-aligned after the table is content-sized.'
Assert-Contains $pathsForm 'm_searchCheckedList\.HorizontalScrollbar\s*=\s*true' `
    'The search path list retains horizontal scrolling.'
Assert-Contains $pathsForm 'DragDrop\s*\+=\s*new DragEventHandler\(OnDragDrop\)' `
    'Path drag-and-drop remains wired after the layout-only change.'
Assert-Contains $pathsForm 'Clipboard\.ContainsFileDropList\(\)' `
    'Path paste from the file-drop clipboard remains supported.'

Write-Output 'ALL PATH AND PROGRESS LAYOUT SOURCE CONTRACTS PASSED'
Write-Output 'NOTE: These checks validate source contracts, not rendered WinForms geometry at runtime.'

# The shared visual system, toolbar density and splitter sizing are exercised
# from this existing path/progress contract so the runtime workflow covers them.
& (Join-Path $PSScriptRoot 'ui_design_system_contract.ps1')
if (-not $?) {
    throw 'Shared WinForms UI design system contract tests failed.'
}

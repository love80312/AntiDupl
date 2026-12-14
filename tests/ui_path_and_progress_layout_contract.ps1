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

$progressPanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Assert-Contains $progressPanel 'TextRenderer\.MeasureText\(\s*m_pathLabel\.Text' `
    'Progress path width is measured from the actual displayed text.'
Assert-Contains $progressPanel 'Math\.Max\(preferredPathWidth,\s*measuredTextWidth\s*\+\s*ScaleForDpi\(8\)\)' `
    'The path width does not rely on Label.PreferredSize alone.'
Assert-Contains $progressPanel 'm_pathLabel\.Size\s*=\s*new Size\(m_pathColumnWidth,\s*m_rowHeight\)' `
    'The path label receives the measured width and row height while its table row follows the counter labels.'
Assert-Contains $progressPanel 'SizeFromClientSize\(clientContentSize\)' `
    'The panel minimum size accounts for its border and client-area padding.'
Assert-Contains $progressPanel 'GetPreferredSize\(Size proposedSize\)' `
    'The progress panel reports the measured outer size to AutoSize parents.'
Assert-Contains $progressPanel 'm_pathToolTip\.SetToolTip\(m_pathLabel,\s*m_fullPath\)' `
    'The exact unshortened path remains available through its tooltip.'

$progressLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressDialogLayout.cs'
Assert-Contains $progressLayout 'layout\.Dock\s*=\s*DockStyle\.None' `
    'The progress root is detached from the form client-size feedback loop.'
Assert-Contains $progressLayout 'childLayout\.Dock\s*=\s*DockStyle\.None' `
    'Nested AutoSize button tables are not left docked to Fill.'
Assert-Contains $progressLayout 'childLayout\.Anchor\s*=\s*AnchorStyles\.None' `
    'Nested button tables remain centered at their measured size.'
Assert-Contains $progressLayout 'layout\.GetPreferredSize\(Size\.Empty\)' `
    'The dialog is sized from its content preferred size.'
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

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
    'The progress panel keeps counters and progress on the first row and the path on a separate row.'
Assert-Contains $progressPanel 'm_totalPrefix\s*=\s*strings\.MainStatusStrip_TotalLabel_Text' `
    'The total counter uses the active localized total label.'
Assert-Contains $progressPanel 'm_processedPrefix\s*=\s*"已處理： "' `
    'The processed counter has an explicit Traditional Chinese meaning.'
Assert-Contains $progressPanel 'm_totalLabel\.Text\s*=\s*m_totalPrefix\s*\+' `
    'The total number is displayed with its explanatory label.'
Assert-Contains $progressPanel 'm_processedLabel\.Text\s*=\s*m_processedPrefix\s*\+' `
    'The processed number is displayed with its explanatory label.'
Assert-Contains $progressPanel 'm_pathLabel\s*=\s*new Label\(\)' `
    'The path is rendered by a simple label rather than a framed text box.'
Assert-Contains $progressPanel 'm_pathLabel\.AutoSize\s*=\s*false' `
    'The path label fills the measured row without adding a border.'
Assert-Contains $progressPanel 'm_pathLabel\.AutoEllipsis\s*=\s*true' `
    'A path that exceeds the monitor width remains on one line and is visibly ellipsized.'
Assert-Contains $progressPanel 'm_pathLabel\.BorderStyle\s*=\s*BorderStyle\.None' `
    'The path label has no bottom or surrounding border line.'
Assert-Contains $progressPanel 'm_pathLabel\.TextAlign\s*=\s*ContentAlignment\.MiddleLeft' `
    'The path is aligned to the left and vertically centered.'
Assert-NotContains $progressPanel 'm_pathTextBox|ScrollBars\.Horizontal|HorizontalScrollBarHeight' `
    'The path row has no horizontal scrollbar or multiline text-box edge.'
Assert-Contains $progressPanel 'MeasurePathTextWidth\(string fullPath, Font font\)' `
    'The dialog width is based on the measured full path text.'
Assert-Contains $progressPanel 'GetMaximumContentWidth\(' `
    'The path can expand the dialog without exceeding the monitor work area.'
Assert-Contains $progressPanel 'Math\.Floor\(workingArea\.Width \* MAX_DIALOG_WORK_AREA_RATIO\)' `
    'The expansion limit is measured from the screen containing the owner form.'
Assert-Contains $progressPanel 'MAX_DIALOG_WORK_AREA_RATIO = 0\.88' `
    'Path-driven dialog growth remains capped at 88 percent of the work area.'
Assert-NotContains $progressPanel 'WrapPathToLines|CountLines\(' `
    'Manual path wrapping is removed to prevent accidental double-line display.'
Assert-Contains $progressPanel 'm_pathToolTip\.SetToolTip\(m_pathLabel, m_fullPath\)' `
    'The exact original path remains available through the tooltip.'
Assert-Contains $progressPanel 'm_observedPathTextWidth = Math\.Max\(m_observedPathTextWidth, measuredPathWidth\)' `
    'The dialog only expands to longer paths and does not bounce between file names.'
Assert-Contains $progressPanel 'm_pathLabel\.Text = display' `
    'The complete path is shown without deleting or abbreviating characters.'
Assert-NotContains $progressPanel 'fileName\s*=\s*fileName\.Substring\(1\)' `
    'The old filename-truncation loop is removed.'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*100F\)' `
    'The progress bar receives the remaining horizontal width.'
Assert-Contains $progressPanel 'm_complexProgressBar\.MinimumSize\s*=\s*new Size\(minimumProgressWidth, ScaleForDpi\(12\)\)' `
    'The progress bar retains a DPI-scaled minimum size.'
Assert-Contains $progressPanel 'OnDpiChangedAfterParent' `
    'Progress and path measurements are recalculated after DPI changes.'
Assert-Contains $progressPanel 'InvokeRequired' `
    'Progress updates are marshalled to the UI thread when required.'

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

$optionsLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.Layout.cs'
Assert-Contains $optionsLayout 'NormalizeBottomButtonRow\(\)' `
    'The options dialog normalizes its bottom button row before display.'
Assert-Contains $optionsLayout 'new RowStyle\(SizeType\.Percent, 100F\)' `
    'The options page receives the flexible vertical space.'
Assert-Contains $optionsLayout 'new RowStyle\(SizeType\.AutoSize\)' `
    'The options button row measures only its actual content height.'
Assert-Contains $optionsLayout 'buttons\.Dock\s*=\s*DockStyle\.None' `
    'The bottom button table is not stretched to fill the footer row.'
Assert-Contains $optionsLayout 'buttons\.Anchor\s*=\s*AnchorStyles\.Top\s*\|\s*AnchorStyles\.Right' `
    'The options buttons remain right-aligned.'
Assert-Contains $optionsLayout 'buttons\.Controls\.Clear\(\)' `
    'The old percentage spacer is removed before rebuilding the footer.'
Assert-NotContains $optionsLayout 'new RowStyle\(SizeType\.Percent, 11F\)' `
    'The old fixed eleven-percent footer band is removed.'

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

Write-Output 'ALL PATH, PROGRESS AND OPTIONS FOOTER SOURCE CONTRACTS PASSED'
Write-Output 'NOTE: These checks validate source contracts, not rendered WinForms geometry at runtime.'

& (Join-Path $PSScriptRoot 'ui_design_system_contract.ps1')
if (-not $?) {
    throw 'Shared WinForms UI design system contract tests failed.'
}

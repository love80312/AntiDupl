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
Write-Output 'PASS options page keeps algorithm descriptions width-constrained and scrollable.'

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

Write-Output 'ALL WINFORMS UI LAYOUT CONTRACT TESTS PASSED'
Write-Output 'NOTE: This is a source-layout contract test; it does not replace interactive screenshot testing at real Windows DPI settings.'

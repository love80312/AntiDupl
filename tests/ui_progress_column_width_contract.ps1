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

$searchForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs'
Assert-NotContains $searchForm 'new\s+Size\(\s*860\s*,' `
    'Search progress must not retain the former fixed 860-pixel initial width.'
Assert-Contains $searchForm 'ClientSize\s*=\s*new\s+Size\(1,\s*1\)' `
    'Search progress must begin from a neutral size before content measurement.'
Assert-Contains $searchForm 'ProgressDialogLayout\.FitToWorkingArea\(' `
    'Search progress must use the same measured layout helper as operation progress.'
Assert-Contains $searchForm 'm_mainForm\s*\);' `
    'Search progress must use the main form as its monitor and centering reference.'
Assert-Contains $searchForm 'RowStyle\(SizeType\.AutoSize\)' `
    'Search progress action buttons must remain in an AutoSize row.'
Write-Output 'PASS search progress no longer inherits an oversized fixed width and uses shared measured sizing.'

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

$resultRows = Read-RepositoryText 'src/AntiDupl.NET.WinForms/ResultRowSetter.cs'
Assert-Contains $resultRows 'transformCell\.ToolTipText\s*=\s*GetTransformToolTip' `
    'The full transformation explanation must remain available through the existing tooltip.'
Write-Output 'PASS transform column can shrink to its header while retaining its full tooltip explanation.'

Write-Output 'ALL PROGRESS DIALOG AND RESULT COLUMN WIDTH CONTRACTS PASSED'
Write-Output 'NOTE: This is a source-contract test; it does not replace interactive WinForms DPI and resize tests.'

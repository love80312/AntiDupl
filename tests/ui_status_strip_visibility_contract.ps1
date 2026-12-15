$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$sourcePath = Join-Path $repositoryRoot 'src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'

if (-not (Test-Path -LiteralPath $sourcePath -PathType Leaf)) {
    throw 'Required source file was not found: src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'
}

$source = Get-Content -LiteralPath $sourcePath -Raw

function Assert-SourceContains([string]$pattern, [string]$message) {
    if (-not [regex]::IsMatch($source, $pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)) {
        throw $message
    }
}

function Assert-SourceNotContains([string]$pattern, [string]$message) {
    if ([regex]::IsMatch($source, $pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)) {
        throw $message
    }
}

Assert-SourceContains 'Dock\s*=\s*DockStyle\.Bottom' `
    'MainStatusStrip must explicitly remain docked to the bottom of the main form.'
Assert-SourceContains 'AutoSize\s*=\s*true' `
    'MainStatusStrip must measure its height from the current DPI/font metrics.'
Assert-SourceContains 'CanOverflow\s*=\s*false' `
    'MainStatusStrip must not move the three counters into an overflow menu.'
Assert-SourceNotContains 'CanOverflow\s*=\s*true' `
    'MainStatusStrip must not re-enable the overflow menu.'
Assert-SourceContains 'label\.AutoSize\s*=\s*true' `
    'Each status label must size itself to its localized text.'
Assert-SourceContains 'ShowItemToolTips\s*=\s*true' `
    'Full label text must remain available through tooltips.'
Assert-SourceContains 'Items\.Add\(m_totalLabel\);\s*Items\.Add\(m_currentLabel\);\s*Items\.Add\(m_selectedLabel\);' `
    'The status strip must retain all three counters in total/current/selected order.'
Assert-SourceContains 'OnStatusStripVisibleChange\s*\+=' `
    'The status strip visibility preference must remain connected.'

Write-Output 'PASS all three auto-sized status counters remain on the bottom status strip without an overflow menu.'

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

Require-Source $resultRowSetter 'Path.GetPathRoot(normalized)' 'Short directory labels retain the drive or UNC root.'
Require-Source $resultRowSetter 'parts.Length - 2' 'Short directory labels retain the final two parent folders.'
Require-Source $resultRowSetter 'root + "...\\" + tail' 'Short directory labels abbreviate the middle of the path.'
Require-Source $resultRowSetter 'GetTransformToolTip(result.transform' 'The transform column supplies direction-aware tooltip text.'
Require-Source $resultRowSetter '第 1 張圖片旋轉 90°' 'Traditional Chinese tooltip identifies the first image and its rotation.'
Require-Source $resultRowSetter '不會修改原始圖片' 'Transform tooltip states that original files are not modified.'
Require-Source $resultRowSetter 'FileDirectory].ToolTipText = result.first.path' 'The first file-directory cell retains the complete path in its tooltip.'
Require-Source $resultRowSetter 'SecondFileDirectory].ToolTipText = result.second.path' 'The second file-directory cell retains the complete path in its tooltip.'
Require-Source $doubleCell 'm_toolTipTextOverride' 'Paired directory cells support an explicit full-path tooltip.'
Require-Source $doubleCell 'ToolTipText = m_toolTipTextOverride' 'Paired directory cells show the full-path tooltip even when short text fits.'

$orientationIndex = $resultStorage.IndexOf('pResult->OrientByPath();', [System.StringComparison]::Ordinal)
$deduplicationIndex = $resultStorage.IndexOf('m_pDuplResultFilter->AlreadyHas(pResult)', [System.StringComparison]::Ordinal)
if ($orientationIndex -lt 0 -or $deduplicationIndex -lt 0 -or $orientationIndex -ge $deduplicationIndex) {
    throw 'Source contract failed: pair orientation must be canonicalized before duplicate-result filtering.'
}
Write-Host 'PASS Pair direction is canonicalized before transform de-duplication.'

Write-Host 'ALL TRANSFORM DISPLAY CONTRACT TESTS PASSED'

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$configPath = Join-Path $root 'src/AntiDupl/adConfig.h'
$streamPath = Join-Path $root 'src/AntiDupl/adFileStream.cpp'

foreach ($path in @($configPath, $streamPath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required cache source file is missing: $path"
    }
}

$config = Get-Content -LiteralPath $configPath -Raw
$stream = Get-Content -LiteralPath $streamPath -Raw

if ($config -notmatch '(?m)^\s*const\s+TUInt32\s+FILE_VERSION\s*=\s*10\s*;') {
    throw 'Cache format version must be 10 after refreshing quality metrics and format-integrity checks.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*>\s*7\)\s*Load\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)') {
    throw 'Version 8 and later cache loading must read the alpha thumbnail after the color thumbnail.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*>\s*8\)\s*Load\s*\(\s*pixelData\.hasTransparency\s*\)\s*;\s*else\s*pixelData\.hasTransparency\s*=\s*false\s*;') {
    throw 'Version 9 cache loading must read the transparency flag after the alpha thumbnail and default it for older records.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*<\s*10\s*\)\s*\{[^}]{0,800}imageData\.data->filled\s*=\s*false\s*;[^}]{0,400}imageData\.defect\s*=\s*AD_DEFECT_UNDEFINE\s*;') {
    throw 'Version 9 and earlier cached records must be re-decoded and their defect checks rerun.'
}
if ($stream -notmatch '(?s)Save\s*\(\s*pixelData\.color\s*,\s*COLOR_DATA_SIZE\s*\)\s*;\s*Save\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)\s*;\s*Save\s*\(\s*pixelData\.hasTransparency\s*\)') {
    throw 'New cache records must persist color, alpha, and transparency-presence data in matching order.'
}

Write-Host 'PASS cache version contract: FILE_VERSION=10'
Write-Host 'PASS cache read contract: alpha thumbnail is read for version 8+'
Write-Host 'PASS cache read contract: transparency-presence flag is read for version 9+'
Write-Host 'PASS cache migration contract: version 9 and earlier force image re-decode and defect recheck'
Write-Host 'PASS cache write contract: color, alpha, and transparency-presence data are persisted'
Write-Host 'NOTE: These are source-contract checks; they do not replace binary cache fixture tests.'

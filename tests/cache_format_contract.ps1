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

if ($config -notmatch '(?m)^\s*const\s+TUInt32\s+FILE_VERSION\s*=\s*8\s*;') {
    throw 'Cache format version must remain 8 while alpha thumbnails are part of the record layout.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*>\s*7\)\s*Load\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)') {
    throw 'Version 8 cache loading must read the alpha thumbnail after the color thumbnail.'
}
if ($stream -notmatch '(?s)else\s+if\s*\(m_version\s*<\s*8\)\s*\{[^}]{0,600}imageData\.data->filled\s*=\s*false\s*;') {
    throw 'Version 7 and earlier cached pixel data must be marked unfilled so images are decoded again.'
}
if ($stream -notmatch '(?s)Save\s*\(\s*pixelData\.color\s*,\s*COLOR_DATA_SIZE\s*\)\s*;\s*Save\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)') {
    throw 'New cache records must persist color and alpha thumbnails in matching order.'
}

Write-Host 'PASS cache version contract: FILE_VERSION=8'
Write-Host 'PASS cache read contract: alpha thumbnail is read for version 8+'
Write-Host 'PASS cache migration contract: version 7 and earlier force image re-decode'
Write-Host 'PASS cache write contract: color and alpha thumbnails are persisted'
Write-Host 'NOTE: These are source-contract checks; they do not replace a binary v7 cache fixture test.'

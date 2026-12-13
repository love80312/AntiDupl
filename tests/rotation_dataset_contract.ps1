param(
    [Parameter(Mandatory = $true)]
    [string] $RepositoryRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$datasetRoot = Join-Path $RepositoryRoot 'AntiDupl_Rotation_Test_Dataset'
$manifestPath = Join-Path $datasetRoot 'manifest.csv'
$checksumPath = Join-Path $datasetRoot 'SHA256SUMS.txt'

foreach ($requiredPath in @($datasetRoot, $manifestPath, $checksumPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Rotation dataset contract input is missing: $requiredPath"
    }
}

$rows = @(Import-Csv -LiteralPath $manifestPath -Encoding utf8)
if ($rows.Count -ne 58) {
    throw "Expected 58 manifest records (including references), got $($rows.Count)."
}

$variants = @($rows | Where-Object { $_.'檔名' -ne '00_reference.png' })
if ($variants.Count -ne 50) {
    throw "Expected 50 dataset variants, got $($variants.Count)."
}

$groups = @($rows | Select-Object -ExpandProperty '測試資料夾' -Unique)
if ($groups.Count -ne 8) {
    throw "Expected eight dataset groups, got $($groups.Count)."
}

$duplicatePaths = @($rows | ForEach-Object { "$($_.'測試資料夾')/$($_.'檔名')" } |
    Group-Object | Where-Object { $_.Count -gt 1 })
if ($duplicatePaths.Count -gt 0) {
    throw "The manifest contains duplicate relative paths: $($duplicatePaths.Name -join ', ')"
}

foreach ($group in $groups) {
    $references = @($rows | Where-Object {
        $_.'測試資料夾' -eq $group -and $_.'檔名' -eq '00_reference.png'
    })
    if ($references.Count -ne 1) {
        throw "Dataset group '$group' must contain exactly one 00_reference.png record."
    }
}

$exifRows = @($variants | Where-Object { $_.'測試資料夾' -eq '07_exif_orientation_metadata' })
if ($exifRows.Count -ne 4) {
    throw "Expected four EXIF Orientation test images, got $($exifRows.Count)."
}
foreach ($row in $exifRows) {
    if ($row.'預期順時針角度_度' -ne '0') {
        throw "EXIF-only JPEG '$($row.'檔名')' must expect 0 pixel rotation for the current AntiDupl decoder path."
    }
}

$webpRows = @($variants | Where-Object { [System.IO.Path]::GetExtension($_.'檔名') -ieq '.webp' })
if ($webpRows.Count -lt 1) {
    throw 'The manifest no longer contains a WebP test case.'
}

$manifestRelativePaths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
foreach ($row in $rows) {
    $relativePath = "$($row.'測試資料夾')/$($row.'檔名')"
    [void]$manifestRelativePaths.Add($relativePath)
    $filePath = Join-Path $datasetRoot ($relativePath.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "Manifest image does not exist: $filePath"
    }
}

$hashEntries = [System.Collections.Generic.Dictionary[string, string]]::new([System.StringComparer]::OrdinalIgnoreCase)
$checksumLines = Get-Content -LiteralPath $checksumPath -Encoding utf8
foreach ($line in $checksumLines) {
    if ([string]::IsNullOrWhiteSpace($line)) {
        continue
    }
    if ($line -notmatch '^([0-9a-fA-F]{64})\s{2}(.+)$') {
        throw "Invalid SHA256SUMS entry: $line"
    }
    $expectedHash = $Matches[1].ToLowerInvariant()
    $relativePath = $Matches[2].Trim().Replace('\', '/')
    if ($hashEntries.ContainsKey($relativePath)) {
        throw "Duplicate SHA256SUMS path: $relativePath"
    }
    $hashEntries.Add($relativePath, $expectedHash)

    $filePath = Join-Path $datasetRoot ($relativePath.Replace('/', [System.IO.Path]::DirectorySeparatorChar))
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "SHA256SUMS references a missing file: $relativePath"
    }
    $actualHash = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -cne $expectedHash) {
        throw "SHA256 mismatch for '$relativePath': expected $expectedHash, got $actualHash"
    }
}

if ($hashEntries.Count -ne 63) {
    throw "Expected 63 SHA256 entries (58 images plus five dataset support files), got $($hashEntries.Count)."
}
foreach ($relativePath in $manifestRelativePaths) {
    if (-not $hashEntries.ContainsKey($relativePath)) {
        throw "Manifest image is not covered by SHA256SUMS: $relativePath"
    }
}

foreach ($supportFile in @('README.md', 'manifest.csv', 'preview_contact_sheet.jpg', 'source_original.png', 'source_original.webp')) {
    if (-not $hashEntries.ContainsKey($supportFile)) {
        throw "SHA256SUMS does not include required dataset support file '$supportFile'."
    }
}
if ($hashEntries.ContainsKey('README_繁體中文.txt')) {
    throw 'SHA256SUMS contains the obsolete README_繁體中文.txt entry; the repository uses README.md.'
}

Write-Host "PASS rotation dataset contract: $($rows.Count) manifest rows, $($variants.Count) variants, $($groups.Count) groups, $($hashEntries.Count) SHA256 entries."
Write-Host "PASS every manifest image exists and matches its SHA256 checksum."
Write-Host 'PASS WebP coverage and EXIF-only expected pixel orientation are consistent.'

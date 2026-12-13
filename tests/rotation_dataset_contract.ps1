param(
    [Parameter(Mandatory = $true)]
    [string] $RepositoryRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRootPath = [System.IO.Path]::GetFullPath($RepositoryRoot)
$datasetRoot = Join-Path $repositoryRootPath 'AntiDupl_Rotation_Test_Dataset'
$manifestPath = Join-Path $datasetRoot 'manifest.csv'
$checksumPath = Join-Path $datasetRoot 'SHA256SUMS.txt'

foreach ($requiredPath in @($datasetRoot, $manifestPath, $checksumPath)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Rotation dataset contract input is missing: $requiredPath"
    }
}

function Get-RelativeFilePath {
    param(
        [Parameter(Mandatory = $true)] [string] $Root,
        [Parameter(Mandatory = $true)] [string] $RelativePath
    )

    $normalizedRelativePath = $RelativePath.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
    if ([System.IO.Path]::IsPathRooted($normalizedRelativePath) -or
        $normalizedRelativePath -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Unsafe relative path in rotation dataset contract: $RelativePath"
    }

    $fullPath = [System.IO.Path]::GetFullPath((Join-Path $Root $normalizedRelativePath))
    $trimChars = [char[]]@([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)
    $rootPrefix = [System.IO.Path]::GetFullPath($Root).TrimEnd($trimChars) + [System.IO.Path]::DirectorySeparatorChar

    if (-not $fullPath.StartsWith($rootPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Rotation dataset path escapes its root: $RelativePath"
    }

    return $fullPath
}

function Get-CanonicalManifestSha256 {
    param([Parameter(Mandatory = $true)] [string] $Path)

    # Git may check out text files with CRLF on Windows. Hash the manifest after
    # normalizing CRLF and lone CR line endings to LF; preserve every other byte,
    # including the UTF-8 BOM. This makes the hash stable across platforms.
    $sourceBytes = [System.IO.File]::ReadAllBytes($Path)
    $canonicalBytes = [System.Collections.Generic.List[byte]]::new($sourceBytes.Length)

    for ($index = 0; $index -lt $sourceBytes.Length; $index++) {
        if ($sourceBytes[$index] -eq 13) {
            $canonicalBytes.Add([byte]10)
            if (($index + 1) -lt $sourceBytes.Length -and $sourceBytes[$index + 1] -eq 10) {
                $index++
            }
            continue
        }
        $canonicalBytes.Add($sourceBytes[$index])
    }

    $shaAlgorithm = [System.Security.Cryptography.SHA256]::Create()
    try {
        $digest = $shaAlgorithm.ComputeHash($canonicalBytes.ToArray())
    }
    finally {
        $shaAlgorithm.Dispose()
    }

    return ([System.BitConverter]::ToString($digest)).Replace('-', '').ToLowerInvariant()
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

# The manifest images, two real-image fixtures used by the native orientation
# regression, and manifest.csv are the complete automated test-input set.
# Documentation, previews, original-source copies and the checksum file itself
# are intentionally excluded: changing documentation must never break CI.
$expectedHashPaths = [System.Collections.Generic.HashSet[string]]::new(
    [System.StringComparer]::OrdinalIgnoreCase)

foreach ($row in $rows) {
    $relativePath = "$($row.'測試資料夾')/$($row.'檔名')"
    [void]$expectedHashPaths.Add($relativePath)
}

$realImageFixtures = @(
    'real_image_fixtures/186_194.png',
    'real_image_fixtures/k568agotp14087_0179.jpg'
)
foreach ($relativePath in $realImageFixtures) {
    [void]$expectedHashPaths.Add($relativePath)
}
[void]$expectedHashPaths.Add('manifest.csv')

foreach ($relativePath in $expectedHashPaths) {
    $filePath = Get-RelativeFilePath -Root $datasetRoot -RelativePath $relativePath
    if (-not (Test-Path -LiteralPath $filePath -PathType Leaf)) {
        throw "Required rotation test input is missing: $relativePath"
    }
}

$hashEntries = [System.Collections.Generic.Dictionary[string, string]]::new(
    [System.StringComparer]::OrdinalIgnoreCase)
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
    if (-not $expectedHashPaths.Contains($relativePath)) {
        throw "SHA256SUMS contains a non-test or unexpected file: $relativePath"
    }

    $hashEntries.Add($relativePath, $expectedHash)
}

if ($hashEntries.Count -ne $expectedHashPaths.Count) {
    throw "Expected exactly $($expectedHashPaths.Count) SHA256 entries (58 manifest images, two real-image fixtures and manifest.csv), got $($hashEntries.Count)."
}

foreach ($relativePath in $expectedHashPaths) {
    if (-not $hashEntries.ContainsKey($relativePath)) {
        throw "SHA256SUMS does not cover required test input: $relativePath"
    }

    $filePath = Get-RelativeFilePath -Root $datasetRoot -RelativePath $relativePath
    if ($relativePath -ieq 'manifest.csv') {
        $actualHash = Get-CanonicalManifestSha256 -Path $filePath
    }
    else {
        $actualHash = (Get-FileHash -LiteralPath $filePath -Algorithm SHA256).Hash.ToLowerInvariant()
    }

    if ($actualHash -cne $hashEntries[$relativePath]) {
        throw "SHA256 mismatch for '$relativePath': expected $($hashEntries[$relativePath]), got $actualHash"
    }
}

Write-Host "PASS rotation dataset contract: $($rows.Count) manifest records, $($variants.Count) variants, $($groups.Count) groups."
Write-Host "PASS test-input SHA256 contract: $($hashEntries.Count) entries (58 dataset images, two real-image fixtures and manifest.csv)."
Write-Host 'PASS manifest line-ending normalization makes the CSV checksum stable on Windows and Linux.'
Write-Host 'PASS documentation, preview images, source copies and SHA256SUMS.txt are excluded from hashing.'
Write-Host 'PASS WebP coverage and EXIF-only expected pixel orientation are consistent.'

param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$PythonExecutable = "python"
)

$ErrorActionPreference = 'Stop'
$datasetRoot = Join-Path $RepositoryRoot 'AntiDupl_Image_Quality_Test_Dataset'
$generator = Join-Path $RepositoryRoot 'tests\image_quality_dataset\generate_image_quality_dataset.py'

if (-not (Test-Path -LiteralPath $generator -PathType Leaf)) {
    throw "Image-quality dataset generator was not found: $generator"
}

Write-Host "Generating deterministic image-quality fixtures with: $PythonExecutable"
& $PythonExecutable $generator --output $datasetRoot --clean
if ($LASTEXITCODE -ne 0) {
    throw "Image-quality dataset generation failed with exit code $LASTEXITCODE."
}

$manifestPath = Join-Path $datasetRoot 'manifest.csv'
$checksumPath = Join-Path $datasetRoot 'SHA256SUMS.txt'
$fixturesRoot = Join-Path $datasetRoot 'fixtures'
foreach ($requiredPath in @($manifestPath, $checksumPath, $fixturesRoot)) {
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Generated dataset output is missing: $requiredPath"
    }
}

$rows = @(Import-Csv -LiteralPath $manifestPath)
if ($rows.Count -lt 40) {
    throw "Expected at least 40 generated image-quality fixtures; got $($rows.Count)."
}

$duplicateIds = @($rows | Group-Object case_id | Where-Object Count -ne 1)
if ($duplicateIds.Count -ne 0) {
    throw "Image-quality manifest contains duplicate case IDs: $($duplicateIds.Name -join ', ')"
}
$duplicateFiles = @($rows | Group-Object filename | Where-Object Count -ne 1)
if ($duplicateFiles.Count -ne 0) {
    throw "Image-quality manifest contains duplicate fixture paths: $($duplicateFiles.Name -join ', ')"
}

foreach ($row in $rows) {
    if ([string]::IsNullOrWhiteSpace($row.case_id) -or [string]::IsNullOrWhiteSpace($row.filename)) {
        throw 'Image-quality manifest contains an empty case ID or filename.'
    }
    if ([System.IO.Path]::IsPathRooted($row.filename) -or $row.filename -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Unsafe fixture path in manifest: $($row.filename)"
    }
    $fixturePath = Join-Path $datasetRoot ($row.filename -replace '/', '\\')
    if (-not (Test-Path -LiteralPath $fixturePath -PathType Leaf)) {
        throw "Manifest fixture does not exist: $($row.filename)"
    }
    if ($row.blur_truth -notin @('positive', 'negative', 'observe')) {
        throw "Invalid blur truth label in $($row.case_id): $($row.blur_truth)"
    }
    if ($row.blockiness_truth -notin @('positive', 'negative', 'observe')) {
        throw "Invalid blockiness truth label in $($row.case_id): $($row.blockiness_truth)"
    }
    if ($row.container_truth -notin @('valid', 'invalid', 'observe')) {
        throw "Invalid container truth label in $($row.case_id): $($row.container_truth)"
    }
}

foreach ($column in @('blur_truth', 'blockiness_truth')) {
    $values = @($rows | ForEach-Object { $_.$column })
    if ($values -notcontains 'positive' -or $values -notcontains 'negative') {
        throw "The dataset must contain both positive and negative labels for $column."
    }
}
foreach ($format in @('jpeg', 'png', 'webp')) {
    $formatRows = @($rows | Where-Object { $_.format -eq $format })
    $validFormatRows = @($formatRows | Where-Object { $_.container_truth -eq 'valid' })
    $invalidFormatRows = @($formatRows | Where-Object { $_.container_truth -eq 'invalid' })
    if ($formatRows.Count -eq 0 -or $validFormatRows.Count -eq 0 -or $invalidFormatRows.Count -eq 0) {
        throw "The dataset must contain valid and invalid container fixtures for $format."
    }
}

$checksumLines = @(Get-Content -LiteralPath $checksumPath)
if ($checksumLines.Count -ne ($rows.Count + 2)) {
    throw "Expected one checksum per fixture, source reference and manifest; got $($checksumLines.Count) entries for $($rows.Count) fixtures."
}
$checksummedPaths = @{}
foreach ($line in $checksumLines) {
    if ($line -notmatch '^([0-9a-f]{64})  (.+)$') {
        throw "Invalid SHA256SUMS.txt entry: $line"
    }
    $expectedHash = $Matches[1]
    $relativePath = $Matches[2]
    if ($checksummedPaths.ContainsKey($relativePath)) {
        throw "Duplicate checksum path: $relativePath"
    }
    $checksummedPaths[$relativePath] = $true
    $targetPath = Join-Path $datasetRoot ($relativePath -replace '/', '\\')
    if (-not (Test-Path -LiteralPath $targetPath -PathType Leaf)) {
        throw "Checksum target does not exist: $relativePath"
    }
    $actualHash = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $expectedHash) {
        throw "SHA256 mismatch for $relativePath. Expected $expectedHash, got $actualHash."
    }
}
if (-not $checksummedPaths.ContainsKey('manifest.csv')) {
    throw 'SHA256SUMS.txt does not include manifest.csv.'
}
if (-not $checksummedPaths.ContainsKey('source_reference.png')) {
    throw 'SHA256SUMS.txt does not include source_reference.png.'
}

Write-Host "PASS generated fixture count: $($rows.Count)"
Write-Host "PASS blur positive/negative controls"
Write-Host "PASS blockiness positive/negative controls"
Write-Host "PASS valid/invalid JPEG, PNG and WebP container fixtures"
Write-Host "PASS all $($checksumLines.Count) SHA-256 entries (fixtures, source reference and manifest)"
Write-Host 'IMAGE QUALITY DATASET CONTRACT PASSED'

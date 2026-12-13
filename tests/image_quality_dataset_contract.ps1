param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$PythonExecutable = "python"
)

$ErrorActionPreference = 'Stop'
$datasetRoot = Join-Path $RepositoryRoot 'AntiDupl_Image_Quality_Test_Dataset'
$generator = Join-Path $RepositoryRoot 'tests\image_quality_dataset\generate_image_quality_dataset.py'
$augmenter = Join-Path $RepositoryRoot 'tests\image_quality_dataset\augment_image_quality_dataset.py'

foreach ($scriptPath in @($generator, $augmenter)) {
    if (-not (Test-Path -LiteralPath $scriptPath -PathType Leaf)) {
        throw "Image-quality dataset script was not found: $scriptPath"
    }
}

Write-Host "Generating deterministic base image-quality fixtures with: $PythonExecutable"
& $PythonExecutable $generator --output $datasetRoot --clean
if ($LASTEXITCODE -ne 0) {
    throw "Base image-quality dataset generation failed with exit code $LASTEXITCODE."
}

Write-Host 'Adding repeatable variants from repository real-image fixtures'
& $PythonExecutable $augmenter --repository-root $RepositoryRoot --dataset-root $datasetRoot
if ($LASTEXITCODE -ne 0) {
    throw "Real-image quality dataset augmentation failed with exit code $LASTEXITCODE."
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
if ($rows.Count -lt 110) {
    throw "Expected at least 110 spatially distributed multi-source image-quality fixtures; got $($rows.Count)."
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
    if ([string]::IsNullOrWhiteSpace($row.content_damage_truth)) {
        throw "Empty content-damage label in $($row.case_id)."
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

$realSources = @($rows | Where-Object { $_.source -like 'AntiDupl_Rotation_Test_Dataset/real_image_fixtures/*' } |
    Select-Object -ExpandProperty source -Unique)
if ($realSources.Count -lt 2) {
    throw "Expected variants from both repository real-image sources; found $($realSources.Count)."
}
foreach ($prefix in @('real186', 'realjpg')) {
    $requiredSuffixes = @(
        'blur_gaussian_r3', 'blur_local_center_r5', 'negative_depth_of_field',
        'blur_local_tl_r5', 'blur_local_tm_r5', 'blur_local_tr_r5',
        'blur_local_ml_r5', 'blur_local_mr_r5',
        'blur_local_bl_r5', 'blur_local_bm_r5', 'blur_local_br_r5',
        'codec_jpg_q10', 'codec_webp_q10', 'block_boundary8_strong',
        'block_boundary16_stress', 'block_boundary8_vertical_only',
        'block_boundary8_horizontal_only',
        'content_dead_pixel_clusters', 'content_horizontal_stripes',
        'content_missing_patch', 'content_mosaic_patch', 'content_repeated_tile'
    )
    foreach ($requiredSuffix in $requiredSuffixes) {
        $caseId = "${prefix}_${requiredSuffix}"
        if (@($rows | Where-Object { $_.case_id -eq $caseId }).Count -ne 1) {
            throw "Required real-source variant is missing or duplicated: $caseId"
        }
    }
}

$codecOnlyCases = @($rows | Where-Object {
    $_.case_id -in @('block_jpeg_q10', 'block_jpeg_q5', 'block_webp_lossy_q10', 'block_webp_lossy_q5')
})
if ($codecOnlyCases.Count -ne 4 -or @($codecOnlyCases | Where-Object { $_.blockiness_truth -ne 'observe' }).Count -ne 0) {
    throw 'Low-quality JPEG/WebP encoding-only samples must remain observe, not blockiness positives.'
}

$localBlurCases = @($rows | Where-Object { $_.category -eq 'real_source_local_blur' })
if ($localBlurCases.Count -ne 16 -or @($localBlurCases | Where-Object { $_.blur_truth -ne 'positive' }).Count -ne 0) {
    throw "Expected 16 labelled off-centre local-blur cases; got $($localBlurCases.Count)."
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

$contentDamageCount = @($rows | Where-Object { $_.content_damage_truth -eq 'positive' }).Count
$contentDamageNegativeCount = @($rows | Where-Object { $_.content_damage_truth -eq 'negative' }).Count
if ($contentDamageCount -lt 10 -or $contentDamageNegativeCount -lt 5) {
    throw "Expected positive and clean-negative content-damage fixtures; positive=$contentDamageCount, negative=$contentDamageNegativeCount."
}

# Guard the local-blur supplement: keep the established whole-image score as
# the primary result and require a materially stronger central-region score
# before it can replace that result. Thresholds remain unchanged in options.
$blurDetectorPath = Join-Path $RepositoryRoot 'src\AntiDupl\adBlurringDetector.cpp'
if (-not (Test-Path -LiteralPath $blurDetectorPath -PathType Leaf)) {
    throw "Blur detector source was not found: $blurDetectorPath"
}
$blurDetectorSource = Get-Content -LiteralPath $blurDetectorPath -Raw
foreach ($requiredText in @(
    'const double wholeImageRadius = detectSingle(view);',
    'const TView center = view.Region(',
    'centerRadius > wholeImageRadius + 1.0',
    'centerRadius > wholeImageRadius * 1.5'
)) {
    if (-not $blurDetectorSource.Contains($requiredText)) {
        throw "Local-blur guard contract is missing: $requiredText"
    }
}

# Fourth-stage spatial scanning and multi-period blockiness are diagnostic-only.
# The production collector must not call either experimental helper.
$dataCollectorSource = Get-Content -LiteralPath (Join-Path $RepositoryRoot 'src\AntiDupl\adDataCollector.cpp') -Raw
$phaseMetricsPath = Join-Path $RepositoryRoot 'src\AntiDupl\adBlockinessMetrics.h'
$phaseMetricsSource = Get-Content -LiteralPath $phaseMetricsPath -Raw
foreach ($requiredText in @(
    'double TBlurringDetector::DetectSpatialCandidate(',
    'view.width < AD_BLURRING_DETECTOR_SIZE_MIN * 3',
    'view.height < AD_BLURRING_DETECTOR_SIZE_MIN * 3',
    'double medianRadius = scores[count / 2]',
    'double strongestLocalRadius = scores[count - 1]',
    'double TBlurringDetector::DetectSingle(const TView & candidate) const'
)) {
    if (-not $blurDetectorSource.Contains($requiredText)) {
        throw "Experimental spatial-blur candidate contract is missing: $requiredText"
    }
}
$productionDetectStart = $blurDetectorSource.IndexOf('double TBlurringDetector::Detect(const TView & view) const')
$experimentalDetectStart = $blurDetectorSource.IndexOf('double TBlurringDetector::DetectSpatialCandidate(')
if ($productionDetectStart -lt 0 -or $experimentalDetectStart -le $productionDetectStart) {
    throw 'Could not isolate the production and experimental blur detector methods.'
}
$productionDetectSource = $blurDetectorSource.Substring($productionDetectStart, $experimentalDetectStart - $productionDetectStart)
if ($productionDetectSource.Contains('DetectSpatialCandidate(')) {
    throw 'The normal blur detector must not invoke the experimental spatial scan.'
}
if ($dataCollectorSource.Contains('DetectSpatialCandidate(')) {
    throw 'Experimental spatial-blur scan must not be called by the production collector.'
}
if ($dataCollectorSource.Contains('ComputeAdjacentPhaseBlockinessScore(')) {
    throw 'Experimental adjacent-phase blockiness must not be called by the production collector.'
}
if (-not $phaseMetricsSource.Contains('ComputeAdjacentPhaseBlockinessScore(')) {
    throw 'Experimental adjacent-phase blockiness helper is missing.'
}
$diagnosticsHarnessPath = Join-Path $RepositoryRoot 'tests\native_image_quality_diagnostics.cpp'
if (-not (Test-Path -LiteralPath $diagnosticsHarnessPath -PathType Leaf)) {
    throw 'Experimental native image-quality diagnostics harness is missing.'
}
$diagnosticsHarnessSource = Get-Content -LiteralPath $diagnosticsHarnessPath -Raw
if (-not $blurDetectorSource.Contains('adLoadImageQualityDiagnosticsW') -or
    -not $diagnosticsHarnessSource.Contains('adLoadImageQualityDiagnosticsW') -or
    -not $diagnosticsHarnessSource.Contains('phase16_horizontal_boundary_score') -or
    -not $diagnosticsHarnessSource.Contains('VerifyAdjacentPhaseMetricArithmetic')) {
    throw 'Experimental native diagnostics export and harness are not connected.'
}
$workflowPath = Join-Path $RepositoryRoot '.github\workflows\A_ImageQualityTest.yml'
if (-not (Test-Path -LiteralPath $workflowPath -PathType Leaf)) {
    throw 'Image-quality workflow was not found.'
}
$workflowSource = Get-Content -LiteralPath $workflowPath -Raw
if (-not $workflowSource.Contains('native_image_quality_diagnostics.cpp') -or
    -not $workflowSource.Contains('experimental-image-quality-diagnostics.csv')) {
    throw 'Image-quality workflow does not compile and archive the experimental diagnostics report.'
}
Write-Host 'PASS spatial blur and multi-period blockiness remain diagnostic-only and isolated from normal search.'

Write-Host "PASS generated fixture count: $($rows.Count)"
Write-Host 'PASS local-blur positions cover all eight off-centre regions across both real sources'
Write-Host 'PASS codec-only JPEG/WebP q10/q5 cases remain observe'
Write-Host "PASS multi-source blur positives and negative controls ($($realSources.Count) real sources)"
Write-Host 'PASS codec stress cases retained as observe unless the fixture has controlled boundary truth'
Write-Host "PASS content-damage samples: positive=$contentDamageCount, clean negative=$contentDamageNegativeCount (not currently classified by AntiDupl)"
Write-Host 'PASS valid/invalid JPEG, PNG and WebP container fixtures'
Write-Host "PASS all $($checksumLines.Count) SHA-256 entries (fixtures, source reference and manifest)"
Write-Host 'IMAGE QUALITY DATASET CONTRACT PASSED'

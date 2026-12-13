$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-RepositoryText([string]$relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required quality source file was not found: $relativePath"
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

$collector = Read-RepositoryText 'src/AntiDupl/adDataCollector.cpp'
$imageData = Read-RepositoryText 'src/AntiDupl/adImageData.cpp'
$blockiness = Read-RepositoryText 'src/AntiDupl/adBlockinessMetrics.h'
$containerValidation = Read-RepositoryText 'src/AntiDupl/adImageContainerValidation.h'
$blur = Read-RepositoryText 'src/AntiDupl/adBlurringDetector.cpp'
$blurMetrics = Read-RepositoryText 'src/AntiDupl/adBlurHistogramMetrics.h'
$options = Read-RepositoryText 'src/AntiDupl/adOptions.cpp'
$webp = Read-RepositoryText 'src/AntiDupl/adWebp.cpp'
$jpeg = Read-RepositoryText 'src/AntiDupl/adTurboJpeg.cpp'

# Detection thresholds are deliberately unchanged. Improvements must come
# from safer measurements and file-integrity checks, not more warnings.
Assert-Contains $options 'TOption\(&defect\.blockinessThreshold,\s*TEXT\("DefectOptions"\),\s*TEXT\("BlockinessThreshold"\),\s*10\s*,\s*0\s*,\s*100\)' `
    'Blockiness default threshold changed; review accuracy fixtures before changing it.'
Assert-Contains $options 'TOption\(&defect\.blurringThreshold,\s*TEXT\("DefectOptions"\),\s*TEXT\("BlurringThreshold"\),\s*4\s*,\s*0\s*,\s*128\)' `
    'Blurring default threshold changed; review accuracy fixtures before changing it.'
Write-Output 'PASS defect thresholds remain unchanged (blockiness 10, blur 4).'

# Optional full-resolution quality metrics are evaluated only when enabled.
# The sentinel values of disabled metrics must not trigger repeated decoding.
Assert-Contains $imageData 'const bool checkBlockiness = options\.checkOnBlockiness == TRUE &&\s*\(options\.checkOnBlockinessOnlyNotJpeg != TRUE \|\| type != AD_IMAGE_JPEG\);' `
    'Blockiness metric demand must honor its enabled flag and the JPEG-only exclusion option.'
Assert-Contains $imageData 'const bool checkBlurring = options\.checkOnBlurring == TRUE;' `
    'Blur metric demand must honor the blur enabled flag.'
Assert-Contains $imageData 'const bool needQualityMetric =\s*\(checkBlockiness && blockiness < 0\) \|\|\s*\(checkBlurring && blurring < 0\);' `
    'Only enabled, missing quality metrics may request another pixel-data fill.'
Assert-Contains $imageData 'return pixelDataRequested && \(!data->filled \|\| needQualityMetric\) &&\s*type != AD_IMAGE_NONE;' `
    'Pixel-data filling must not be repeated for disabled -1 quality-metric sentinels.'
Assert-NotContains $imageData '!data->filled\s*\|\|\s*blockiness < 0\s*\|\|\s*blurring < 0' `
    'The old unconditional blockiness/blur sentinel check must not return.'
Assert-Contains $collector 'pImageData->type = static_cast<TImageType>\(image->Format\(\)\);[\s\S]*?const adDefectOptions & defectOptions = m_pOptions->defect;' `
    'Quality metric selection must use the decoded image format rather than the filename extension.'
Assert-Contains $collector 'if\s*\(defectOptions\.checkOnBlockiness == TRUE &&\s*\(defectOptions\.checkOnBlockinessOnlyNotJpeg != TRUE \|\| pImageData->type != AD_IMAGE_JPEG\)\)\s*\{\s*pImageData->blockiness = GetBlockiness\(gray\);\s*\}' `
    'Blockiness computation must be conditional and honor the actual decoded JPEG format.'
Assert-Contains $collector 'if\s*\(defectOptions\.checkOnBlurring == TRUE\)\s*\{\s*TBlurringDetector blurringDetector;\s*pImageData->blurring = blurringDetector\.Detect\(gray\);\s*\}' `
    'Blur detection must be conditional on its enabled flag.'
Assert-NotContains $collector 'pImageData->blockiness\s*=\s*GetBlockiness\(gray\);\s*TBlurringDetector' `
    'Blockiness and blur metrics must not be executed unconditionally in sequence.'
Write-Output 'PASS disabled quality metrics are skipped without changing thresholds or decoded-format handling.'

# Blockiness phase buckets must not overflow on large but supported images.
Assert-Contains $blockiness 'std::vector<std::uint64_t>\s+phaseSums\(phaseCount,\s*0\)' `
    'Blockiness phase accumulators must use 64-bit storage.'
Assert-Contains $collector 'return\s+std::min\(verticalBlockiness,\s*horizontalBlockiness\)' `
    'The conservative two-axis blockiness rule must remain until natural-texture negatives are calibrated.'
Assert-Contains $blockiness 'if\s*\(sums\.empty\(\)\s*\|\|\s*phaseCount\s*<\s*2\)' `
    'Blockiness phase aggregation must handle empty input safely.'
Write-Output 'PASS blockiness accumulation is overflow-safe without relaxing its two-axis criterion.'

# Flat/low-contrast images do not contain enough evidence to estimate blur.
Assert-Contains $blur 'detail::ComputeHistogramQuantile\(histogram,\s*HISTOGRAM_SIZE,\s*threshold\)' `
    'Blur quantile calculations must use the separately tested histogram helper.'
Assert-Contains $blurMetrics 'if\s*\(total\s*==\s*0\)\s*return\s*0\.0' `
    'Empty second-derivative histograms must return a neutral value.'
Assert-Contains $blurMetrics 'std::uint64_t\s+total' `
    'Blur histogram population totals must use 64-bit accumulation.'
Assert-Contains $blurMetrics 'HasSufficientBlurEvidence' `
    'Blur must explicitly reject images without sufficient dynamic-range evidence.'
Assert-Contains $blur 'HasSufficientBlurEvidence\(range,\s*AD_BLURRING_DETECTOR_RANGE_MIN\)' `
    'Low-dynamic-range images must not be assigned the maximum blur radius.'
Assert-Contains $blur 'std::isfinite\(radius\)' `
    'Blur radius must be guarded against NaN and infinity.'
Assert-NotContains $blur 'return\s+range\s*>=\s*AD_BLURRING_DETECTOR_RANGE_MIN\s*\?\s*radius\s*:\s*levels\.back\(\)\.scale' `
    'The old low-contrast maximum-blur fallback must be removed.'
Assert-Contains $blur 'AD_BLURRING_DETECTOR_RANGE_THRESOLD\s*=\s*64\.0' `
    'The established blur reference range must remain unchanged.'
Assert-Contains $blur 'AD_BLURRING_DETECTOR_RANGE_MIN\s*=\s*16\.0' `
    'The established blur minimum evidence range must remain unchanged.'
Write-Output 'PASS blur detection handles empty/flat histograms without lowering thresholds.'

# Container-aware validation prevents marker-like bytes in metadata from
# satisfying JPEG checks and adds CRC/chunk-boundary checks for PNG/WebP.
Assert-Contains $containerValidation 'ValidateJpegContainer\(' `
    'JPEG checking must parse marker segments rather than search raw FF D9 bytes.'
Assert-Contains $containerValidation 'JPEG_CONTAINER_MISSING_EOI' `
    'A valid JPEG stream missing EOI must retain its dedicated defect type.'
Assert-Contains $containerValidation 'ValidatePngContainer\(' `
    'PNG container validation is missing.'
Assert-Contains $containerValidation 'IsPngBitDepthValid\(' `
    'PNG bit-depth and colour-type combinations must be validated.'
Assert-Contains $containerValidation 'position\s*\+\s*12\s*==\s*size' `
    'PNG must not accept arbitrary bytes after the IEND chunk.'
Assert-Contains $containerValidation 'ComputePngCrc32\(' `
    'PNG chunk CRC validation is missing.'
Assert-Contains $containerValidation 'ValidateWebpContainer\(' `
    'WebP RIFF/chunk validation is missing.'
Assert-Contains $containerValidation 'riffEnd64\s*!=\s*static_cast<std::uint64_t>\(size\)' `
    'WebP file size must match the declared RIFF container boundary.'
Assert-Contains $containerValidation 'std::memcmp\(data,\s*"RIFF",\s*4\)' `
    'WebP validation must confirm the RIFF signature.'
Assert-Contains $containerValidation 'std::memcmp\(data\s*\+\s*8,\s*"WEBP",\s*4\)' `
    'WebP validation must confirm the WEBP form type.'
Assert-NotContains $collector 'pImageData->type\s*==\s*AD_IMAGE_JPEG\s*\|\|\s*pImageData->type\s*==\s*AD_IMAGE_JP2' `
    'JPEG marker validation must not be applied to JP2 files.'
Write-Output 'PASS JPEG/PNG/WebP container checks are format-specific.'

# Match the collector's accepted output bound before decoder allocations.
foreach ($source in @(@{ Name = 'WebP'; Text = $webp }, @{ Name = 'TurboJPEG'; Text = $jpeg })) {
    Assert-Contains $source.Text 'MAX_DECODE_IMAGE_PIXELS\s*=\s*64u\s*\*\s*1024u\s*\*\s*1024u' `
        "$($source.Name) decoder must enforce the 64-megapixel collector limit before allocation."
    Assert-Contains $source.Text 'MAX_DECODE_IMAGE_DIMENSION\s*=\s*32768u' `
        "$($source.Name) decoder must enforce the 32768-pixel dimension limit before allocation."
    Assert-Contains $source.Text 'MAX_DECODE_IMAGE_PIXELS\s*/\s*(height|imageHeight)' `
        "$($source.Name) decoder must use division-based pixel-count validation without multiplication overflow."
}
Write-Output 'PASS WebP/TurboJPEG enforce the same dimension and pixel limits before allocation.'

# Compile and execute the same header-only validators used by the native collector
# when the Actions MSVC environment is available. Other hosts can run this source
# contract while leaving native compilation explicitly untested.
if (-not [string]::IsNullOrWhiteSpace($env:ANTIDUPL_VCVARS) -and (Get-Command cmd.exe -ErrorAction SilentlyContinue)) {
    $tempDirectory = $env:RUNNER_TEMP
    if ([string]::IsNullOrWhiteSpace($tempDirectory)) {
        $tempDirectory = [System.IO.Path]::GetTempPath()
    }
    $commandFile = Join-Path $tempDirectory 'run-antidupl-image-quality-tests.cmd'
    $testExe = Join-Path $tempDirectory 'AntiDuplImageContainerValidation.exe'
    $includeDirectory = Join-Path $repositoryRoot 'src\AntiDupl'
    $testSource = Join-Path $repositoryRoot 'tests\native_image_container_validation.cpp'
    $commandLines = @(
        '@echo off',
        'call "%ANTIDUPL_VCVARS%" >nul',
        'if errorlevel 1 exit /b 1',
        ('cl.exe /nologo /std:c++17 /EHsc /W4 /WX /I "{0}" "{1}" /link /OUT:"{2}"' -f $includeDirectory, $testSource, $testExe),
        'if errorlevel 1 exit /b %errorlevel%',
        ('"{0}"' -f $testExe),
        'exit /b %errorlevel%'
    )
    Set-Content -LiteralPath $commandFile -Value $commandLines -Encoding ascii
    $nativeOutput = @(& cmd.exe /d /c $commandFile 2>&1)
    $nativeExitCode = $LASTEXITCODE
    $nativeOutput | ForEach-Object { Write-Output $_ }
    if ($nativeExitCode -ne 0) {
        throw "Native image-container and blockiness tests failed with exit code $nativeExitCode."
    }
}
else {
    Write-Output 'SKIP native C++ fixture execution: MSVC environment is unavailable in this host.'
}

Write-Output 'IMAGE QUALITY SOURCE CONTRACTS PASSED'
Write-Output 'NOTE: These are source contracts, not a replacement for Windows native image-fixture and visual-quality tests.'

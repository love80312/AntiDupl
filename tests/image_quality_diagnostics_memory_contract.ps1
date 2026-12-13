param(
    [string]$RepositoryRoot = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

function Read-Source([string]$RelativePath) {
    $path = Join-Path $RepositoryRoot $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required source file was not found: $RelativePath"
    }
    return [System.IO.File]::ReadAllText($path)
}

function Assert-Contains([string]$Text, [string]$Pattern, [string]$Message) {
    if ($Text -notmatch $Pattern) {
        throw $Message
    }
}

$collector = Read-Source 'src/AntiDupl/adDataCollector.cpp'
$collectorHeader = Read-Source 'src/AntiDupl/adDataCollector.h'
$detector = Read-Source 'src/AntiDupl/adBlurringDetector.cpp'

Assert-Contains $collectorHeader 'size_t\s+AcquireDiagnosticDecodeMemoryReservation\(TStatus\s*\*\s*status\)\s*;' `
    'The diagnostic decode reservation declaration is missing from adDataCollector.h.'
Assert-Contains $collectorHeader 'void\s+ReleaseDiagnosticDecodeMemoryReservation\(size_t\s+bytes\)\s*;' `
    'The diagnostic decode reservation release declaration is missing from adDataCollector.h.'

Assert-Contains $collector 'size_t\s+AcquireDiagnosticDecodeMemoryReservation\(TStatus\s*\*\s*status\)\s*\{\s*const size_t bytes\s*=\s*EstimateDecodeBytes\(NULL\)\s*;\s*return bytes != 0 && ReserveDecodeBytes\(bytes, status\) \? bytes : 0\s*;\s*\}' `
    'Diagnostic decoding must reserve the conservative unknown-dimensions estimate through the production reservation counter.'
Assert-Contains $collector 'void\s+ReleaseDiagnosticDecodeMemoryReservation\(size_t\s+bytes\)\s*\{\s*ReleaseDecodeBytes\(bytes\)\s*;\s*\}' `
    'Diagnostic decode reservation must release the same production reservation counter.'

Assert-Contains $detector 'extern "C" __declspec\(dllexport\) adError __cdecl adLoadImageQualityDiagnosticsW' `
    'The diagnostic API export name or C linkage has changed.'
Assert-Contains $detector '#include "adDataCollector\.h"' `
    'The diagnostic export must use the collector reservation interface.'

$reservationCall = $detector.IndexOf('ad::AcquireDiagnosticDecodeMemoryReservation(engine->Status());')
$imageLoad = $detector.IndexOf('TImage::Load(fileName, engine->Options())')
if ($reservationCall -lt 0 -or $imageLoad -lt 0 -or $reservationCall -ge $imageLoad) {
    throw 'The diagnostic decode reservation must be acquired before TImage::Load reads or decodes the file.'
}

Assert-Contains $detector 'ad::ReleaseDiagnosticDecodeMemoryReservation\(bytes\)' `
    'The diagnostic RAII guard must release the reservation on all normal return paths.'
Assert-Contains $detector 'source->width > maximumPixels / source->height' `
    'The post-decode 64-megapixel dimension guard must remain in place.'
Assert-Contains $detector 'source->height > maximumSourceBytes / sourceStride' `
    'The post-decode source-stride byte guard must remain in place.'

Write-Output 'PASS diagnostic export reserves the shared decode budget before image loading and releases it with RAII.'
Write-Output 'PASS post-decode image dimension and source-memory checks remain enabled.'

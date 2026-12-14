$ErrorActionPreference = 'Stop'

# GitHub Actions checkout is shallow by default. Fetch only enough history to
# compare the exact tested commit with its parent; no repository refs are changed.
$head = git rev-parse HEAD 2>$null
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($head)) {
    throw 'Unable to identify the exact checked-out commit for the native-core scope test.'
}

$parent = git rev-parse --verify HEAD^ 2>$null
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($parent)) {
    if ([string]::IsNullOrWhiteSpace($env:GITHUB_SHA)) {
        throw 'The checkout has no parent commit and GITHUB_SHA is unavailable.'
    }

    git fetch --no-tags --depth=2 origin $env:GITHUB_SHA 2>&1 | Out-Host
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to fetch the parent commit required for the native-core scope test.'
    }

    $parent = git rev-parse --verify HEAD^ 2>$null
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($parent)) {
        throw 'The exact tested commit still has no available parent after the shallow fetch.'
    }
}

$changedNativeFiles = @(git diff --name-only --no-renames $parent $head -- src/AntiDupl 2>$null)
if ($LASTEXITCODE -ne 0) {
    throw 'Unable to inspect the tested commit for changes under src/AntiDupl.'
}

if ($changedNativeFiles.Count -gt 0) {
    $details = $changedNativeFiles -join [Environment]::NewLine
    throw "The UI-only repair must not modify the native comparison core:`n$details"
}

Write-Output 'PASS the tested commit contains no changes under src/AntiDupl.'

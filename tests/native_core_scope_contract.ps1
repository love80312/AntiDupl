$ErrorActionPreference = 'Stop'

# This contract normally prevents UI-only maintenance commits from changing
# the native image-comparison implementation. TResultStorage::ApplyTo and
# TResultStorage::RenameCurrent are result-operation API glue, not matching
# algorithms. Permit only the three reviewed enum-bound checks in that file;
# any other native-source change remains blocked.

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

$changedNativeFiles = @(
    git diff --name-only --no-renames $parent $head -- src/AntiDupl 2>$null |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
)
if ($LASTEXITCODE -ne 0) {
    throw 'Unable to inspect the tested commit for changes under src/AntiDupl.'
}

$allowedNativeFile = 'src/AntiDupl/adResultStorage.cpp'
$unexpectedNativeFiles = @(
    $changedNativeFiles | Where-Object { $_ -cne $allowedNativeFile }
)

if ($unexpectedNativeFiles.Count -gt 0) {
    $details = $unexpectedNativeFiles -join [Environment]::NewLine
    throw "The tested commit modifies native files outside the reviewed result-API validation exception:`n$details"
}

if ($changedNativeFiles -contains $allowedNativeFile) {
    $before = (& git show "${parent}:$allowedNativeFile" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to read the parent version of $allowedNativeFile."
    }

    $after = (& git show "${head}:$allowedNativeFile" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to read the tested version of $allowedNativeFile."
    }

    $expected = $before
    $approvedReplacements = @(
        [pscustomobject]@{
            Before = 'if(localActionType < 0 && localActionType >= AD_LOCAL_ACTION_SIZE)'
            After  = 'if(localActionType < 0 || localActionType >= AD_LOCAL_ACTION_SIZE)'
        },
        [pscustomobject]@{
            Before = 'if(targetType < 0 && targetType >= AD_TARGET_SIZE)'
            After  = 'if(targetType < 0 || targetType >= AD_TARGET_SIZE)'
        },
        [pscustomobject]@{
            Before = 'if(renameCurrentType < 0 && renameCurrentType >= AD_RENAME_CURRENT_SIZE)'
            After  = 'if(renameCurrentType < 0 || renameCurrentType >= AD_RENAME_CURRENT_SIZE)'
        }
    )

    foreach ($replacement in $approvedReplacements) {
        $occurrences = [regex]::Matches(
            $expected,
            [regex]::Escape($replacement.Before)
        ).Count

        if ($occurrences -ne 1) {
            throw "The parent version of $allowedNativeFile does not contain exactly one expected enum guard: $($replacement.Before)"
        }

        $expected = $expected.Replace($replacement.Before, $replacement.After)
    }

    if ($expected -cne $after) {
        throw "The tested version of $allowedNativeFile contains changes beyond the three approved enum-bound checks."
    }

    Write-Output 'PASS adResultStorage.cpp contains only the three approved result-API enum-bound corrections.'
}

Write-Output 'PASS no other native comparison source files were changed.'

$ErrorActionPreference = 'Stop'

# This branch normally restricts native-source changes to narrowly reviewed
# API glue. Maintenance explicitly authorizes the image-cache persistence
# implementation and its private state declaration, and the result-history
# (undo/redo, recycle bin, image group) file-safety and memory fixes. No image
# comparison, candidate selection, transform, or scoring source may change.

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

$allowedNativeFiles = @(
    'src/AntiDupl/adResultStorage.cpp',
    'src/AntiDupl/adImageDataStorage.cpp',
    'src/AntiDupl/adImageDataStorage.h',
    # Result-history maintenance: file-operation safety and ownership fixes only.
    'src/AntiDupl/adUndoRedoEngine.cpp',
    'src/AntiDupl/adUndoRedoTypes.cpp',
    'src/AntiDupl/adUndoRedoTypes.h',
    'src/AntiDupl/adRecycleBin.cpp',
    'src/AntiDupl/adImageGroup.cpp'
)
$unexpectedNativeFiles = @(
    $changedNativeFiles | Where-Object { $_ -cnotin $allowedNativeFiles }
)
if ($unexpectedNativeFiles.Count -gt 0) {
    $details = $unexpectedNativeFiles -join [Environment]::NewLine
    throw "The tested commit modifies native source outside the reviewed result-API, image-cache and result-history files:`n$details"
}

# adResultStorage.cpp: the approved result-API enum-bound corrections are already
# in the parent. The only change still permitted is the results Save routine
# (atomic temporary-file write); everything outside it must stay identical.
$allowedResultFile = 'src/AntiDupl/adResultStorage.cpp'
if ($changedNativeFiles -contains $allowedResultFile) {
    $before = (& git show "${parent}:$allowedResultFile" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "Unable to read the parent version of $allowedResultFile." }
    $after = (& git show "${head}:$allowedResultFile" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "Unable to read the tested version of $allowedResultFile." }

    $before = $before.Replace("`r`n", "`n").Replace("`r", "`n")
    $after = $after.Replace("`r`n", "`n").Replace("`r", "`n")
    if ($before.Length -gt 0 -and $before[0] -eq [char]0xFEFF) { $before = $before.Substring(1) }
    if ($after.Length -gt 0 -and $after[0] -eq [char]0xFEFF) { $after = $after.Substring(1) }

    $saveRegion = '(?s)adError TResultStorage::Save\(const TChar\* fileName\) const.*?(?=bool TResultStorage::CanApply)'
    if ([regex]::Matches($before, $saveRegion).Count -ne 1 -or [regex]::Matches($after, $saveRegion).Count -ne 1) {
        throw "Expected exactly one TResultStorage::Save routine in $allowedResultFile."
    }
    $beforeRest = [regex]::Replace($before, $saveRegion, '')
    $afterRest = [regex]::Replace($after, $saveRegion, '')
    if ($beforeRest -cne $afterRest) {
        throw "The tested version of $allowedResultFile changes code outside TResultStorage::Save."
    }

    foreach ($guard in @(
        'if(localActionType < 0 || localActionType >= AD_LOCAL_ACTION_SIZE)',
        'if(targetType < 0 || targetType >= AD_TARGET_SIZE)',
        'if(renameCurrentType < 0 || renameCurrentType >= AD_RENAME_CURRENT_SIZE)'
    )) {
        if ($after.IndexOf($guard, [System.StringComparison]::Ordinal) -lt 0) {
            throw "The tested version of $allowedResultFile lost the approved enum-bound correction: $guard"
        }
    }

    $afterSave = [regex]::Match($after, $saveRegion).Value
    foreach ($required in @('tempName += TEXT(".tmp")', 'MoveFileEx(tempName.c_str(), fileName', 'DeleteFile(tempName.c_str())', 'completed = false')) {
        if ($afterSave.IndexOf($required, [System.StringComparison]::Ordinal) -lt 0) {
            throw "The results Save routine is missing the approved atomic-save logic: $required"
        }
    }
    Write-Output 'PASS adResultStorage.cpp changes only the results Save routine (atomic temporary-file save).'
}

# The only permitted header changes are the two private cache-state flags and the selected-index helper declaration.
$cacheHeader = 'src/AntiDupl/adImageDataStorage.h'
if ($changedNativeFiles -contains $cacheHeader) {
    $before = (& git show "${parent}:$cacheHeader" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "Unable to read the parent version of $cacheHeader." }
    $after = (& git show "${head}:$cacheHeader" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "Unable to read the tested version of $cacheHeader." }

    # PowerShell captures native git output as text, and Windows checkouts may
    # expose CRLF while other runners use LF. Compare canonical LF text so the
    # guard validates source changes rather than the runner's newline format.
    $before = $before.Replace("`r`n", "`n").Replace("`r", "`n")
    $after = $after.Replace("`r`n", "`n").Replace("`r", "`n")

    # One revision may carry a UTF-8 BOM while the parent revision does not.
    # Ignore only that optional leading marker; the remaining header is still
    # compared byte-for-byte after newline normalization.
    if ($before.Length -gt 0 -and $before[0] -eq [char]0xFEFF) {
        $before = $before.Substring(1)
    }
    if ($after.Length -gt 0 -and $after[0] -eq [char]0xFEFF) {
        $after = $after.Substring(1)
    }

    $pattern = '(?m)^([ \t]*bool[ \t]+m_needToSave[ \t]*;[ \t]*)$'
    if ([regex]::Matches($before, $pattern).Count -ne 1) {
        throw 'The parent cache header does not contain exactly one m_needToSave declaration.'
    }
    $expected = [regex]::Replace($before, $pattern, '$1' + "`n        // Rebuild only after both complete cache candidates fail validation.`n        bool m_rebuildDatabase;`n        // Records whether Load() recovered from backup. Saves must preserve it.`n        bool m_loadedBackup;", 1)
    $helperPattern = '(?m)^([ \t]*bool[ \t]+UpdateIndex\(TIndex & index\) const;[ \t]*)$'
    if ([regex]::Matches($expected, $helperPattern).Count -ne 1) {
        throw 'The expected cache header insertion point for LoadIndexForSave was not found.'
    }
    $expected = [regex]::Replace($expected, $helperPattern, '$1' + "`n        bool LoadIndexForSave(TIndex & index, const TChar *path, bool allLoad) const;", 1)

    # The fix7 header also removes one trailing space from this existing
    # license-comment line. Permit only this exact formatting-only cleanup.
    $licenseLineWithTrailingSpace = '* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER '
    $licenseLineWithoutTrailingSpace = '* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER'
    $licenseLineCount = @($expected -split "`n" | Where-Object { $_ -ceq $licenseLineWithTrailingSpace }).Count
    $cleanLicenseLineCount = @($after -split "`n" | Where-Object { $_ -ceq $licenseLineWithoutTrailingSpace }).Count
    if ($licenseLineCount -gt 1) {
        throw 'The parent cache header contains an unexpected number of matching license-comment lines.'
    }
    if ($licenseLineCount -eq 1 -and $cleanLicenseLineCount -eq 1) {
        $expected = $expected.Replace($licenseLineWithTrailingSpace, $licenseLineWithoutTrailingSpace)
    }

    if ($expected -cne $after) {
        throw 'adImageDataStorage.h contains changes beyond the two private cache-state fields and one selected-index helper declaration.'
    }
    Write-Output 'PASS adImageDataStorage.h contains only the approved private cache-state fields and selected-index helper declaration.'
}

if ($changedNativeFiles -contains 'src/AntiDupl/adImageDataStorage.cpp') {
    $cacheSource = (& git show "${head}:src/AntiDupl/adImageDataStorage.cpp" 2>$null | Out-String)
    if ($LASTEXITCODE -ne 0) { throw 'Unable to read the tested image-cache source.' }
    foreach ($requiredPattern in @(
        'tryLoadCandidate',
        'primaryError\s*=\s*tryLoadCandidate',
        'backupError\s*=\s*tryLoadCandidate',
        'LoadIndexForSave',
        'index\.swap\(backupIndex\)',
        'index\.swap\(primaryIndex\)',
        'm_loadedBackup',
        'm_rebuildDatabase\s*=\s*true',
        'reserveOtherGenerationKeys',
        'reserved\.type\s*=\s*TData::Old',
        'selected\.insert',
        'MoveFileEx\(indexTempFile',
        'MoveFileEx\(backupTempFile',
        'return AD_ERROR_CANT_WRITE_FILE'
    )) {
        if ($cacheSource -notmatch $requiredPattern) {
            throw "The authorized image-cache source is missing required recovery/persistence logic: $requiredPattern"
        }
    }
    Write-Output 'PASS adImageDataStorage.cpp contains transactional cache loading and staged index persistence.'
}

# The result-history files may only carry the approved safety/ownership logic.
# These checks keep the maintenance from silently turning into other changes.
$historyChecks = @(
    [pscustomobject]@{ File = 'src/AntiDupl/adUndoRedoEngine.cpp'; Patterns = @(
        'Never fall through into the mistake database',
        'rbegin\(\)',
        'Never overwrite',
        'deletedImages\.pop_back\(\)',
        'delete m_pStatisticsOfDeleting'
    ) },
    [pscustomobject]@{ File = 'src/AntiDupl/adUndoRedoTypes.h'; Patterns = @('~TUndoRedoChange\(\)') },
    [pscustomobject]@{ File = 'src/AntiDupl/adUndoRedoTypes.cpp'; Patterns = @('TUndoRedoChange::~TUndoRedoChange', 'orphaned') },
    [pscustomobject]@{ File = 'src/AntiDupl/adRecycleBin.cpp'; Patterns = @('ClearTemporaryFile\(\*it, permanent\) && result') },
    [pscustomobject]@{ File = 'src/AntiDupl/adImageGroup.cpp'; Patterns = @('delete pImageGroup') }
)
foreach ($check in $historyChecks) {
    if ($changedNativeFiles -contains $check.File) {
        $source = (& git show "${head}:$($check.File)" 2>$null | Out-String)
        if ($LASTEXITCODE -ne 0) { throw "Unable to read the tested source $($check.File)." }
        foreach ($requiredPattern in $check.Patterns) {
            if ($source -notmatch $requiredPattern) {
                throw "The authorized result-history source $($check.File) is missing required logic: $requiredPattern"
            }
        }
        Write-Output "PASS $($check.File) contains the approved result-history safety logic."
    }
}

Write-Output 'PASS no native image comparison, candidate-selection, transform, or scoring source files were changed.'

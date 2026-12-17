$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$required = @(
    'src/AntiDupl/adConfig.h',
    'src/AntiDupl/adFileStream.cpp',
    'src/AntiDupl/adImageDataStorage.cpp',
    'src/AntiDupl/adImageDataStorage.h',
    'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs',
    'src/AntiDupl.NET.WinForms/Strings.CacheWarnings.cs',
    'src/AntiDupl.NET.WinForms/StringsAdditional.cs',
    'tests/native_image_cache_regression.cpp',
    'data/resources/strings/Traditional Chinese.xml'
)
foreach ($relative in $required) {
    $path = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required cache source file is missing: $path"
    }
}

$config = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl/adConfig.h') -Raw
$stream = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl/adFileStream.cpp') -Raw
$storage = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl/adImageDataStorage.cpp') -Raw
$storageHeader = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl/adImageDataStorage.h') -Raw
$search = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs') -Raw
$stringsFields = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl.NET.WinForms/Strings.CacheWarnings.cs') -Raw
$english = Get-Content -LiteralPath (Join-Path $root 'src/AntiDupl.NET.WinForms/StringsAdditional.cs') -Raw
$traditionalPath = Join-Path $root 'data/resources/strings/Traditional Chinese.xml'
$traditional = New-Object System.Xml.XmlDocument
$traditional.Load($traditionalPath)

if ($config -notmatch '(?m)^\s*const\s+TUInt32\s+FILE_VERSION\s*=\s*10\s*;') {
    throw 'Cache format version must remain 10; this maintenance does not change the serialized record layout.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*>\s*7\)\s*Load\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)') {
    throw 'Version 8 and later cache loading must read the alpha thumbnail after the color thumbnail.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*>\s*8\)\s*Load\s*\(\s*pixelData\.hasTransparency\s*\)\s*;\s*else\s*pixelData\.hasTransparency\s*=\s*false\s*;') {
    throw 'Version 9 cache loading must read the transparency flag after the alpha thumbnail and default it for older records.'
}
if ($stream -notmatch '(?s)if\s*\(m_version\s*<\s*10\s*\)\s*\{[^}]{0,800}imageData\.data->filled\s*=\s*false\s*;[^}]{0,400}imageData\.defect\s*=\s*AD_DEFECT_UNDEFINE\s*;') {
    throw 'Version 9 and earlier cached records must be re-decoded and their defect checks rerun.'
}
if ($stream -notmatch '(?s)Save\s*\(\s*pixelData\.color\s*,\s*COLOR_DATA_SIZE\s*\)\s*;\s*Save\s*\(\s*pixelData\.alpha\s*,\s*COLOR_ALPHA_DATA_SIZE\s*\)\s*;\s*Save\s*\(\s*pixelData\.hasTransparency\s*\)') {
    throw 'New cache records must persist color, alpha, and transparency-presence data in matching order.'
}

# A newly created directory is not evidence that an index database exists.
if ($search -notmatch '(?s)HasImageDataBaseIndex\(databasePath\)\s*\)\s*\{\s*m_state\s*=\s*State\.LoadImages') {
    throw 'The UI must call the native cache loader only when index.adi or backup.adi exists.'
}
if ($search -notmatch '(?s)File\.Exists\(Path\.Combine\(databasePath,\s*"index\.adi"\)\).*File\.Exists\(Path\.Combine\(databasePath,\s*"backup\.adi"\)') {
    throw 'The cache-presence check must require an actual primary or backup index file.'
}
$cacheLoadCall = $search.IndexOf('if (!m_core.Load(CoreDll.FileType.ImageDataBase')
if ($cacheLoadCall -lt 0) {
    throw 'The native image-cache load call is missing.'
}
$cacheClearCall = $search.IndexOf('if (!m_core.Clear(CoreDll.FileType.ImageDataBase))', $cacheLoadCall)
$cacheLoadWarning = $search.IndexOf('SearchExecuterForm_ImageDatabaseLoadFailedWarning', $cacheLoadCall)
if ($cacheClearCall -lt $cacheLoadCall -or $cacheLoadWarning -lt $cacheClearCall) {
    throw 'A failed cache load must clear partial native records and report a localized non-fatal warning.'
}
if ($search -notmatch '(?s)Directory\.CreateDirectory\(databasePath\)[^;]*;\s*if\s*\(!m_core\.Save\(CoreDll\.FileType\.ImageDataBase') {
    throw 'The cache directory must be created only during the save phase.'
}
if ($search -notmatch 'SearchExecuterForm_ImageDatabaseSaveFailedWarning') {
    throw 'A cache save failure must be reported through a localized warning.'
}
if ($search -notmatch '(?s)Trace\.TraceWarning\s*\(.*?cacheSaveException\s*\).*?SearchExecuterForm_ImageDatabaseSaveFailedWarning') {
    throw 'A cache save exception must be recorded diagnostically while the user-facing warning remains localized.'
}
if ($search -match 'Load image database') {
    throw 'The hard-coded English cache-load operation label must be removed.'
}
if ($search -notmatch '(?s)okButton\.Text\s*=\s*strings\.OkButton_Text') {
    throw 'The cache notice must use AntiDupl language resources for the confirmation button.'
}

# Native load is transactional across the primary index and its backup.
if ($storage -notmatch '(?s)tryLoadCandidate\s*=\s*\[&\]\(const TChar \*fileName\).*?LoadIndex\(index, fileName, allLoad\).*?LoadData\(it->second, path, it->second.key\)') {
    throw 'Native cache loading must validate index and referenced data records together.'
}
if ($storage -notmatch '(?s)tryLoadCandidate\s*=\s*\[&\]\(const TChar \*fileName\).*?\{\s*ClearMemory\(\);\s*m_needToSave\s*=\s*false;') {
    throw 'Each cache candidate must begin from an empty in-memory state so a failed candidate cannot contaminate backup recovery.'
}
if ($storage -notmatch '(?s)primaryError\s*=\s*tryLoadCandidate\(indexFile\.c_str\(\)\).*?backupError\s*=\s*tryLoadCandidate\(backupFile\.c_str\(\)\)') {
    throw 'A bad primary index or referenced data file must cause a complete backup attempt.'
}
if ($storage -notmatch '(?s)ClearMemory\(\);\s*m_needToSave\s*=\s*true;\s*m_rebuildDatabase\s*=\s*true;') {
    throw 'When both cache candidates fail, partial records must be cleared and the next save marked for rebuild.'
}
if ($storage -notmatch '(?s)m_loadedBackup\s*=\s*true;.*?LoadIndexForSave') {
    throw 'The cache loader must retain backup provenance for the subsequent persistence step.'
}
if ($storage -notmatch '(?s)bool TImageDataStorage::LoadIndexForSave.*?if \(m_loadedBackup\).*?index\.swap\(backupIndex\).*?index\.swap\(primaryIndex\)') {
    throw 'Cache save preparation must continue from the fully validated index generation.'
}
if ($storage -notmatch '(?s)reserveOtherGenerationKeys.*?reserved\.type\s*=\s*TData::Old.*?selected\.insert') {
    throw 'Keys present only in the alternate index generation must be reserved until both new indexes are committed.'
}
if ($storageHeader -notmatch '(?m)^\s*bool\s+m_rebuildDatabase\s*;') {
    throw 'The native cache storage must retain its rebuild state until a complete save succeeds.'
}
if ($storageHeader -notmatch '(?m)^\s*bool\s+m_loadedBackup\s*;') {
    throw 'The native cache storage must retain the successfully loaded candidate source.'
}

# A data-file write must finish before a replacement index is committed.
$dataWrite = $storage.IndexOf('if (!SaveData(it->second, path))')
$indexWrite = $storage.IndexOf('TOutputFileStream outputFile(indexTempFile.c_str(), INDEX_CONTROL_BYTES)')
if ($dataWrite -lt 0 -or $indexWrite -lt 0 -or $dataWrite -ge $indexWrite) {
    throw 'New cache data files must be written before the temporary index file.'
}
if ($storage -notmatch '(?s)MoveFileEx\(indexTempFile\.c_str\(\), indexFile\.c_str\(\),\s*MOVEFILE_REPLACE_EXISTING\s*\|\s*MOVEFILE_WRITE_THROUGH\)') {
    throw 'The primary index must be atomically replaced only after all new data files are saved.'
}
if ($storage -notmatch '(?s)MoveFileEx\(backupTempFile\.c_str\(\), backupFile\.c_str\(\),\s*MOVEFILE_REPLACE_EXISTING\s*\|\s*MOVEFILE_WRITE_THROUGH\)') {
    throw 'The backup index must be staged and atomically replaced.'
}
if ($storage -notmatch '(?s)if\s*\(!SaveIndex\(index, path\)\)\s*return AD_ERROR_CANT_WRITE_FILE;') {
    throw 'An index or data-file write failure must be returned to the managed caller.'
}
if ($storage -notmatch '(?s)if\s*\(!::CopyFile\(indexFile\.c_str\(\), backupTempFile\.c_str\(\), FALSE\)\)\s*\{[^}]*return AD_ERROR_CANT_WRITE_FILE;') {
    throw 'A failed backup write must be reported and must not delete old data records.'
}
$clearDatabaseStart = $storage.IndexOf('adError TImageDataStorage::ClearDatabase(')
if ($clearDatabaseStart -lt 0) {
    throw 'The native cache cleanup implementation could not be located.'
}
$clearDatabaseEnd = $storage.IndexOf('void TImageDataStorage::CreateSorted', $clearDatabaseStart)
if ($clearDatabaseEnd -le $clearDatabaseStart) {
    throw 'The native cache cleanup implementation could not be isolated for validation.'
}
$clearDatabase = $storage.Substring($clearDatabaseStart, $clearDatabaseEnd - $clearDatabaseStart)
if ($clearDatabase -match 'DeleteFiles\s*\(') {
    throw 'Cache cleanup must not delete existing .adi files before replacement indexes are committed.'
}
if ($clearDatabase -notmatch '(?s)SaveIndex\(index, directory\).*?MoveFileEx\(backupTempFile') {
    throw 'Cache cleanup must commit both replacement indexes before deleting old data files.'
}
if ($storage -notmatch '(?s)TPath::EqualByPath\(first, data\.first\).*?TPath::EqualByPath\(last, data\.last\)') {
    throw 'A data file must match the first and last paths stored in its index record.'
}

$localizedNames = @(
    'SearchExecuterForm_ImageDatabaseLoadFailedWarning',
    'SearchExecuterForm_ImageDatabaseSaveFailedWarning',
    'SearchExecuterForm_ImageDatabaseClearFailed',
    'SearchExecuterForm_CoreOperationFailed'
)
foreach ($name in $localizedNames) {
    if ($stringsFields -notmatch [regex]::Escape("public string $name;")) {
        throw "The managed Strings class is missing field $name."
    }
    if ($english -notmatch [regex]::Escape("s.$name =")) {
        throw "The English default is missing value $name."
    }
    if ($null -eq $traditional.DocumentElement.SelectSingleNode("$name")) {
        throw "Traditional Chinese.xml is missing translation element $name."
    }
    if ([string]::IsNullOrWhiteSpace($traditional.DocumentElement.SelectSingleNode("$name").InnerText)) {
        throw "Traditional Chinese translation $name is empty."
    }
}

Write-Host 'PASS cache version contract: FILE_VERSION=10; serialized pixel record layout unchanged.'
Write-Host 'PASS first-run contract: an empty cache directory is not passed to the native loader.'
Write-Host 'PASS recovery contract: partial cache loads are cleared; backup-only data keys remain reserved until replacement commits.'
Write-Host 'PASS persistence contract: data files precede atomic primary/backup index replacement; alternate-generation keys remain protected; cache cleanup is transactional.'
Write-Host 'PASS localization contract: cache warnings, core-operation failures, and confirmation button use AntiDupl language resources.'

# The native-core scope guard is read-only. Run it in the GitHub checkout so
# this cache maintenance cannot silently expand into image-comparison code.
if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_WORKSPACE)) {
    $scopeScript = Join-Path $root 'tests/native_core_scope_contract.ps1'
    & $scopeScript
    if (-not $?) {
        throw 'Native-core source-scope validation failed.'
    }
}

# The regression workflow exports these values after downloading the portable
# build artifact and locating MSVC. Keep this integration test optional for
# developers who run the source-contract script outside that workflow.
if (-not [string]::IsNullOrWhiteSpace($env:ANTIDUPL_DLL_DIR) -and
    -not [string]::IsNullOrWhiteSpace($env:ANTIDUPL_VCVARS) -and
    -not [string]::IsNullOrWhiteSpace($env:RUNNER_TEMP)) {
    $commandFile = Join-Path $env:RUNNER_TEMP 'run-antidupl-cache-regression.cmd'
    $commandLines = @(
        '@echo off',
        'call "%ANTIDUPL_VCVARS%" >nul',
        'if errorlevel 1 exit /b 1',
        'cl.exe /nologo /std:c++17 /EHsc /O2 /W4 /WX /DUNICODE /D_UNICODE /I "%GITHUB_WORKSPACE%\src\AntiDupl" "%GITHUB_WORKSPACE%\tests\native_image_cache_regression.cpp" /link /OUT:"%RUNNER_TEMP%\AntiDuplImageCacheRegression.exe"',
        'if errorlevel 1 exit /b %errorlevel%',
        '"%RUNNER_TEMP%\AntiDuplImageCacheRegression.exe" "%ANTIDUPL_DLL_DIR%" "%RUNNER_TEMP%\antidupl-cache-regression-fixtures"',
        'exit /b %errorlevel%'
    )
    Set-Content -LiteralPath $commandFile -Value $commandLines -Encoding ascii
    $testOutput = @(& cmd.exe /d /c $commandFile 2>&1)
    $testExitCode = $LASTEXITCODE
    $testOutput | ForEach-Object { Write-Host $_ }
    if ($testExitCode -ne 0) {
        throw "Native image-cache regression tests failed with exit code $testExitCode."
    }
    Write-Host 'PASS native cache integration: first-run, backup recovery, refresh, index/data corruption rebuild, and backup-write retry.'
}
else {
    Write-Host 'SKIP native cache integration: the portable DLL/MSVC workflow environment is not available.'
}

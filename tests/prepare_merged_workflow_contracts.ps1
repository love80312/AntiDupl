param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('image-quality', 'ui-layout')]
    [string]$Contract
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Replace-ExactOnce([string]$relativePath, [string]$oldText, [string]$newText) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Workflow contract file was not found: $relativePath"
    }

    $encoding = [System.Text.UTF8Encoding]::new($true)
    $source = [System.IO.File]::ReadAllText($path)
    $count = 0
    $offset = 0
    while (($index = $source.IndexOf($oldText, $offset, [System.StringComparison]::Ordinal)) -ge 0) {
        $count++
        $offset = $index + $oldText.Length
    }
    if ($count -ne 1) {
        throw "Expected exactly one legacy workflow-contract reference in '$relativePath'; found $count. No contract file was changed."
    }

    $updated = $source.Replace($oldText, $newText)
    [System.IO.File]::WriteAllText($path, $updated, $encoding)
    Write-Host "Updated one merged-workflow reference in $relativePath."
}

switch ($Contract) {
    'image-quality' {
        Replace-ExactOnce `
            'tests/image_quality_dataset_contract.ps1' `
            '.github\workflows\A_ImageQualityTest.yml' `
            '.github\workflows\A_Regression.yml'
    }
    'ui-layout' {
        $path = 'tests/ui_layout_contract.ps1'
        Replace-ExactOnce $path `
            '$runtimeWorkflow = Read-RepositoryText ''.github/workflows/A_RuntimeTest.yml''' `
            '$runtimeWorkflow = Read-RepositoryText ''.github/workflows/A_Regression.yml'''
        Replace-ExactOnce $path `
            'Prepare the unified native regression log directory' `
            '建立原生回歸測試記錄目錄'
        Replace-ExactOnce $path `
            'Verify cache v10 serialization and v9 migration contracts' `
            '驗證快取 v10 序列化與 v9 遷移契約'
        Replace-ExactOnce $path `
            'Verify cache v9 serialization and v8 migration contracts' `
            '驗證快取 v9 序列化與 v8 遷移契約'
        Replace-ExactOnce $path `
            '$qualityWorkflow = Read-RepositoryText ''.github/workflows/A_ImageQualityTest.yml''' `
            '$qualityWorkflow = Read-RepositoryText ''.github/workflows/A_Regression.yml'''
    }
}

Write-Host "PASS merged workflow contract normalization completed: $Contract"

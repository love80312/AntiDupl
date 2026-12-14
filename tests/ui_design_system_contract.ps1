﻿$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-UiSource([string] $relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required UI source file is missing: $relativePath"
    }
    return [System.IO.File]::ReadAllText($path)
}

function Require-UiSource([string] $source, [string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) {
        throw "UI design contract failed: $description"
    }
    Write-Host "PASS $description"
}

function Forbid-UiSource([string] $source, [string] $pattern, [string] $description) {
    if ($source -match $pattern) {
        throw "UI design contract failed: $description"
    }
    Write-Host "PASS $description"
}

$theme = Read-UiSource 'src/AntiDupl.NET.WinForms/ThemeColors.cs'
Require-UiSource $theme 'LightWindow\s*=\s*Color\.FromArgb' 'The default light palette uses a defined neutral workspace background.'
Require-UiSource $theme 'LightSurface\s*=\s*Color\.FromArgb' 'Content surfaces use a separate light surface colour.'
Require-UiSource $theme 'LightInput\s*=\s*Color\.FromArgb' 'Input controls use a dedicated input surface.'
Require-UiSource $theme 'IsCustomRendererEnabled\s*\{\s*get\s*\{\s*return\s+true' 'All themes use the same lightweight application renderer.'
Require-UiSource $theme 'ApplyToControls\(form\)' 'The selected palette is applied consistently to each completed form.'
Require-UiSource $theme 'host\.Control\.BackColor\s*=\s*InputBackground' 'Embedded toolbar controls receive the active input palette.'
Require-UiSource $theme 'if\s*\(!\(toolStrip\.Renderer is ThemedToolStripRenderer\)\)' 'Applying the common palette preserves renderer state on an existing toolbar.'
Require-UiSource $theme 'grid\.AlternatingRowsDefaultCellStyle\.BackColor' 'The results grid uses alternating row surfaces for readability.'
Require-UiSource $theme 'FlatAppearance\.MouseOverBackColor' 'Buttons have an explicit, restrained hover state.'
Require-UiSource $theme 'HideUntilPainted\(form\)' 'Dark-mode first-paint protection remains in place.'
Require-UiSource $theme 'TextPartPlacer' 'Framed numeric inputs retain their native text-part positioning support.'

$renderer = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/ThemedToolStripRenderer.cs'
Require-UiSource $renderer 'ThemeColors\.IsCustomRendererEnabled' 'Menus and toolbars use the shared palette renderer.'
Require-UiSource $renderer 'ThemeColors\.ToolStripBackground' 'Toolstrip surfaces come from the common palette.'
Require-UiSource $renderer 'ThemeColors\.Selection' 'Toolstrip hover and selection states use the shared selection colour.'
Forbid-UiSource $renderer 'Application\.IsDarkModeEnabled\s*\|\|\s*ThemeColors\.IsEyeCareModeEnabled' 'The renderer must not bypass the modern light palette.'

$toolbar = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/MainToolStrip.cs'
Require-UiSource $toolbar 'HorizontalStackWithOverflow' 'The main toolbar moves excess actions into overflow rather than clipping them.'
Require-UiSource $toolbar 'ImageScalingSize\s*=\s*new Size\(ScaleForDpi\(20\)' 'Toolbar icon size follows the active DPI.'
Require-UiSource $toolbar 'ScaleForDpi\(28\)' 'Toolbar combo boxes use a readable DPI-scaled control height.'
Require-UiSource $toolbar 'OnDpiChangedAfterParent' 'Toolbar metrics are recalculated after a monitor DPI change.'
Require-UiSource $toolbar 'UpdateThresholdWidth' 'The threshold selector is sized from its displayed value text.'
Require-UiSource $toolbar 'DropDownWidth\s*=\s*width' 'The algorithm dropdown fits its translated item labels.'
Require-UiSource $toolbar 'Overflow\s*=\s*ToolStripItemOverflow\.AsNeeded' 'Toolbar commands remain available through the overflow menu.'
Forbid-UiSource $toolbar 'new\s+System\.Drawing\.Size\(60,\s*20\)|new\s+System\.Drawing\.Size\(92,\s*20\)' 'The former fixed 20-pixel combo dimensions are removed.'

$split = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/MainSplitContainer.cs'
Require-UiSource $split 'SplitterWidth\s*=\s*ScaleForDpi\(6\)' 'The main splitter has a larger DPI-aware grab target.'
Require-UiSource $split 'private void SetSplitterDistance\(' 'The splitter retains a single shared sizing path.'
Require-UiSource $split 'private void UpdatePanelMinimums\(' 'DPI-aware panel minimums are kept within the available client extent.'
Require-UiSource $split 'Math\.Min\(firstMinimum, available\)' 'Panel minimums cannot exceed the space left on a small display.'
Require-UiSource $split 'Math\.Max\(0,\s*extent\s*-\s*SplitterWidth\)' 'Splitter calculations are clamped against the available client extent.'
Require-UiSource $split 'splitterDistanceVerticalNormal' 'Normal vertical splitter position remains persisted.'
Require-UiSource $split 'splitterDistanceVerticalMaximized' 'Maximized vertical splitter position remains persisted.'
Require-UiSource $split 'splitterDistanceHorizontalNormal' 'Normal horizontal splitter position remains persisted.'
Require-UiSource $split 'splitterDistanceHorizontalMaximized' 'Maximized horizontal splitter position remains persisted.'

$status = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'
Require-UiSource $status 'HorizontalStackWithOverflow' 'Status fields overflow instead of shrinking into unreadable widths.'
Require-UiSource $status 'label\.AutoSize\s*=\s*true' 'Status fields size to their actual text.'
Require-UiSource $status 'label\.ToolTipText|UpdateFullTextToolTip' 'Complete status text remains available from a tooltip.'
Forbid-UiSource $status 'SizingGrip\s*=\s*true' 'The status bar does not reserve unnecessary resize-grip space.'

$progress = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Require-UiSource $progress 'InitFactory\.Layout\.Create\(3,\s*2\)' 'Progress counters and bar occupy the first row, with path on a second row.'
Require-UiSource $progress 'SetColumnSpan\(m_pathTextBox,\s*3\)' 'The path field spans the complete progress panel width.'
Require-UiSource $progress 'm_pathTextBox\.Multiline\s*=\s*true' 'The full path is displayed as multiple lines.'
Require-UiSource $progress 'm_pathTextBox\.ScrollBars\s*=\s*ScrollBars\.Vertical' 'Long paths remain accessible through scrolling rather than being cut off.'
Require-UiSource $progress 'm_pathToolTip\.SetToolTip\(m_pathTextBox,\s*m_fullPath\)' 'The exact complete path remains available through its tooltip.'
Require-UiSource $progress 'm_totalLabel\.Text\s*=\s*m_totalPrefix' 'The total counter has an explanatory label.'
Require-UiSource $progress 'm_processedLabel\.Text\s*=\s*m_processedPrefix' 'The processed counter has an explanatory label.'
Require-UiSource $progress 'private const int MINIMUM_PROGRESS_WIDTH = 200' 'The progress bar retains a useful minimum width.'

$settingsLayout = Read-UiSource 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.Layout.cs'
Require-UiSource $settingsLayout 'NormalizeBottomButtonRow\(\)' 'The options dialog normalizes the button footer before display.'
Require-UiSource $settingsLayout 'new RowStyle\(SizeType\.Percent, 100F\)' 'The options pages receive the available vertical space.'
Require-UiSource $settingsLayout 'new RowStyle\(SizeType\.AutoSize\)' 'The options footer row uses only the actual button height.'
Require-UiSource $settingsLayout 'buttons\.Dock\s*=\s*DockStyle\.None' 'The options button table does not fill the otherwise blank footer area.'
Require-UiSource $settingsLayout 'buttons\.Anchor\s*=\s*AnchorStyles\.Top\s*\|\s*AnchorStyles\.Right' 'The options buttons remain aligned at the lower-right.'
Forbid-UiSource $settingsLayout 'new RowStyle\(SizeType\.Percent, 11F\)' 'The former fixed footer-height allocation is removed.'

Write-Host 'ALL UI DESIGN SYSTEM CONTRACTS PASSED'

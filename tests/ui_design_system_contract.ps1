$ErrorActionPreference = 'Stop'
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
Require-UiSource $theme 'Themed\s*\{\s*get\s*\{\s*return\s+Dark\s*\|\|\s*EyeCare' 'Only dark and eye-care modes activate the custom renderer.'
Require-UiSource $theme 'IsCustomRendererEnabled\s*\{\s*get\s*\{\s*return\s+Themed' 'The custom renderer is disabled for the ordinary white theme.'
Require-UiSource $theme 'form\s*==\s*null\s*\|\|\s*form\.IsDisposed\s*\|\|\s*!Themed' 'The ordinary white theme is left to native Windows control styling.'
Require-UiSource $theme 'return\s+SystemColors\.Control;' 'Window, toolbar and content surfaces fall back to Windows system colours.'
Require-UiSource $theme 'return\s+SystemColors\.Window;' 'Input controls retain the native Windows input background.'
Require-UiSource $theme 'return\s+SystemColors\.Highlight;' 'Selection colours follow the active Windows theme in light mode.'
Require-UiSource $theme 'Color\.FromArgb\(0x1E, 0x4C, 0x8A\)' 'The results grid retains its original dedicated selection background.'
Require-UiSource $theme 'Color\.FromArgb\(0xF8, 0xF8, 0xF8\)' 'The results grid retains its original high-contrast selected-row text.'
Require-UiSource $theme 'return\s+Color\.DarkGray;' 'The original light-theme preview background is retained.'
Require-UiSource $theme 'return\s+Color\.LightGray;' 'The original light-theme separator colour is retained.'
Require-UiSource $theme 'return\s+Color\.Empty;' 'The original light-theme link colour remains native/default.'
Require-UiSource $theme 'return\s+Color\.Red;' 'The original light-theme diagnostic red is retained.'
Require-UiSource $theme 'if\s*\(Themed\)' 'Custom borders are restricted to dark and eye-care modes.'
Require-UiSource $theme 'else\s*\{\s*label\.BorderStyle\s*=\s*Border3DStyle\.SunkenOuter;\s*label\.BorderSides\s*=\s*ToolStripStatusLabelBorderSides\.All;' 'The light-theme status labels use their native recessed border and text display.'
Require-UiSource $theme 'if\s*\(Themed\)\s*\{\s*label\.BorderSides\s*=\s*ToolStripStatusLabelBorderSides\.None;[\s\S]*?label\.DisplayStyle\s*=\s*ToolStripItemDisplayStyle\.Text;' 'Themed status labels keep native text measurement while the custom renderer paints the text.'
Require-UiSource $theme 'ApplyToControls\(form\)' 'The selected dark or eye-care palette is applied consistently to each completed form.'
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
Forbid-UiSource $renderer 'Application\.IsDarkModeEnabled\s*\|\|\s*ThemeColors\.IsEyeCareModeEnabled' 'The renderer must use the shared dark/eye-care theme gate.'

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
Require-UiSource $status 'bool themed = ThemeColors\.IsCustomRendererEnabled' 'Status label layout distinguishes the native light theme from custom themes.'
Require-UiSource $status 'new Padding\(0, 2, 2, 0\)' 'Light-theme status labels retain the compact original spacing.'
Require-UiSource $status 'label\.Padding = themed \? new Padding\(7, 1, 7, 1\) : Padding\.Empty' 'Light-theme status labels do not lose width to custom-theme padding.'
Forbid-UiSource $status 'DisplayStyle\s*=\s*ToolStripItemDisplayStyle\.None' 'The main status labels must not hide native text rendering.'
Forbid-UiSource $status 'SizingGrip\s*=\s*true' 'The status bar does not reserve unnecessary resize-grip space.'

$progress = Read-UiSource 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Require-UiSource $progress 'InitFactory\.Layout\.Create\(3,\s*2\)' 'Progress counters and bar occupy the first row, with path on a second row.'
Require-UiSource $progress 'SetColumnSpan\(m_pathLabel,\s*3\)' 'The path label spans the complete progress panel width.'
Require-UiSource $progress 'm_pathLabel\.AutoSize\s*=\s*false' 'The path uses a fill-sized label rather than a text box.'
Require-UiSource $progress 'm_pathLabel\.AutoEllipsis\s*=\s*true' 'Long paths are visually ellipsized on one line instead of wrapping.'
Require-UiSource $progress 'm_pathLabel\.BorderStyle\s*=\s*BorderStyle\.None' 'The path label does not draw a bottom or surrounding border.'
Require-UiSource $progress 'm_pathLabel\.TextAlign\s*=\s*ContentAlignment\.MiddleLeft' 'The path label remains left-aligned and vertically centered.'
Require-UiSource $progress 'm_pathLabel\.Visible\s*=\s*false' 'The optional path row starts collapsed until a path is active.'
Require-UiSource $progress 'm_pathLabel\.Visible\s*=\s*hasPath' 'The path row is shown only while an active path exists.'
Require-UiSource $progress 'm_pathToolTip\.SetToolTip\(m_pathLabel,\s*m_fullPath\)' 'The exact complete path remains available through the tooltip.'
Forbid-UiSource $progress 'm_pathTextBox|ScrollBars\.Horizontal|HorizontalScrollBarHeight' 'The replaced text box and its horizontal scrollbar are absent.'
Require-UiSource $progress 'GetMaximumContentWidth\(' 'The progress dialog grows only up to the current monitor work-area limit.'
Require-UiSource $progress 'MAX_DIALOG_WORK_AREA_RATIO = 0\.88' 'Progress dialog width is capped below the monitor work-area width.'
Require-UiSource $progress 'Math\.Floor\(workingArea\.Width \* MAX_DIALOG_WORK_AREA_RATIO\)' 'Path-driven expansion uses the active monitor work-area width.'
Forbid-UiSource $progress 'WrapPathToLines|CountLines\(' 'No manual path wrapping remains to create double-line paths.'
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

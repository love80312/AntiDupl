$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-RepositoryText([string]$relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required UI source file was not found: $relativePath"
    }
    return Get-Content -LiteralPath $path -Raw
}

function New-ContractRegex([string]$pattern, [string]$message) {
    try {
        return [System.Text.RegularExpressions.Regex]::new(
            $pattern,
            [System.Text.RegularExpressions.RegexOptions]::IgnoreCase
        )
    }
    catch {
        throw "Invalid .NET regular expression in UI layout contract: $pattern. Context: $message. $($_.Exception.Message)"
    }
}

function Assert-Contains([string]$text, [string]$pattern, [string]$message) {
    $regex = New-ContractRegex $pattern $message
    if (-not $regex.IsMatch($text)) {
        throw $message
    }
}

function Assert-NotContains([string]$text, [string]$pattern, [string]$message) {
    $regex = New-ContractRegex $pattern $message
    if ($regex.IsMatch($text)) {
        throw $message
    }
}

# Compile every literal regex used by this file's source-contract assertions
# before running any assertion. This catches invalid .NET patterns up front,
# including patterns in later sections that would otherwise be skipped after
# the first failure.
function Test-ContractRegexPatterns {
    $tokens = $null
    $parseErrors = $null
    $scriptAst = [System.Management.Automation.Language.Parser]::ParseFile(
        $PSCommandPath,
        [ref]$tokens,
        [ref]$parseErrors
    )

    if ($parseErrors.Count -gt 0) {
        $details = @($parseErrors | ForEach-Object {
            "line $($_.Extent.StartLineNumber): $($_.Message)"
        })
        throw "PowerShell syntax errors in UI layout contract: $($details -join '; ')"
    }

    $contractCommands = @($scriptAst.FindAll({
        param($node)
        if ($node -isnot [System.Management.Automation.Language.CommandAst]) {
            return $false
        }
        $name = $node.GetCommandName()
        return $name -eq 'Assert-Contains' -or $name -eq 'Assert-NotContains'
    }, $true))

    foreach ($command in $contractCommands) {
        $elements = $command.CommandElements
        if ($elements.Count -lt 3 -or
            $elements[2] -isnot [System.Management.Automation.Language.StringConstantExpressionAst]) {
            throw "UI layout regex assertion at line $($command.Extent.StartLineNumber) must use a literal pattern."
        }

        $context = "$($command.GetCommandName()) at line $($command.Extent.StartLineNumber)"
        [void](New-ContractRegex $elements[2].Value $context)
    }

    Write-Output "PASS all $($contractCommands.Count) UI layout contract regex patterns compile as .NET regular expressions."
}

Test-ContractRegexPatterns

$mainToolStrip = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainToolStrip.cs'
$algorithmList = [regex]::Match(
    $mainToolStrip,
    '(?s)ALGORITHMS\s*=\s*\{(?<entries>.*?)\};'
)
if (-not $algorithmList.Success) {
    throw 'MainToolStrip does not declare the toolbar algorithm list.'
}

$expectedAlgorithms = @(
    'SquaredSum',
    'SSIM',
    'LocalColor',
    'BlockSSIM',
    'Hybrid'
)
foreach ($algorithm in $expectedAlgorithms) {
    if ($algorithmList.Groups['entries'].Value -notmatch "AlgorithmComparing\.$algorithm\b") {
        throw "MainToolStrip algorithm list is missing $algorithm."
    }
}

Assert-Contains $mainToolStrip 'AlgorithmDisplayName\(Strings strings, AlgorithmComparing algorithm\)' `
    'MainToolStrip must resolve every toolbar label from the localized algorithm resources.'
Assert-Contains $mainToolStrip 'CoreOptionsForm_AlgorithmComparingLabeledComboBox_BlockSSIM' `
    'MainToolStrip is missing the localized Block SSIM label.'
Assert-Contains $mainToolStrip 'CoreOptionsForm_AlgorithmComparingLabeledComboBox_Hybrid' `
    'MainToolStrip is missing the localized Hybrid label.'
Assert-Contains $mainToolStrip 'foreach\s*\(AlgorithmComparing algorithm in ALGORITHMS\)' `
    'MainToolStrip must populate the combo box from the complete algorithm list.'
Write-Output 'PASS toolbar exposes all five implemented algorithms and localized labels.'

# Legacy settings and malformed column layouts must be normalized before the
# WinForms controls receive their enum selections and DisplayIndex values.
$coreOptions = Read-RepositoryText 'src/AntiDupl.NET.WinForms/CoreOptions.cs'
Assert-Contains $coreOptions 'compareOptions\.algorithmComparing\s*==\s*AlgorithmComparing\.Dinov2' `
    'Legacy Dinov2 profile values must be identified during options normalization.'
Assert-Contains $coreOptions 'compareOptions\.algorithmComparing\s*=\s*AlgorithmComparing\.SSIM' `
    'The unsupported legacy Dinov2 value must migrate to the native SSIM fallback.'
$normalizationCalls = [regex]::Matches($coreOptions, 'NormalizeUnsupportedAlgorithm\(\);').Count
if ($normalizationCalls -lt 4) {
    throw 'Legacy algorithm normalization must run when options are cloned, read, set, and copied.'
}

$resultOptions = Read-RepositoryText 'src/AntiDupl.NET.WinForms/ResultsOptions.cs'
Assert-Contains $resultOptions 'columnOptionsVertical\s*=\s*NormalizeColumnOptions\(columnOptionsVertical,\s*defaults\.columnOptionsVertical\)' `
    'Vertical column arrays must be rebuilt and validated before grid creation.'
Assert-Contains $resultOptions 'columnOptionsHorizontal\s*=\s*NormalizeColumnOptions\(columnOptionsHorizontal,\s*defaults\.columnOptionsHorizontal\)' `
    'Horizontal column arrays must be rebuilt and validated before grid creation.'
Assert-Contains $resultOptions 'saved\s*==\s*null\s*\|\|\s*i\s*>=\s*saved\.Length' `
    'Column normalization must safely handle null and undersized settings arrays.'
Assert-Contains $resultOptions 'saved\[i\]\.width\s*<=\s*0' `
    'Uninitialized zero-width columns must be restored from defaults.'
Assert-Contains $resultOptions 'MINIMUM_COLUMN_WIDTH\s*=\s*32' `
    'Persisted widths must respect the grid minimum.'
Assert-Contains $resultOptions 'MAXIMUM_COLUMN_WIDTH\s*=\s*4096' `
    'Untrusted settings must not force unbounded column widths.'
Assert-Contains $resultOptions 'orderedIndices\.Sort\(' `
    'Saved column orders must be repaired deterministically while preserving their relative order.'
Assert-Contains $resultOptions 'missingIndices\.Sort\(' `
    'Newly added columns must be inserted in their canonical relative positions.'
Assert-Contains $resultOptions 'orderedIndices\.Insert\(insertionIndex,\s*columnIndex\)' `
    'New columns must be inserted without moving unrelated user-reordered columns.'

$horizontalDefaults = [regex]::Match(
    $resultOptions,
    '(?s)private\s+void\s+SetDefaultHorizontalColumns\(\)\s*\{(?<body>.*?)\n        \}'
)
if (-not $horizontalDefaults.Success) {
    throw 'Horizontal column defaults could not be located.'
}
$horizontalBody = $horizontalDefaults.Groups['body'].Value
foreach ($fileNameColumn in @('FirstFileName', 'SecondFileName')) {
    $visiblePattern = "columnOptionsHorizontal\[\(int\)ResultsListView\.ColumnsTypeHorizontal\.$fileNameColumn\]\.visible\s*=\s*true"
    if ($horizontalBody -notmatch $visiblePattern) {
        throw "The horizontal table must show $fileNameColumn by default."
    }
}
if ($horizontalBody -notmatch 'columnOptionsHorizontal\[\(int\)ResultsListView\.ColumnsTypeHorizontal\.GroupSize\]\.visible\s*=\s*false' -or
    $horizontalBody -notmatch 'columnOptionsHorizontal\[\(int\)ResultsListView\.ColumnsTypeHorizontal\.GroupSize\]\.width\s*=\s*40' -or
    $horizontalBody -notmatch 'columnOptionsHorizontal\[\(int\)ResultsListView\.ColumnsTypeHorizontal\.GroupSize\]\.order\s*=\s*2') {
    throw 'The horizontal GroupSize column must retain its hidden default and a valid width/order.'
}
$horizontalOrders = @{}
foreach ($match in [regex]::Matches(
    $horizontalBody,
    'columnOptionsHorizontal\[\(int\)ResultsListView\.ColumnsTypeHorizontal\.(?<name>\w+)\]\.order\s*=\s*(?<order>\d+)'
)) {
    $horizontalOrders[$match.Groups['name'].Value] = [int]$match.Groups['order'].Value
}
$expectedHorizontalOrders = 0..22
$actualHorizontalOrders = @($horizontalOrders.Values | Sort-Object)
if ($actualHorizontalOrders.Count -ne 23 -or
    ($actualHorizontalOrders -join ',') -cne ($expectedHorizontalOrders -join ',')) {
    throw 'Horizontal default column orders must form one unique 0..22 permutation.'
}
Write-Output 'PASS legacy algorithm profiles, horizontal filenames, and persisted column-layout validation.'
$verticalDefaults = [regex]::Match(
    $resultOptions,
    '(?s)private\s+void\s+SetDefaultVerticalColumns\(\)\s*\{(?<body>.*?)\n        \}'
)
if (-not $verticalDefaults.Success) {
    throw 'Vertical column defaults could not be located.'
}
$verticalBody = $verticalDefaults.Groups['body'].Value
$verticalOrders = @{}
foreach ($match in [regex]::Matches(
    $verticalBody,
    'columnOptionsVertical\[\(int\)ResultsListView\.ColumnsTypeVertical\.(?<name>\w+)\]\.order\s*=\s*(?<order>\d+)'
)) {
    $verticalOrders[$match.Groups['name'].Value] = [int]$match.Groups['order'].Value
}
if ($verticalOrders.Count -ne 15 -or
    (@($verticalOrders.Values | Sort-Object) -join ',') -cne ((0..14) -join ',') -or
    $verticalBody -notmatch 'columnOptionsVertical\[\(int\)ResultsListView\.ColumnsTypeVertical\.GroupSize\]\.visible\s*=\s*false' -or
    $verticalBody -notmatch 'columnOptionsVertical\[\(int\)ResultsListView\.ColumnsTypeVertical\.GroupSize\]\.width\s*=\s*40') {
    throw 'Vertical default column orders must form a unique 0..14 permutation while GroupSize remains hidden and sized.'
}

$mainSplit = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainSplitContainer.cs'
Assert-Contains $mainSplit 'if\s*\(vertical\s*&&\s*requested\s*<=\s*lower\)\s*requested\s*=\s*\(int\)Math\.Round\(available\s*\*\s*0\.4\)' `
    'The legacy minimum splitter default must become a 40/60 preview-to-results layout without replacing larger saved user positions.'
Assert-Contains $mainSplit 'm_settingSplitterDistance' `
    'Programmatic splitter resizing must be tracked separately from user dragging.'
Assert-Contains $mainSplit '!m_setOrientationNow\s*&&\s*!m_settingSplitterDistance\s*&&\s*m_atLeastOneTimeSetOrientation' `
    'Only an actual user splitter move may update the saved splitter position.'
Write-Output 'PASS vertical main splitter uses a 40/60 default and preserves manually saved positions.'

$previewContainer = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewContainer.cs'
Assert-Contains $previewContainer 'BackColor\s*=\s*ThemeColors\.SurfaceBackground' `
    'The dynamically attached empty preview container must paint the main content surface.'
$previewBase = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewBase.cs'
Assert-Contains $previewBase 'Color panelBackground\s*=\s*ThemeColors\.SurfaceBackground' `
    'Unused preview layout space must use the content surface rather than the toolbar background.'
Assert-Contains $previewBase 'Color toolStripBackground\s*=\s*ThemeColors\.ToolStripBackground' `
    'The actual preview toolbar must retain its dedicated toolbar background.'
Assert-Contains $previewBase 'm_buttonLayout\.BackColor\s*=\s*panelBackground' `
    'The preview action-button layout must fill unused cells with the content surface.'
Write-Output 'PASS empty preview regions use the content surface while toolbar controls retain their own palette.'

$statusStrip = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'
Assert-NotContains $statusStrip 'Width\s*/\s*3' `
    'MainStatusStrip must not force every label into a fixed one-third width.'
Assert-Contains $statusStrip 'label\.AutoSize\s*=\s*true' `
    'MainStatusStrip labels must size to their actual localized text.'
Assert-Contains $statusStrip 'HorizontalStackWithOverflow' `
    'MainStatusStrip must allow items to overflow into the accessible overflow menu.'
Assert-Contains $statusStrip 'label\.Overflow\s*=\s*ToolStripItemOverflow\.AsNeeded' `
    'MainStatusStrip labels must use the standard overflow behavior.'
Assert-Contains $statusStrip 'ShowItemToolTips\s*=\s*true' `
    'MainStatusStrip must expose full text through tooltips when space is limited.'
Write-Output 'PASS status labels auto-size and retain full text through ToolTips/overflow.'
Assert-Contains $statusStrip 'bool themed = ThemeColors\.IsCustomRendererEnabled' `
    'Status-strip metrics must switch between native light and custom themed layouts.'
Assert-Contains $statusStrip 'new Padding\(0, 2, 2, 0\)' `
    'The light status strip must retain the original compact left-bottom text spacing.'
Assert-Contains $statusStrip 'label\.Padding = themed \? new Padding\(7, 1, 7, 1\) : Padding\.Empty' `
    'The light status text must not be squeezed by custom-theme padding.'

# The main window restores its saved normal bounds, limiting only to the real
# monitor work area rather than imposing an arbitrary percentage cap.
$mainForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/MainForm.cs'
Assert-Contains $mainForm 'DEFAULT_WIDTH\s*=\s*1180' `
    'Main form default width must remain 1180 logical pixels.'
Assert-Contains $mainForm 'DEFAULT_HEIGHT\s*=\s*720' `
    'Main form default height must remain 720 logical pixels.'
Assert-Contains $mainForm 'Screen\.FromRectangle\(requestedBounds\)\.WorkingArea' `
    'Saved bounds must be restored against the monitor that contains them.'
Assert-Contains $mainForm 'FitWindowBounds\(requestedBounds,\s*workingArea\)' `
    'Saved bounds must be clamped only when they exceed the current work area.'
Assert-Contains $mainForm 'RestoreBounds\.Width\s*>\s*0' `
    'Closing while maximized or minimized must preserve the last normal bounds.'
Assert-Contains $mainForm 'm_lastNormalBounds' `
    'The main form must retain its last normal bounds through window-state changes.'
Assert-NotContains $mainForm 'workingArea\.Width\s*\*\s*0\.78|workingArea\.Height\s*\*\s*0\.80' `
    'Main form saved bounds must not be reduced by arbitrary percentage limits.'
$mainFormOptions = Read-RepositoryText 'src/AntiDupl.NET.WinForms/MainFormOptions.cs'
Assert-Contains $mainFormOptions 'return\s+MainForm\.DefaultWindowSize\(\)' `
    'MainFormOptions must use the same display-aware default-size calculation.'
Write-Output 'PASS main form restores normal bounds and only clamps to the actual work area.'

$settingsForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.cs'
foreach ($algorithm in $expectedAlgorithms) {
    if ($settingsForm -notmatch "AlgorithmComparing\.$algorithm\b") {
        throw "CoreOptionsForm is missing $algorithm."
    }
}
Assert-Contains $settingsForm 'checkTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Compare options page must remain scrollable when DPI or localized text increases its height.'
Assert-Contains $settingsForm 'MaximumSize\s*=\s*new\s+System\.Drawing\.Size\(availableWidth,\s*0\)' `
    'Algorithm description must wrap to the available tab width.'
$settingsLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CoreOptionsForm.Layout.cs'
Assert-Contains $settingsLayout 'protected\s+override\s+void\s+OnShown' `
    'Options dialog must apply its final display constraints when it is shown.'
Assert-Contains $settingsLayout 'NormalizeBottomButtonRow\(\)' `
    'Options dialog must normalize the footer before showing it.'
Assert-Contains $settingsLayout 'new\s+RowStyle\(SizeType\.Percent,\s*100F\)' `
    'Options content must use the remaining flexible vertical space.'
Assert-Contains $settingsLayout 'new\s+RowStyle\(SizeType\.AutoSize\)' `
    'Options footer height must be based on its actual buttons.'
Assert-Contains $settingsLayout 'buttons\.Dock\s*=\s*DockStyle\.None' `
    'Options buttons must not be stretched across the footer height.'
Assert-Contains $settingsLayout 'workingArea\.Height\s*\*\s*0\.84' `
    'Options dialog must be capped to 84 percent of the current working-area height.'
Assert-Contains $settingsLayout 'FormatDescriptionForReading' `
    'Options descriptions must receive readable paragraph spacing.'
Assert-Contains $settingsLayout 'TextChanged\s*\+=' `
    'Algorithm description spacing must be reapplied when the selected algorithm changes.'
Assert-Contains $settingsLayout 'new\s+Padding\(8,\s*10,\s*8,\s*14\)' `
    'Option description labels must retain readable outer paragraph spacing.'
Write-Output 'PASS options dialog is work-area limited, its footer is content-sized, and description paragraphs are spaced.'

$startupForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/StartFinishForm.cs'
Assert-Contains $startupForm 'ClientSize\s*=\s*new\s+Size\(500,\s*520\)' `
    'Startup components dialog must use the reduced initial height.'
Assert-Contains $startupForm 'workingArea\.Height\s*\*\s*0\.80' `
    'Startup dialog must be capped to 80 percent of the working-area height.'
Assert-Contains $startupForm 'm_aboutProgramPanel\.AutoScroll\s*=\s*true' `
    'Startup information must remain accessible when the dialog is reduced.'
Assert-Contains $startupForm 'AutoScrollMinSize\s*=\s*new\s+Size\(\s*0,' `
    'Startup panel must calculate its vertical scroll extent.'
Write-Output 'PASS startup dialog leaves screen space while retaining scroll access to its content.'

$pathsForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/CorePathsForm.cs'
Assert-Contains $pathsForm 'm_searchCheckedList\.HorizontalScrollbar\s*=\s*true' `
    'Search path list must expose a horizontal scrollbar for long paths.'
Assert-Contains $pathsForm 'm_ignoreListBox\.HorizontalScrollbar\s*=\s*true' `
    'Ignore path list must expose a horizontal scrollbar for long paths.'
Assert-Contains $pathsForm 'AdjustWidthToPaths\(' `
    'Path dialog must measure localized button widths and path content.'
Write-Output 'PASS path lists support long paths and the dialog adjusts to localized actions.'

$hotKeysForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectHotKeysForm.cs'
Assert-Contains $hotKeysForm 'hotKeysPanel\.AutoScroll\s*=\s*true' `
    'Hotkey dialog must allow scrolling when content exceeds the available working area.'

$horizontalColumns = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectHorizontalColumnsForm.cs'
$verticalColumns = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SelectVerticalColumnsForm.cs'
Assert-Contains $horizontalColumns 'columnsTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Horizontal column selector must scroll when content exceeds the monitor working area.'
Assert-Contains $verticalColumns 'columnsTableLayoutPanel\.AutoScroll\s*=\s*true' `
    'Vertical column selector must scroll when content exceeds the monitor working area.'
Write-Output 'PASS hotkey and column-selection dialogs keep overflow content reachable.'

# Both progress forms share an adaptive ProgressPanel. Action buttons use
# content-sized rows and dialog dimensions follow measured controls.
$aboutForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/AboutProgramForm.cs'
Assert-Contains $aboutForm 'AutoScaleMode\s*=\s*AutoScaleMode\.Dpi' `
    'About dialog must scale its controls with the display DPI.'
Assert-Contains $aboutForm 'm_aboutProgramPanel\.AutoScroll\s*=\s*true' `
    'About dialog must keep all component/version rows reachable.'
Assert-Contains $aboutForm 'RowStyle\(SizeType\.Percent,\s*100F\)' `
    'About dialog content must use a viewport rather than an AutoSize row that pushes the button offscreen.'
Assert-Contains $aboutForm 'UpdateAboutProgramScrollExtent' `
    'About dialog must calculate the full scrollable content extent.'
$searchForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/SearchExecuterForm.cs'
Assert-Contains $searchForm 'AutoScaleMode\s*=\s*AutoScaleMode\.Dpi' `
    'Search progress dialog must scale its controls with the display DPI.'
Assert-Contains $searchForm 'FitToWorkingArea\(' `
    'Search progress dialog must fit inside the active monitor working area.'
Assert-Contains $searchForm 'RowStyle\(SizeType\.AutoSize\)' `
    'Search progress buttons must use an AutoSize row so their lower edges are not clipped.'
$progressForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/ProgressForm.cs'
Assert-Contains $progressForm 'AutoScaleMode\s*=\s*AutoScaleMode\.Dpi' `
    'Operation progress dialog must scale its controls with the display DPI.'
Assert-Contains $progressForm 'ProgressDialogLayout\.Create\(m_progressPanel,\s*m_cancelButton\)' `
    'Operation progress dialog must use the shared responsive layout.'
Assert-Contains $progressForm 'ProgressDialogLayout\.FitToWorkingArea' `
    'Operation progress dialog must fit the active monitor work area.'
$progressLayout = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressDialogLayout.cs'
Assert-Contains $progressLayout 'root\.RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\);\s*root\.RowStyles\.Add\(new RowStyle\(SizeType\.AutoSize\)\);' `
    'Shared progress layout must size both the progress panel row and button row to their measured content.'
Assert-NotContains $progressLayout 'root\.RowStyles\.Add\(new RowStyle\(SizeType\.Percent,\s*100F\)\)' `
    'Shared progress layout must not reserve a flexible percentage row that feeds unused form height back into AutoSize measurement.'
Assert-Contains $progressLayout 'root\.Dock\s*=\s*DockStyle\.None' `
    'Shared progress root must not use Dock=Fill while its preferred size is being measured.'
Assert-Contains $progressLayout 'root\.Anchor\s*=\s*AnchorStyles\.Top\s*\|\s*AnchorStyles\.Left' `
    'Shared progress root must remain positioned at the measured top-left origin.'
Assert-Contains $progressLayout 'buttonLayout\.Dock\s*=\s*DockStyle\.None' `
    'Shared progress button table must not stretch to the root width.'
Assert-Contains $progressLayout 'buttonLayout\.Anchor\s*=\s*AnchorStyles\.None' `
    'Shared progress buttons must remain centered at their measured size.'
Assert-Contains $progressLayout 'form\.ClientSize\s*=\s*new Size\(1,\s*1\)' `
    'Progress dialogs must reset oversized bounds before measuring their current content.'
Assert-Contains $progressLayout 'InitFactory\.Layout\.GrowToFit\(form,\s*layout\)' `
    'Progress dialogs must expand only to the actual measured control and button sizes.'
Assert-NotContains $progressLayout 'INITIAL_CLIENT_WIDTH\s*=\s*860' `
    'Progress dialogs must not force the former 860-pixel minimum width.'

$progressPanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ProgressPanel.cs'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.AutoSize\)' `
    'Progress counters must use measured content widths.'
Assert-Contains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*100F\)' `
    'The progress bar must receive the remaining width.'
Assert-NotContains $progressPanel 'ColumnStyle\(SizeType\.Percent,\s*40F\)|ColumnStyle\(SizeType\.Percent,\s*60F\)' `
    'The old arbitrary 40/60 progress-bar/path split must be removed.'
Assert-Contains $progressPanel 'm_pathLabel\.Visible\s*=\s*false' `
    'The path label starts hidden so the optional path row has no initial height.'
Assert-Contains $progressPanel 'm_pathLabel\.Visible\s*=\s*hasPath' `
    'The optional path row becomes visible only while an active path is present.'
Assert-Contains $progressPanel 'm_pathLabel\.Margin\.Horizontal' `
    'The optional path label margin must be included in its measured layout.'
Assert-Contains $progressPanel 'int\s+pathHeight\s*=\s*m_pathLabel\.Visible\s*\?' `
    'The path row contributes height only while the path label is visible.'
Assert-NotContains $progressPanel 'm_pathTextBox|ScrollBars\.Horizontal|HorizontalScrollBarHeight' `
    'The path display must not retain the former text box or its horizontal scrollbar.'
Assert-Contains $progressPanel 'MINIMUM_PATH_DISPLAY_WIDTH' `
    'The displayed path field must have a DPI-aware baseline width.'
Assert-Contains $progressPanel 'MINIMUM_PROGRESS_WIDTH' `
    'The minimum progress-bar width must be scaled for the active DPI.'
Assert-Contains $progressPanel 'MeasureCounterWidth\(' `
    'Progress counters must size to their current displayed digits and localized prefixes.'
Assert-NotContains $progressPanel '2147483647|int\.MaxValue' `
    'Progress counters must not reserve unused width for the maximum 32-bit integer.'
Assert-Contains $progressPanel 'OnHandleCreated\(' `
    'The progress dialog must be refitted after its child handles are created.'
Assert-Contains $progressPanel 'OnDpiChangedAfterParent' `
    'Progress panel dimensions must be recalculated after DPI changes.'
Assert-Contains $progressPanel 'm_pathToolTip\.Dispose\(\)' `
    'The progress panel must release its owned ToolTip component when disposed.'
Assert-Contains $progressPanel 'private\s+readonly\s+(Label|ComplexProgressBar|TextBox|ToolTip|TableLayoutPanel)\s+m_' `
    'ProgressPanel owns stable control references that cannot be reassigned after construction.'
Assert-NotContains $progressPanel 'MinimumSizeChanged\s*\+=' `
    'ProgressPanel must not subscribe to a nonexistent MinimumSizeChanged event.'
Assert-NotContains $progressPanel 'ProgressPanel_MinimumSizeChanged' `
    'ProgressPanel must not retain a handler for a nonexistent MinimumSizeChanged event.'
Assert-Contains $progressPanel 'if\s*\(preferredSizeChanged\)\s*RequestContainingDialogLayout\(\)' `
    'ProgressPanel must explicitly refit the owning dialog after its measured preferred size changes.'
Assert-NotContains $progressPanel 'override\s+void\s+OnMinimumSizeChanged' `
    'ProgressPanel must not override a nonexistent OnMinimumSizeChanged method.'
Write-Output 'PASS progress dialogs use content-based sizing, labelled counters and a collapsible tooltip-backed path row.'

$complexProgress = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ComplexProgressBar.cs'
Assert-Contains $complexProgress 'using\s*\(Brush\s+secondBrush\s*=\s*new\s+SolidBrush' `
    'Secondary progress paint brushes must be disposed after each repaint.'
Assert-Contains $complexProgress 'using\s*\(Brush\s+firstBrush\s*=\s*new\s+SolidBrush' `
    'Primary progress paint brushes must be disposed after each repaint.'
Assert-Contains $complexProgress 'Maximum\s*<=\s*Minimum' `
    'Progress paint must guard a zero or negative value range.'
Write-Output 'PASS progress painting releases GDI brushes and guards invalid ranges.'

# The log directory must still be prepared when an earlier build/artifact step
# fails, because later always()-guarded source-contract tests write into it.
$runtimeWorkflow = Read-RepositoryText '.github/workflows/A_RuntimeTest.yml'
Assert-Contains $runtimeWorkflow '(?s)- name: Prepare the unified native regression log directory\s+if:\s*\$\{\{\s*always\(\)\s*&&\s*!cancelled\(\)\s*\}\}\s+shell: pwsh' `
    'Regression log directory preparation must run even after an earlier workflow step fails.'
Assert-Contains $runtimeWorkflow 'Verify cache v10 serialization and v9 migration contracts' `
    'The cache contract step name must describe the current v10 format and v9 migration boundary.'
Assert-NotContains $runtimeWorkflow 'Verify cache v9 serialization and v8 migration contracts' `
    'The stale cache v9/v8 step name must be removed.'
Write-Output 'PASS regression workflow prepares logs on earlier failures and names the current cache versions.'

$previewBase = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewBase.cs'
Assert-NotContains $previewBase 'm_toolStripPanel\.BackColor\s*=\s*SystemColors\.Control' `
    'Dynamically created result preview toolbars must not retain the default Windows grey background.'
Assert-Contains $previewBase 'm_toolStripPanel\.BackColor\s*=\s*ThemeColors\.ToolStripBackground' `
    'Result preview toolbar panel must use the selected application theme.'
Assert-Contains $previewBase 'm_buttonLayout\.BackColor\s*=\s*panelBackground' `
    'Empty preview button-layout space must use the selected application theme.'
Write-Output 'PASS about/search dialogs scale and dynamically created preview buttons use the active theme.'

# Column width contracts: auto-fit is the minimum, never a hard lower limit;
# switching to manual sizing preserves every current column width.
$columnWidths = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultColumnWidthPersistence.cs'
Assert-Contains $columnWidths 'column\.MinimumWidth\s*=\s*minimumWidth' `
    'Every result column must enforce the width required by its current header.'
Assert-Contains $columnWidths 'if\s*\(autoFit\)\s*column\.Width\s*=\s*minimumWidth' `
    'Automatic mode must use the measured header width as its baseline.'
Assert-Contains $columnWidths 'column\.Width\s*=\s*minimumWidth' `
    'Manual widths must be clamped to the current header minimum.'
Assert-Contains $columnWidths 'PersistCurrentWidths\(\)' `
    'Switching to manual sizing must persist the active table widths.'
Assert-Contains $columnWidths 'AutoFitColumnHeaders\s*=\s*false' `
    'A real manual column resize must disable automatic sizing.'
Assert-Contains $columnWidths 'Resources\.Strings\.OnCurrentChange' `
    'Localized header changes must refresh the minimum column widths.'
Write-Output 'PASS automatic header widths form a minimum baseline and manual widths persist independently.'

# Difference-marker source contracts protect the grouping and drawing behaviour.
$pairPreview = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ResultsPreviewDuplPair.cs'
$picturePanel = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/PictureBoxPanel.cs'
$regionMerger = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/DifferenceRegionMerger.cs'
Assert-Contains $pairPreview 'DifferenceRegionMerger\.Merge\(' `
    'Pair preview must group marked fragments into connected regions.'
Assert-Contains $pairPreview 'regions\.Count\s*>\s*Math\.Max\(0,\s*m_options\.resultsOptions\.NotHighlightMaxFragments\)' `
    'The display suppression limit must count connected regions instead of raw cells.'
Assert-NotContains $pairPreview 'rectangles\.Count\s*>\s*m_options\.resultsOptions\.NotHighlightMaxFragments' `
    'The old all-or-nothing raw-fragment suppression gate must be removed.'
Assert-Contains $picturePanel 'DifferenceRegionMerger\.BuildBoundarySegments\(scaledRectangles\)' `
    'PictureBoxPanel must cache the merged external contour.'
Assert-Contains $picturePanel 'graphics\.DrawLine\(outerPen,\s*x1,\s*y1,\s*x2,\s*y2\)' `
    'PictureBoxPanel must draw outer contour segments rather than every cell rectangle.'
Assert-NotContains $picturePanel 'graphics\.DrawRectangle\(' `
    'Per-cell rectangle outlines would reintroduce visible internal grid lines.'
Assert-Contains $picturePanel 'graphics\.FillRectangle\(fillBrush,\s*drawRectangle\)' `
    'Difference fills must remain confined to the actual marked cells.'
Assert-Contains $regionMerger 'HasFourConnectedCornerPath' `
    'Diagonal merging must be gated by a four-connected pixel path.'
Assert-Contains $regionMerger 'if\s*\(x\s*>\s*0\s*&&\s*markedFragments\[index\s*-\s*1\]\)' `
    'Four-direction horizontal adjacency must always merge.'
Write-Output 'PASS difference-region grouping and external-contour rendering source contracts.'

& (Join-Path $PSScriptRoot 'difference_region_merge_tests.ps1')
if (-not $?) {
    throw 'Difference-region merge regression tests failed.'
}

& (Join-Path $PSScriptRoot 'image_quality_contract.ps1')
if (-not $?) {
    throw 'Image-quality source-contract tests failed.'
}

& (Join-Path $PSScriptRoot 'native_core_scope_contract.ps1')
if (-not $?) {
    throw 'Native comparison core scope contract failed.'
}

# The extended dataset supplements existing rotation/quality suites without
# changing production thresholds or making Kornia/PyTorch a default dependency.
$qualityWorkflow = Read-RepositoryText '.github/workflows/A_ImageQualityTest.yml'
$extendedQualityGenerator = Read-RepositoryText 'tests/image_quality_dataset/augment_extended_quality_cases.py'
$korniaReferenceMetrics = Read-RepositoryText 'tests/image_quality_dataset/kornia_reference_metrics.py'
$korniaRequirements = Read-RepositoryText 'tests/image_quality_dataset/requirements-kornia.txt'
Assert-Contains $qualityWorkflow 'augment_extended_quality_cases\.py' `
    'Image-quality workflow must generate and validate the extended deterministic fixtures before artifact upload.'
Assert-Contains $extendedQualityGenerator 'block_boundary8_phase_x1_y3' `
    'Extended image-quality fixtures must cover phase-shifted 8-pixel block boundaries.'
Assert-Contains $extendedQualityGenerator 'blur_motion_diag45_l13|blur_motion_diag135_l13' `
    'Extended image-quality fixtures must cover both diagonal motion-blur orientations.'
Assert-Contains $extendedQualityGenerator 'content_mosaic_cell8|content_inpaint_constant_patch' `
    'Extended image-quality fixtures must separate mosaic and deterministic repair changes.'
Assert-Contains $extendedQualityGenerator 'container_png_bytes_jpg_ext|container_jpeg_bytes_png_ext|container_webp_bytes_png_ext' `
    'Extended image-quality fixtures must exercise signature/extension mismatches.'
Assert-Contains $korniaReferenceMetrics 'kornia\.metrics\.psnr' `
    'Optional Kornia reference report must include PSNR.'
Assert-Contains $korniaReferenceMetrics 'kornia\.metrics\.ssim' `
    'Optional Kornia reference report must include SSIM.'
Assert-Contains $korniaReferenceMetrics 'kornia\.filters\.sobel|kornia\.filters\.laplacian' `
    'Optional Kornia reference report must include independent edge-response metrics.'
Assert-Contains $korniaRequirements 'kornia\s*>=' `
    'Optional Kornia requirements must declare the external package explicitly.'
Assert-NotContains $qualityWorkflow 'requirements-kornia\.txt|kornia_reference_metrics\.py' `
    'PyTorch/Kornia must remain outside the default Windows CI and production dependency path.'
Write-Output 'PASS extended image-quality fixture coverage is wired into CI; Kornia remains an optional offline reference.'

Write-Output 'ALL WINFORMS UI, IMAGE QUALITY AND DIFFERENCE REGION CONTRACTS PASSED'
Write-Output 'NOTE: These source-contract tests do not replace interactive screenshot tests at real Windows DPI settings or native positive/negative image-quality calibration.'

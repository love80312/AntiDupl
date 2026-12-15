$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot

function Read-RepositoryText([string]$relativePath) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required UI source file was not found: $relativePath"
    }
    return Get-Content -LiteralPath $path -Raw
}

function Assert-Contains([string]$text, [string]$pattern, [string]$message) {
    if ($text -notmatch $pattern) {
        throw $message
    }
    Write-Output "PASS $message"
}

function Assert-NotContains([string]$text, [string]$pattern, [string]$message) {
    if ($text -match $pattern) {
        throw $message
    }
    Write-Output "PASS $message"
}

$statusStrip = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs'
Assert-Contains $statusStrip 'Dock\s*=\s*DockStyle\.Bottom' `
    'The three counters remain in the bottom status strip.'
Assert-Contains $statusStrip 'AutoSize\s*=\s*true' `
    'The status strip derives its height from the current font and DPI.'
Assert-Contains $statusStrip 'CanOverflow\s*=\s*false' `
    'The status strip cannot move any of its three counters into an overflow menu.'
Assert-Contains $statusStrip 'Items\.Add\(m_totalLabel\);\s*Items\.Add\(m_currentLabel\);\s*Items\.Add\(m_selectedLabel\);' `
    'The total, current and selected counters remain present in their original order.'
Assert-Contains $statusStrip 'label\.AutoSize\s*=\s*true' `
    'Each counter uses the measured width of its current text.'
Assert-Contains $statusStrip 'UpdateFullTextToolTip\(m_totalLabel\)' `
    'The total counter retains its full-text tooltip.'
Assert-Contains $statusStrip 'UpdateFullTextToolTip\(m_currentLabel\)' `
    'The current counter retains its full-text tooltip.'
Assert-Contains $statusStrip 'UpdateFullTextToolTip\(m_selectedLabel\)' `
    'The selected counter retains its full-text tooltip.'
Assert-Contains $statusStrip 'OnStatusStripVisibleChange\s*\+=' `
    'The existing show/hide status-strip preference remains connected.'

$themeColors = Read-RepositoryText 'src/AntiDupl.NET.WinForms/ThemeColors.cs'
Assert-Contains $themeColors 'label\.DisplayStyle\s*=\s*ToolStripItemDisplayStyle\.Text' `
    'Dark and eye-care status labels keep text in the ToolStrip layout measurement.'
Assert-NotContains $themeColors 'label\.DisplayStyle\s*=\s*ToolStripItemDisplayStyle\.None' `
    'Custom themes must not suppress status-label text measurement.'
Assert-NotContains $themeColors 'TextRenderer\.DrawText\(e\.Graphics,\s*item\.Text' `
    'Status-label text must not be drawn twice by both the renderer and the Paint handler.'
Assert-Contains $themeColors 'e\.Graphics\.DrawLine\(pen,\s*item\.Width\s*-\s*1' `
    'The custom status-label Paint handler retains only its separator line.'
Assert-Contains $themeColors 'if\s*\(control\s+is\s+ToolStrip\s+toolStrip\)\s*\{\s*ApplyToolStrip\(toolStrip\);' `
    'The main form theme pass applies its renderer and palette to the StatusStrip.'
Assert-Contains $themeColors 'ThemedToolStripRenderer\.Set\(toolStrip\)' `
    'Custom themed ToolStrips use the application renderer.'

$renderer = Read-RepositoryText 'src/AntiDupl.NET.WinForms/GUIControl/ThemedToolStripRenderer.cs'
Assert-Contains $renderer 'protected\s+override\s+void\s+OnRenderItemText' `
    'The custom renderer owns themed ToolStrip text rendering.'
Assert-Contains $renderer 'else\s+if\s*\(Themed\)\s*e\.TextColor\s*=\s*ThemeColors\.Text' `
    'The status counters use the theme foreground colour in dark and eye-care modes.'

$mainForm = Read-RepositoryText 'src/AntiDupl.NET.WinForms/Form/MainForm.cs'
Assert-Contains $mainForm 'ThemeColors\.Apply\(this\)' `
    'The main form applies the themed renderer after constructing the status strip.'

# Exercise WinForms item measurement on the Windows runner. A 150-percent font
# emulates the larger text metrics that the user's 150-percent display requires.
if ($env:OS -eq 'Windows_NT') {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing

    $baseFont = [System.Drawing.SystemFonts]::StatusFont
    $scaledFont = [System.Drawing.Font]::new(
        $baseFont.FontFamily,
        [single]($baseFont.Size * 1.5),
        $baseFont.Style,
        [System.Drawing.GraphicsUnit]::Point)
    $status = [System.Windows.Forms.StatusStrip]::new()
    try {
        $status.AutoSize = $true
        $status.CanOverflow = $false
        $status.LayoutStyle = [System.Windows.Forms.ToolStripLayoutStyle]::HorizontalStackWithOverflow
        $status.Size = [System.Drawing.Size]::new(790, 32)

        $counterTexts = @('總數：128', '目前：128', '已選取：128')
        foreach ($counterText in $counterTexts) {
            $label = [System.Windows.Forms.ToolStripStatusLabel]::new()
            $label.Text = $counterText
            $label.Font = $scaledFont
            $label.AutoSize = $true
            $label.DisplayStyle = [System.Windows.Forms.ToolStripItemDisplayStyle]::Text
            $label.Overflow = [System.Windows.Forms.ToolStripItemOverflow]::AsNeeded
            $label.Spring = $false
            [void]$status.Items.Add($label)

            $preferred = $label.GetPreferredSize([System.Drawing.Size]::Empty)
            $textSize = [System.Windows.Forms.TextRenderer]::MeasureText($counterText, $scaledFont)
            if ($preferred.Width -lt [Math]::Max(1, $textSize.Width - 8)) {
                throw "Status label preferred width is smaller than its 150-percent text width: $counterText"
            }
            if ($preferred.Width -le 0 -or $preferred.Height -le 0) {
                throw "Status label returned an empty preferred size: $counterText"
            }
        }

        $status.PerformLayout()

        if ($status.Items.Count -ne 3) {
            throw 'The runtime status strip did not retain all three counters.'
        }
        foreach ($label in $status.Items) {
            if ($label.Width -le 0 -or -not $label.Available) {
                throw "A status counter has no visible layout width: $($label.Text)"
            }
        }
        if ($status.OverflowButton.Visible) {
            throw 'The runtime status strip unexpectedly exposed an overflow button.'
        }

        Write-Output 'PASS Windows Forms measurement: all three status counters retain text-sized widths with 150-percent font metrics and no overflow button.'
    }
    finally {
        $status.Dispose()
        $scaledFont.Dispose()
    }
}
else {
    Write-Output 'SKIP WinForms runtime measurement: this contract must execute on a Windows runner.'
}

Write-Output 'ALL STATUS STRIP VISIBILITY AND THEME CONTRACTS PASSED'
Write-Output 'NOTE: The source and preferred-size checks do not replace a screenshot test on Windows 10 at 150-percent DPI.'

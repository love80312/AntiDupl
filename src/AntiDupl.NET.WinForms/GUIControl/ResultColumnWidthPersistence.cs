using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Persists column widths only after an actual user resize. When the user
    /// leaves header auto-fit mode, the current widths of every column are saved
    /// so unrelated columns do not collapse to legacy defaults.
    /// </summary>
    internal sealed class ResultColumnWidthPersistence
    {
        private readonly ResultsListView m_resultsListView;
        private readonly ResultsOptions m_resultsOptions;
        private int m_resizingColumnIndex = -1;
        private int m_initialColumnWidth;
        private bool m_resizingColumn;
        private bool m_applyingMinimumWidths;
        private string[] m_lastHeaderNames = new string[0];
        private Font m_lastHeaderFont;
        private int m_lastDeviceDpi;

        public ResultColumnWidthPersistence(ResultsListView resultsListView, ResultsOptions resultsOptions)
        {
            if (resultsListView == null)
                throw new ArgumentNullException(nameof(resultsListView));
            if (resultsOptions == null)
                throw new ArgumentNullException(nameof(resultsOptions));

            m_resultsListView = resultsListView;
            m_resultsOptions = resultsOptions;

            m_resultsListView.MouseDown += OnMouseDown;
            m_resultsListView.ColumnWidthChanged += OnColumnWidthChanged;
            m_resultsListView.MouseUp += OnMouseUp;
            m_resultsListView.FontChanged += OnLayoutMetricsChanged;
            m_resultsListView.SizeChanged += OnLayoutMetricsChanged;
            m_resultsListView.Disposed += OnResultsListViewDisposed;
            m_resultsOptions.OnViewModeChange += OnViewModeChanged;
            Resources.Strings.OnCurrentChange += OnStringsChanged;
            ApplyMinimumWidths(true);
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            ResetResizeTracking();
            if (e.Button != MouseButtons.Left || !m_resultsListView.ColumnHeadersVisible ||
                e.Y < 0 || e.Y >= m_resultsListView.ColumnHeadersHeight)
                return;

            int tolerance = Math.Max(4,
                (int)Math.Ceiling(4.0 * m_resultsListView.DeviceDpi / 96.0));
            int nearestColumnIndex = -1;
            int nearestDistance = tolerance + 1;

            for (int i = 0; i < m_resultsListView.Columns.Count; ++i)
            {
                DataGridViewColumn column = m_resultsListView.Columns[i];
                if (!column.Visible)
                    continue;

                Rectangle headerBounds = m_resultsListView.GetCellDisplayRectangle(i, -1, false);
                if (headerBounds.Width <= 0 || headerBounds.Height <= 0)
                    continue;

                int distance = Math.Abs(e.X - headerBounds.Right);
                if (distance <= tolerance && distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestColumnIndex = i;
                }
            }

            if (nearestColumnIndex < 0)
                return;

            m_resizingColumnIndex = nearestColumnIndex;
            m_initialColumnWidth = m_resultsListView.Columns[nearestColumnIndex].Width;
            m_resizingColumn = true;
        }

        private void OnColumnWidthChanged(object sender, DataGridViewColumnEventArgs e)
        {
            if (m_applyingMinimumWidths || !m_resizingColumn || e.Column == null ||
                e.Column.Index != m_resizingColumnIndex ||
                e.Column.Width == m_initialColumnWidth)
                return;

            SwitchToManualWidths();
        }

        private void OnLayoutMetricsChanged(object sender, EventArgs e)
        {
            ApplyMinimumWidths(false);
        }

        private void OnStringsChanged()
        {
            ApplyMinimumWidths(true);
        }

        private void OnViewModeChanged(ResultsOptions.ViewMode viewMode)
        {
            // MainSplitContainer handles this same event and rebuilds the grid.
            // Queue the measurement so it runs after the new columns are in place.
            if (m_resultsListView.IsHandleCreated && !m_resultsListView.IsDisposed)
            {
                m_resultsListView.BeginInvoke(new Action(() => ApplyMinimumWidths(true)));
            }
        }

        private void OnResultsListViewDisposed(object sender, EventArgs e)
        {
            Resources.Strings.OnCurrentChange -= OnStringsChanged;
            m_resultsOptions.OnViewModeChange -= OnViewModeChanged;
        }

        private static int GetTransformTextMinimumWidth(Font font)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            Size traditionalChinese = TextRenderer.MeasureText(
                "第1張：水平翻轉＋270°", font, Size.Empty, flags);
            Size english = TextRenderer.MeasureText(
                "Image 1: Horizontal flip + 270°", font, Size.Empty, flags);
            return Math.Max(traditionalChinese.Width, english.Width) + 28;
        }

        /// <summary>
        /// Keeps each column at least as wide as its current localized header.
        /// The transform column also reserves enough width for the visible image-1
        /// direction label, including the longest mirror-plus-rotation label.
        /// Rechecks only when column names, font or DPI change, avoiding repeated
        /// text measurement during normal table repainting.
        /// </summary>
        private void ApplyMinimumWidths(bool force)
        {
            if (m_applyingMinimumWidths || m_resultsListView.IsDisposed ||
                m_resultsListView.Columns.Count == 0)
                return;

            Font headerFont = m_resultsListView.ColumnHeadersDefaultCellStyle.Font ??
                m_resultsListView.Font;
            int deviceDpi = m_resultsListView.DeviceDpi;
            bool metricsChanged = force || m_lastHeaderFont != headerFont ||
                m_lastDeviceDpi != deviceDpi ||
                m_lastHeaderNames.Length != m_resultsListView.Columns.Count;

            if (!metricsChanged)
            {
                for (int i = 0; i < m_resultsListView.Columns.Count; ++i)
                {
                    if (!string.Equals(m_lastHeaderNames[i],
                        m_resultsListView.Columns[i].Name, StringComparison.Ordinal))
                    {
                        metricsChanged = true;
                        break;
                    }
                }
            }

            if (!metricsChanged)
                return;

            m_applyingMinimumWidths = true;
            try
            {
                string[] headerNames = new string[m_resultsListView.Columns.Count];
                bool autoFit = m_resultsOptions.AutoFitColumnHeaders;
                for (int i = 0; i < m_resultsListView.Columns.Count; ++i)
                {
                    DataGridViewColumn column = m_resultsListView.Columns[i];
                    string header = column.Name ?? string.Empty;
                    headerNames[i] = header;
                    Size textSize = TextRenderer.MeasureText(
                        header,
                        headerFont,
                        Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    int minimumWidth = Math.Max(32, textSize.Width + 28);

                    // The vertical and horizontal layouts both place Transform at
                    // the same column index. Keep its full label visible in either.
                    if (i == (int)ResultsListView.ColumnsTypeVertical.Transform)
                        minimumWidth = Math.Max(minimumWidth, GetTransformTextMinimumWidth(headerFont));

                    column.MinimumWidth = minimumWidth;
                    if (autoFit)
                        column.Width = minimumWidth;
                    else if (column.Width < minimumWidth)
                        column.Width = minimumWidth;
                }

                m_lastHeaderNames = headerNames;
                m_lastHeaderFont = headerFont;
                m_lastDeviceDpi = deviceDpi;
            }
            finally
            {
                m_applyingMinimumWidths = false;
            }
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !m_resizingColumn)
                return;

            if (m_resizingColumnIndex >= 0 &&
                m_resizingColumnIndex < m_resultsListView.Columns.Count &&
                m_resultsListView.Columns[m_resizingColumnIndex].Width != m_initialColumnWidth)
            {
                SwitchToManualWidths();
            }

            ResetResizeTracking();
        }

        private void SwitchToManualWidths()
        {
            if (!m_resultsOptions.AutoFitColumnHeaders)
                return;

            PersistCurrentWidths();
            m_resultsOptions.AutoFitColumnHeaders = false;
        }

        private void PersistCurrentWidths()
        {
            if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                int count = Math.Min(m_resultsListView.Columns.Count,
                    m_resultsOptions.columnOptionsVertical.Length);
                for (int i = 0; i < count; ++i)
                {
                    ResultsOptions.ColumnOptions option = m_resultsOptions.columnOptionsVertical[i];
                    option.width = m_resultsListView.Columns[i].Width;
                    m_resultsOptions.columnOptionsVertical[i] = option;
                }
            }
            else if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                int count = Math.Min(m_resultsListView.Columns.Count,
                    m_resultsOptions.columnOptionsHorizontal.Length);
                for (int i = 0; i < count; ++i)
                {
                    ResultsOptions.ColumnOptions option = m_resultsOptions.columnOptionsHorizontal[i];
                    option.width = m_resultsListView.Columns[i].Width;
                    m_resultsOptions.columnOptionsHorizontal[i] = option;
                }
            }
        }

        private void ResetResizeTracking()
        {
            m_resizingColumnIndex = -1;
            m_initialColumnWidth = 0;
            m_resizingColumn = false;
        }
    }
}

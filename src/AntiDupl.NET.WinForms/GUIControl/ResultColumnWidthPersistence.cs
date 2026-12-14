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
        private const int DEFAULT_HEADER_EXTRA_WIDTH = 28;
        private const int COMPACT_HEADER_EXTRA_WIDTH = 18;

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

            // Keep header dragging from unexpectedly reordering a result column
            // out of the visible position. Resizing remains enabled through the
            // column divider and is tracked by the handlers below.
            m_resultsListView.AllowUserToOrderColumns = false;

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
            if (m_applyingMinimumWidths || e.Column == null)
                return;

            // ResultsListView reapplies its generic header padding when columns
            // are rebuilt. Keep auto-fit columns on the compact, measured width
            // without changing the user's manual-resize behavior.
            if (m_resultsOptions.AutoFitColumnHeaders && !m_resizingColumn)
            {
                int minimumWidth = MeasureHeaderMinimumWidth(e.Column);
                if (e.Column.Width != minimumWidth)
                {
                    m_applyingMinimumWidths = true;
                    try
                    {
                        e.Column.MinimumWidth = minimumWidth;
                        e.Column.Width = minimumWidth;
                    }
                    finally
                    {
                        m_applyingMinimumWidths = false;
                    }
                }
                return;
            }

            if (!m_resizingColumn || e.Column.Index != m_resizingColumnIndex ||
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

        private void ApplyImageTypeAlignment()
        {
            if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                SetImageTypeAlignment((int)ResultsListView.ColumnsTypeVertical.ImageType);
            }
            else if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                SetImageTypeAlignment((int)ResultsListView.ColumnsTypeHorizontal.FirstImageType);
                SetImageTypeAlignment((int)ResultsListView.ColumnsTypeHorizontal.SecondImageType);
            }
        }

        private void SetImageTypeAlignment(int columnIndex)
        {
            if (columnIndex < 0 || columnIndex >= m_resultsListView.Columns.Count)
                return;

            DataGridViewColumn column = m_resultsListView.Columns[columnIndex];
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        private int GetHeaderExtraWidth(int columnIndex)
        {
            if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                switch ((ResultsListView.ColumnsTypeVertical)columnIndex)
                {
                    case ResultsListView.ColumnsTypeVertical.Difference:
                    case ResultsListView.ColumnsTypeVertical.ImageType:
                    case ResultsListView.ColumnsTypeVertical.Blockiness:
                    case ResultsListView.ColumnsTypeVertical.Blurring:
                    case ResultsListView.ColumnsTypeVertical.FileSize:
                        return COMPACT_HEADER_EXTRA_WIDTH;
                }
            }
            else if (m_resultsOptions.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                switch ((ResultsListView.ColumnsTypeHorizontal)columnIndex)
                {
                    case ResultsListView.ColumnsTypeHorizontal.Difference:
                    case ResultsListView.ColumnsTypeHorizontal.FirstImageType:
                    case ResultsListView.ColumnsTypeHorizontal.FirstBlockiness:
                    case ResultsListView.ColumnsTypeHorizontal.FirstBlurring:
                    case ResultsListView.ColumnsTypeHorizontal.FirstFileSize:
                    case ResultsListView.ColumnsTypeHorizontal.SecondImageType:
                    case ResultsListView.ColumnsTypeHorizontal.SecondBlockiness:
                    case ResultsListView.ColumnsTypeHorizontal.SecondBlurring:
                    case ResultsListView.ColumnsTypeHorizontal.SecondFileSize:
                        return COMPACT_HEADER_EXTRA_WIDTH;
                }
            }

            return DEFAULT_HEADER_EXTRA_WIDTH;
        }

        private int MeasureHeaderMinimumWidth(DataGridViewColumn column)
        {
            Font headerFont = m_resultsListView.ColumnHeadersDefaultCellStyle.Font ??
                m_resultsListView.Font;
            string header = column.Name ?? string.Empty;
            Size textSize = TextRenderer.MeasureText(
                header,
                headerFont,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return Math.Max(32, textSize.Width + GetHeaderExtraWidth(column.Index));
        }

        /// <summary>
        /// Calculates the minimum from the localized column header only.
        /// Long localized row values may be clipped in a narrow column; their
        /// complete explanation remains available through the cell tooltip.
        /// Measuring the longest possible row value would make this column
        /// unnecessarily wide and prevent users from reducing it.
        /// </summary>
        private void ApplyMinimumWidths(bool force)
        {
            if (m_applyingMinimumWidths || m_resultsListView.IsDisposed ||
                m_resultsListView.Columns.Count == 0)
                return;

            ApplyImageTypeAlignment();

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
                    int minimumWidth = MeasureHeaderMinimumWidth(column);

                    // Keep the compact metadata headings tight. Other columns
                    // retain their original allowance for longer localized text.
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

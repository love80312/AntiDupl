using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Turns off automatic header sizing only after a real user-initiated
    /// column resize. Programmatic width changes must keep the selected mode.
    /// </summary>
    internal sealed class ResultColumnWidthPersistence
    {
        private readonly ResultsListView m_resultsListView;
        private readonly ResultsOptions m_resultsOptions;
        private int m_resizingColumnIndex = -1;
        private int m_initialColumnWidth;
        private bool m_resizingColumn;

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
        }

        private void OnMouseDown(object sender, MouseEventArgs e)
        {
            ResetResizeTracking();
            if (e.Button != MouseButtons.Left || !m_resultsListView.ColumnHeadersVisible ||
                e.Y < 0 || e.Y >= m_resultsListView.ColumnHeadersHeight)
                return;

            // DataGridViewHitTestType has no ColumnResize member. A resize
            // begins on the right edge of a visible column-header rectangle.
            // Find the nearest boundary directly so this also works when the
            // hit-test reports the neighbouring header at a shared boundary.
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
            if (!m_resizingColumn || e.Column == null ||
                e.Column.Index != m_resizingColumnIndex)
                return;

            if (e.Column.Width != m_initialColumnWidth)
                m_resultsOptions.AutoFitColumnHeaders = false;
        }

        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !m_resizingColumn)
                return;

            if (m_resizingColumnIndex >= 0 &&
                m_resizingColumnIndex < m_resultsListView.Columns.Count &&
                m_resultsListView.Columns[m_resizingColumnIndex].Width != m_initialColumnWidth)
            {
                // ResultsListView.OnColumnWidthChanged has already recorded the
                // new width in the active vertical or horizontal column array.
                m_resultsOptions.AutoFitColumnHeaders = false;
            }

            ResetResizeTracking();
        }

        private void ResetResizeTracking()
        {
            m_resizingColumnIndex = -1;
            m_initialColumnWidth = 0;
            m_resizingColumn = false;
        }
    }
}

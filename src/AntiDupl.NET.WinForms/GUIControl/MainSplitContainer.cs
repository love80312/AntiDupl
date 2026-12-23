/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar.
*
* Permission is hereby granted, free of charge, to any person obtaining a copy
* of this software and associated documentation files (the "Software"), to deal
* in the Software without restriction, including without limitation the rights
* to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
* copies of the Software, and to permit persons to whom the Software is
* furnished to do so, subject to the following conditions:
*
* The above copyright notice and this permission notice shall be included in
* all copies or substantial portions of the Software.
*
* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
* IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
* FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
* LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
* OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
* SOFTWARE.
*/
using System;
using System.Windows.Forms;
using System.Drawing;

using AntiDupl.NET.Core;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Hosts the result list or thumbnail groups beside their preview. Splitter
    /// sizing is DPI-aware and clamped to the current client area, while the
    /// four existing saved positions remain tied to the same view modes.
    /// </summary>
    public class MainSplitContainer : SplitContainer
    {
        public const int VIEW_MIN_WIDTH = 260;
        public const int LIST_MIN_WIDTH = 0;
        public const int VIEW_MIN_HEIGHT = 200;
        public const int LIST_MIN_HEIGHT = 0;

        private MainForm m_mainForm;
        private Options m_options;
        CoreLib m_core;

        private ResultsListView m_resultsListView;
        private ResultsPreviewContainer m_resultsPreviewContainer;

        private ThumbnailGroupTable m_thumbnailGroupTable;
        private ThumbnailPreview m_thumbnailPreview;
        private ThumbnailPreviewContextMenu m_thumbnailPreviewContextMenu;

        bool m_setOrientationNow = false;
        bool m_atLeastOneTimeSetOrientation = false;
        private bool m_settingSplitterDistance = false;

        public ResultsListView resultsListView { get { return m_resultsListView; } }

        public delegate void UpdateResultsHandler();
        public event UpdateResultsHandler OnUpdateResults;

        public delegate void CurrentResultChangedHandler();
        public event CurrentResultChangedHandler OnCurrentResultChanged;

        public delegate void SelectedResultsChangedHandler();
        public event SelectedResultsChangedHandler OnSelectedResultsChanged;

        public MainSplitContainer(CoreLib core, Options options, CoreOptions coreOptions, MainForm mainForm)
        {
            m_mainForm = mainForm;
            m_core = core;
            m_options = options;

            m_resultsListView = new ResultsListView(m_core, m_options, coreOptions, this);
            // A manual header resize switches off header auto-fit. The view
            // already records each changed width; this controller preserves
            // that choice before the next table refresh or application restart.
            new ResultColumnWidthPersistence(m_resultsListView, m_options.resultsOptions);
            m_resultsPreviewContainer = new ResultsPreviewContainer(m_core, m_options, coreOptions, this);

            //m_resultsListView.UpdateResults();

            m_thumbnailGroupTable = new ThumbnailGroupTable(m_core, m_options, this);
            m_thumbnailPreview = new ThumbnailPreview(m_core, m_options, this);
            m_thumbnailPreviewContextMenu = new ThumbnailPreviewContextMenu(m_core, m_options, m_thumbnailPreview, m_thumbnailGroupTable);
            m_thumbnailPreview.ContextMenuStrip = m_thumbnailPreviewContextMenu;
            m_thumbnailGroupTable.OnCurrentThumbnailChanged += m_thumbnailPreview.SetThumbnail;

            //m_thumbnailGroupTable.UpdateGroups();

            InitializeComponents();

            m_options.resultsOptions.OnViewModeChange += new ResultsOptions.ViewModeChangeHandler(SetViewMode);
            SplitterMoved += new SplitterEventHandler(OnSplitterPositionChanged);
            Resize += new EventHandler(OnSizeChanged);
        }

        private int ScaleForDpi(int logicalPixels)
        {
            if (logicalPixels <= 0)
                return 0;
            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        private void InitializeComponents()
        {
            BorderStyle = ThemeColors.SplitContainerBorder;
            BackColor = ThemeColors.CellSeparator;
            Dock = DockStyle.Fill;
            Location = new Point(0, 0);
            SplitterWidth = ScaleForDpi(6);
            FixedPanel = FixedPanel.Panel1;
            IsSplitterFixed = false;
            Size = new Size(VIEW_MIN_WIDTH + LIST_MIN_WIDTH, VIEW_MIN_HEIGHT + LIST_MIN_HEIGHT + SplitterWidth);
            Panel1.BackColor = ThemeColors.SurfaceBackground;
            Panel2.BackColor = ThemeColors.SurfaceBackground;
            Orientation = Orientation.Vertical;
            UpdatePanelMinimums();
            SplitterDistance = Panel1MinSize;
        }

        public void SetViewMode(ResultsOptions.ViewMode viewMode)
        {
            // The hidden thumbnail table can keep warming images through the
            // native CoreLib API. Stop and join that worker before switching to
            // the result-table mode, where another core operation may begin.
            if (viewMode != ResultsOptions.ViewMode.GroupedThumbnails)
                m_thumbnailGroupTable.UpdateThumbnailsStop();

            Panel2.Controls.Clear();
            Panel1.Controls.Clear();
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Panel2.Controls.Add(m_resultsListView);
                Panel1.Controls.Add(m_resultsPreviewContainer);
            }
            if (viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                Panel2.Controls.Add(m_thumbnailGroupTable);
                Panel1.Controls.Add(m_thumbnailPreview);
            }

            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                Panel1MinSize = 0;
                Panel2MinSize = 0;
                m_setOrientationNow = true;
                Orientation = Orientation.Vertical;
                m_setOrientationNow = false;
                SetSplitterDistance();
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Panel1MinSize = 0;
                Panel2MinSize = 0;
                m_setOrientationNow = true;
                Orientation = Orientation.Horizontal;
                m_setOrientationNow = false;
                SetSplitterDistance();
            }

            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_resultsPreviewContainer.SetViewMode(viewMode);
                m_resultsListView.SetViewMode(viewMode);
            }

            m_atLeastOneTimeSetOrientation = true;
            UpdateResults();
        }

        private void OnSplitterPositionChanged(Object sender, SplitterEventArgs e)
        {
            // Programmatic resizes (startup, DPI and window-size changes) must
            // not be mistaken for a user preference and saved as a fixed width.
            if (!m_setOrientationNow && !m_settingSplitterDistance && m_atLeastOneTimeSetOrientation)
                GetSplitterDistance();
        }

        private void OnSizeChanged(object sender, System.EventArgs e)
        {
            if (m_atLeastOneTimeSetOrientation)
                SetSplitterDistance();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            SplitterWidth = ScaleForDpi(6);

            UpdatePanelMinimums();

            if (m_atLeastOneTimeSetOrientation)
                SetSplitterDistance();
        }

        private void UpdatePanelMinimums()
        {
            bool vertical = Orientation == Orientation.Vertical;
            int extent = GetLayoutExtent(vertical);
            int available = Math.Max(0, extent - SplitterWidth);
            int firstMinimum = ScaleForDpi(vertical ? VIEW_MIN_WIDTH : VIEW_MIN_HEIGHT);
            int secondMinimum = ScaleForDpi(vertical ? LIST_MIN_WIDTH : LIST_MIN_HEIGHT);
            int panel1Minimum = Math.Min(firstMinimum, available);
            int panel2Minimum = Math.Min(secondMinimum, Math.Max(0, available - panel1Minimum));

            Panel1MinSize = panel1Minimum;
            Panel2MinSize = panel2Minimum;
        }

        /// <summary>
        /// The extent the framework validates SplitterDistance against. Taking
        /// the smaller of the outer and client sizes keeps every calculation
        /// inside what SplitContainer will accept, whatever the border style.
        /// </summary>
        private int GetLayoutExtent(bool vertical)
        {
            return vertical ? Math.Min(Width, ClientSize.Width) : Math.Min(Height, ClientSize.Height);
        }

        private void SetSplitterDistance()
        {
            UpdatePanelMinimums();
            ResultsOptions options = m_options.resultsOptions;
            bool vertical = options.viewMode == ResultsOptions.ViewMode.VerticalPairTable ||
                options.viewMode == ResultsOptions.ViewMode.GroupedThumbnails;
            bool horizontal = options.viewMode == ResultsOptions.ViewMode.HorizontalPairTable;
            if (!vertical && !horizontal)
                return;

            // The view mode can change before the control's Orientation does
            // (for example when a resize arrives mid-switch). Sizing the wrong
            // axis would request a distance larger than the control allows, so
            // wait: SetViewMode applies the split again once Orientation matches.
            if (vertical != (Orientation == Orientation.Vertical))
                return;

            int extent = GetLayoutExtent(vertical);
            int firstMinimum = ScaleForDpi(vertical ? VIEW_MIN_WIDTH : VIEW_MIN_HEIGHT);
            int secondMinimum = ScaleForDpi(vertical ? LIST_MIN_WIDTH : LIST_MIN_HEIGHT);
            int available = Math.Max(0, extent - SplitterWidth);
            int lower = Math.Min(firstMinimum, available);
            int upper = Math.Max(lower, available - secondMinimum);

            // Too small to hold the splitter itself (e.g. a minimized window):
            // there is nothing valid to set, and the next real resize retries.
            if (available <= 0)
                return;

            int requested;
            if (vertical)
                requested = m_mainForm.WindowState == FormWindowState.Maximized
                    ? options.splitterDistanceVerticalMaximized
                    : options.splitterDistanceVerticalNormal;
            else
                requested = m_mainForm.WindowState == FormWindowState.Maximized
                    ? options.splitterDistanceHorizontalMaximized
                    : options.splitterDistanceHorizontalNormal;

            if (requested <= 0)
                requested = lower;

            // Older profiles store VIEW_MIN_WIDTH (260 logical pixels) as the
            // initial splitter position. Treat that legacy default as a ratio,
            // not as a user-customized width: preview 40%, result columns 60%.
            // Any saved position larger than the minimum remains untouched.
            if (vertical && requested <= lower)
                requested = (int)Math.Round(available * 0.4);

            int safeDistance = Math.Max(lower, Math.Min(upper, requested));
            if (safeDistance != SplitterDistance && safeDistance >= 0 && safeDistance <= available)
            {
                m_settingSplitterDistance = true;
                try
                {
                    SplitterDistance = safeDistance;
                }
                catch (InvalidOperationException)
                {
                    // The framework rejected a transient size during a resize
                    // storm. A layout glitch must never crash the application;
                    // the next resize computes a valid distance again.
                }
                catch (ArgumentOutOfRangeException)
                {
                }
                finally
                {
                    m_settingSplitterDistance = false;
                }
            }
        }

        /// <summary>
        /// Puts the splitter back where it was (e.g. after a search dialog),
        /// never outside what the current size allows.
        /// </summary>
        public void RestoreSplitterDistance(Orientation orientation, int distance)
        {
            if (!m_atLeastOneTimeSetOrientation || Orientation != orientation || distance < 0 || distance == SplitterDistance)
                return;

            int available = Math.Max(0, GetLayoutExtent(orientation == Orientation.Vertical) - SplitterWidth);
            int safeDistance = Math.Max(Panel1MinSize, Math.Min(available - Panel2MinSize, distance));
            if (safeDistance < 0 || safeDistance == SplitterDistance)
                return;

            m_settingSplitterDistance = true;
            try
            {
                SplitterDistance = safeDistance;
            }
            catch (InvalidOperationException)
            {
            }
            catch (ArgumentOutOfRangeException)
            {
            }
            finally
            {
                m_settingSplitterDistance = false;
            }
        }

        private void GetSplitterDistance()
        {
            ResultsOptions options = m_options.resultsOptions;
            if (options.viewMode == ResultsOptions.ViewMode.VerticalPairTable || options.viewMode == ResultsOptions.ViewMode.GroupedThumbnails)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                    options.splitterDistanceVerticalMaximized = SplitterDistance;
                if (m_mainForm.WindowState == FormWindowState.Normal)
                    options.splitterDistanceVerticalNormal = SplitterDistance;
            }
            if (options.viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                if (m_mainForm.WindowState == FormWindowState.Maximized)
                    options.splitterDistanceHorizontalMaximized = SplitterDistance;
                if (m_mainForm.WindowState == FormWindowState.Normal)
                    options.splitterDistanceHorizontalNormal = SplitterDistance;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (m_options.resultsOptions.IsPairTableView())
                m_resultsListView.SetKeyDownEvent(e);
        }

        public void UpdateResults()
        {
            if (m_options.resultsOptions.IsPairTableView())
            {
                if (m_resultsListView != null)
                    m_resultsListView.UpdateResults();
            }
            else
            {
                if (m_thumbnailGroupTable != null)
                    m_thumbnailGroupTable.UpdateGroups();
            }
            if (OnUpdateResults != null)
                OnUpdateResults();
        }

        public void ClearResults()
        {
            if (m_options.resultsOptions.IsPairTableView())
            {
                if (m_resultsListView != null)
                    m_resultsListView.ClearResults();
            }
            else
            {
                if (m_thumbnailGroupTable != null)
                    m_thumbnailGroupTable.ClearGroups();
            }
            if (OnUpdateResults != null)
                OnUpdateResults();
            CurrentResultChanged();
        }

        public void CurrentResultChanged()
        {
            if (OnCurrentResultChanged != null)
                OnCurrentResultChanged();
        }

        public void SelectedResultsChanged()
        {
            if (OnSelectedResultsChanged != null)
                OnSelectedResultsChanged();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_options.resultsOptions.OnViewModeChange -= new ResultsOptions.ViewModeChangeHandler(SetViewMode);
                SplitterMoved -= new SplitterEventHandler(OnSplitterPositionChanged);
                Resize -= new EventHandler(OnSizeChanged);

                // Controls are detached when the user switches between the
                // table and thumbnail views. Release every owned view explicitly,
                // not only the controls still attached to Panel1 and Panel2.
                Panel1.Controls.Clear();
                Panel2.Controls.Clear();

                if (m_thumbnailGroupTable != null)
                {
                    m_thumbnailGroupTable.OnCurrentThumbnailChanged -= m_thumbnailPreview.SetThumbnail;
                    m_thumbnailGroupTable.UpdateThumbnailsStop();
                }

                if (m_thumbnailPreview != null)
                    m_thumbnailPreview.ContextMenuStrip = null;

                if (m_thumbnailPreviewContextMenu != null)
                {
                    m_thumbnailPreviewContextMenu.Dispose();
                    m_thumbnailPreviewContextMenu = null;
                }

                if (m_thumbnailPreview != null)
                {
                    m_thumbnailPreview.Dispose();
                    m_thumbnailPreview = null;
                }
                if (m_thumbnailGroupTable != null)
                {
                    m_thumbnailGroupTable.Dispose();
                    m_thumbnailGroupTable = null;
                }
                if (m_resultsPreviewContainer != null)
                {
                    m_resultsPreviewContainer.Dispose();
                    m_resultsPreviewContainer = null;
                }
                if (m_resultsListView != null)
                {
                    m_resultsListView.Dispose();
                    m_resultsListView = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}

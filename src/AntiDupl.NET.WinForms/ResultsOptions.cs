/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2018 Borisov Dmitry.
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
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.IO;

using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Setting for table out (ListView).
    /// Óñòàíîâêè äëÿ òàáëèöû âûâîäà.
    /// </summary>
    public class ResultsOptions
    {
        private const int DEFAULT_THUMBNAIL_WIDTH_MAX = 128;
        private const int DEFAULT_THUMBNAIL_HEIGHT_MAX = 128;
        private const int MINIMUM_COLUMN_WIDTH = 32;
        private const int MAXIMUM_COLUMN_WIDTH = 4096;

        public enum ViewMode
        {
            VerticalPairTable,
            HorizontalPairTable,
            GroupedThumbnails
        }

        public delegate void ViewModeChangeHandler(ViewMode viewMode);
        public event ViewModeChangeHandler OnViewModeChange;
        private ViewMode m_viewMode = ViewMode.VerticalPairTable;
        public ViewMode viewMode
        {
            get
            {
                return m_viewMode;
            }
            set
            {
                if (m_viewMode != value)
                {
                    m_viewMode = value;
                    if (OnViewModeChange != null)
                        OnViewModeChange(m_viewMode);
                }
            }
        }

        public bool IsPairTableView()
        {
            return (m_viewMode == ViewMode.VerticalPairTable || m_viewMode == ViewMode.HorizontalPairTable);
        }

        public delegate void ImageViewChangeHandler();
        public event ImageViewChangeHandler OnImageViewChange;
        private bool m_stretchSmallImages = false;
        public bool StretchSmallImages
        {
            get
            {
                return m_stretchSmallImages;
            }
            set
            {
                if (m_stretchSmallImages != value)
                {
                    m_stretchSmallImages = value;
                    if (OnImageViewChange != null)
                        OnImageViewChange();
                }
            }
        }
        private bool m_proportionalImageSize = true;
        public bool ProportionalImageSize
        {
            get
            {
                return m_proportionalImageSize;
            }
            set
            {
                if (m_proportionalImageSize != value)
                {
                    m_proportionalImageSize = value;
                    if (OnImageViewChange != null)
                        OnImageViewChange();
                }
            }
        }

        private bool m_alignImagesToDivider = false;
        public bool AlignImagesToDivider
        {
            get
            {
                return m_alignImagesToDivider;
            }
            set
            {
                if (m_alignImagesToDivider != value)
                {
                    m_alignImagesToDivider = value;
                    if (OnImageViewChange != null)
                        OnImageViewChange();
                }
            }
        }

        public delegate void HighlightDifferenceChangeHandler();
        public event HighlightDifferenceChangeHandler OnHighlightDifferenceChange;
        public void RaiseEventOnHighlightDifferenceChange()
        {
            if (OnHighlightDifferenceChange != null)
                OnHighlightDifferenceChange();
        }

        private bool m_highlightDifference = false;
        public bool HighlightDifference
        {
            get
            {
                return m_highlightDifference;
            }
            set
            {
                if (m_highlightDifference != value)
                {
                    m_highlightDifference = value;
                }
            }
        }

        private float m_differenceThreshold = 99.90F;
        public float DifferenceThreshold
        {
            get
            {
                return m_differenceThreshold;
            }
            set
            {
                if (m_differenceThreshold != value)
                {
                    m_differenceThreshold = value;
                }
            }
        }


        private bool m_notHighlightIfFragmentsMoreThan = true;
        public bool NotHighlightIfFragmentsMoreThan
        {
            get
            {
                return m_notHighlightIfFragmentsMoreThan;
            }
            set
            {
                if (m_notHighlightIfFragmentsMoreThan != value)
                {
                    m_notHighlightIfFragmentsMoreThan = value;
                }
            }
        }

        private int m_notHighlightMaxFragments = 32;
        public int NotHighlightMaxFragments
        {
            get
            {
                return m_notHighlightMaxFragments;
            }
            set
            {
                if (m_notHighlightMaxFragments != value)
                {
                    m_notHighlightMaxFragments = value;
                }
            }
        }

        private bool m_highlightAllDifferences = true;
        public bool HighlightAllDifferences
        {
            get
            {
                return m_highlightAllDifferences;
            }
            set
            {
                if (m_highlightAllDifferences != value)
                {
                    m_highlightAllDifferences = value;
                }
            }
        }

        private int m_maxFragmentsForHighlight = 10;
        public int MaxFragmentsForHighlight
        {
            get
            {
                return m_maxFragmentsForHighlight;
            }
            set
            {
                if (m_maxFragmentsForHighlight != value)
                {
                    m_maxFragmentsForHighlight = value;
                }
            }
        }

        private int m_amountOfFragmentsOnX = 16;
        public int AmountOfFragmentsOnX
        {
            get
            {
                return m_amountOfFragmentsOnX;
            }
            set
            {
                if (m_amountOfFragmentsOnX != value)
                {
                    m_amountOfFragmentsOnX = value;
                }
            }
        }

        private int m_amountOfFragmentsOnY = 16;
        public int AmountOfFragmentsOnY
        {
            get
            {
                return m_amountOfFragmentsOnY;
            }
            set
            {
                if (m_amountOfFragmentsOnY != value)
                {
                    m_amountOfFragmentsOnY = value;
                }
            }
        }

        private int m_normalizedSizeOfImage = 512;
        public int NormalizedSizeOfImage
        {
            get
            {
                return m_normalizedSizeOfImage;
            }
            set
            {
                if (m_normalizedSizeOfImage != value)
                {
                    m_normalizedSizeOfImage = value;
                }
            }
        }

        private int m_penThickness = 2;
        public int HoverZoomPercent
        {
            get { return m_hoverZoomPercent; }
            set { m_hoverZoomPercent = value; }
        }
        private int m_hoverZoomPercent = 200;

        private bool m_hoverZoomEnabled = true;
        public bool HoverZoomEnabled
        {
            get { return m_hoverZoomEnabled; }
            set { m_hoverZoomEnabled = value; }
        }

        private int m_hoverZoomWidth = 480;
        public int HoverZoomWidth
        {
            get { return m_hoverZoomWidth; }
            set { m_hoverZoomWidth = value; }
        }

        private int m_hoverZoomHeight = 360;
        public int HoverZoomHeight
        {
            get { return m_hoverZoomHeight; }
            set { m_hoverZoomHeight = value; }
        }

        private int m_hoverZoomDelay = 350;
        public int HoverZoomDelay
        {
            get { return m_hoverZoomDelay; }
            set { m_hoverZoomDelay = value; }
        }

        public int PenThickness
        {
            get
            {
                return m_penThickness;
            }
            set
            {
                if (m_penThickness != value)
                {
                    m_penThickness = value;
                }
            }
        }


        private bool m_showNeighboursImages = false;
        public bool ShowNeighboursImages
        {
            get
            {
                return m_showNeighboursImages;
            }
            set
            {
                if (m_showNeighboursImages != value)
                {
                    m_showNeighboursImages = value;
                    if (OnImageViewChange != null)
                        OnImageViewChange();
                }
            }
        }

        public struct ColumnOptions
        {
            public bool visible;
            public int width;
            public int order;
        };
        public ColumnOptions[] columnOptionsVertical;
        public ColumnOptions[] columnOptionsHorizontal;

        /// <summary>
        /// Automatically size table columns to their header text. When disabled,
        /// the per-column widths remain user-resizable and are persisted.
        /// </summary>
        public bool AutoFitColumnHeaders { get; set; } = true;

        public int sortTypeDefault;
        public bool increasingDefault;

        public int splitterDistanceVerticalMaximized;
        public int splitterDistanceVerticalNormal;
        public int splitterDistanceHorizontalMaximized;
        public int splitterDistanceHorizontalNormal;

        public System.Drawing.Size thumbnailSizeMax = new System.Drawing.Size(DEFAULT_THUMBNAIL_WIDTH_MAX, DEFAULT_THUMBNAIL_HEIGHT_MAX);

        public ResultsOptions Clone()
        {
            return new ResultsOptions(this);
        }

        /// <summary>
        /// Copies all settings; event subscriptions stay with the original.
        /// </summary>
        public ResultsOptions(ResultsOptions options)
        {
            columnOptionsVertical = new ColumnOptions[(int)ResultsListView.ColumnsTypeVertical.Size];
            for (int i = 0; i < columnOptionsVertical.Length; i++)
                columnOptionsVertical[i] = options.columnOptionsVertical[i];
            columnOptionsHorizontal = new ColumnOptions[(int)ResultsListView.ColumnsTypeHorizontal.Size];
            for (int i = 0; i < columnOptionsHorizontal.Length; i++)
                columnOptionsHorizontal[i] = options.columnOptionsHorizontal[i];
            sortTypeDefault = options.sortTypeDefault;
            increasingDefault = options.increasingDefault;
            splitterDistanceVerticalMaximized = options.splitterDistanceVerticalMaximized;
            splitterDistanceVerticalNormal = options.splitterDistanceVerticalNormal;
            splitterDistanceHorizontalMaximized = options.splitterDistanceHorizontalMaximized;
            splitterDistanceHorizontalNormal = options.splitterDistanceHorizontalNormal;
            thumbnailSizeMax = options.thumbnailSizeMax;
            AutoFitColumnHeaders = options.AutoFitColumnHeaders;

            m_viewMode = options.m_viewMode;
            m_stretchSmallImages = options.m_stretchSmallImages;
            m_proportionalImageSize = options.m_proportionalImageSize;
            m_alignImagesToDivider = options.m_alignImagesToDivider;
            m_showNeighboursImages = options.m_showNeighboursImages;
            m_hoverZoomPercent = options.m_hoverZoomPercent;
            m_hoverZoomEnabled = options.m_hoverZoomEnabled;
            m_hoverZoomWidth = options.m_hoverZoomWidth;
            m_hoverZoomHeight = options.m_hoverZoomHeight;
            m_hoverZoomDelay = options.m_hoverZoomDelay;

            options.CopyHighlightTo(this);
        }

        /// <summary>
        /// Copies the difference-highlighting settings without raising events.
        /// </summary>
        public void CopyHighlightTo(ResultsOptions options)
        {
            options.m_highlightDifference = m_highlightDifference;
            options.m_differenceThreshold = m_differenceThreshold;
            options.m_notHighlightIfFragmentsMoreThan = m_notHighlightIfFragmentsMoreThan;
            options.m_notHighlightMaxFragments = m_notHighlightMaxFragments;
            options.m_highlightAllDifferences = m_highlightAllDifferences;
            options.m_maxFragmentsForHighlight = m_maxFragmentsForHighlight;
            options.m_amountOfFragmentsOnX = m_amountOfFragmentsOnX;
            options.m_amountOfFragmentsOnY = m_amountOfFragmentsOnY;
            options.m_normalizedSizeOfImage = m_normalizedSizeOfImage;
            options.m_penThickness = m_penThickness;
        }

        public ResultsOptions()
        {
            columnOptionsVertical = new ColumnOptions[(int)ResultsListView.ColumnsTypeVertical.Size];
            columnOptionsHorizontal = new ColumnOptions[(int)ResultsListView.ColumnsTypeHorizontal.Size];
            SetDefault();
        }

        public void CopyTo(ref ResultsOptions options)
        {
            for (int i = 0; i < columnOptionsVertical.Length; i++)
                options.columnOptionsVertical[i] = columnOptionsVertical[i];
            for (int i = 0; i < columnOptionsHorizontal.Length; i++)
                options.columnOptionsHorizontal[i] = columnOptionsHorizontal[i];
            options.sortTypeDefault = sortTypeDefault;
            options.increasingDefault = increasingDefault;
            options.splitterDistanceVerticalMaximized = splitterDistanceVerticalMaximized;
            options.splitterDistanceVerticalNormal = splitterDistanceVerticalNormal;
            options.splitterDistanceHorizontalMaximized = splitterDistanceHorizontalMaximized;
            options.splitterDistanceHorizontalNormal = splitterDistanceHorizontalNormal;
            options.thumbnailSizeMax = thumbnailSizeMax;
            options.AutoFitColumnHeaders = AutoFitColumnHeaders;
            options.m_hoverZoomPercent = m_hoverZoomPercent;
            options.m_hoverZoomEnabled = m_hoverZoomEnabled;
            options.m_hoverZoomWidth = m_hoverZoomWidth;
            options.m_hoverZoomHeight = m_hoverZoomHeight;
            options.m_hoverZoomDelay = m_hoverZoomDelay;
        }

        public bool Equals(ResultsOptions options)
        {
            for (int i = 0; i < columnOptionsVertical.Length; i++)
                if (!Equals(columnOptionsVertical[i], options.columnOptionsVertical[i]))
                    return false;
            for (int i = 0; i < columnOptionsHorizontal.Length; i++)
                if (!Equals(columnOptionsHorizontal[i], options.columnOptionsHorizontal[i]))
                    return false;
            if (sortTypeDefault != options.sortTypeDefault)
                return false;
            if (increasingDefault != options.increasingDefault)
                return false;
            if (splitterDistanceVerticalMaximized != options.splitterDistanceVerticalMaximized)
                return false;
            if (splitterDistanceVerticalNormal != options.splitterDistanceVerticalNormal)
                return false;
            if (splitterDistanceHorizontalMaximized != options.splitterDistanceHorizontalMaximized)
                return false;
            if (splitterDistanceHorizontalNormal != options.splitterDistanceHorizontalNormal)
                return false;
            if (thumbnailSizeMax != options.thumbnailSizeMax)
                return false;
            if (AutoFitColumnHeaders != options.AutoFitColumnHeaders)
                return false;
            if (m_hoverZoomPercent != options.m_hoverZoomPercent)
                return false;
            if (m_hoverZoomEnabled != options.m_hoverZoomEnabled)
                return false;
            if (m_hoverZoomWidth != options.m_hoverZoomWidth)
                return false;
            if (m_hoverZoomHeight != options.m_hoverZoomHeight)
                return false;
            if (m_hoverZoomDelay != options.m_hoverZoomDelay)
                return false;

            return true;
        }

        public void SetDefault()
        {
            sortTypeDefault = (int)CoreDll.SortType.ByDifference;
            increasingDefault = true;

            splitterDistanceVerticalMaximized = MainSplitContainer.VIEW_MIN_WIDTH;
            splitterDistanceVerticalNormal = MainSplitContainer.VIEW_MIN_WIDTH;
            splitterDistanceHorizontalMaximized = MainSplitContainer.VIEW_MIN_HEIGHT;
            splitterDistanceHorizontalNormal = MainSplitContainer.VIEW_MIN_HEIGHT;

            thumbnailSizeMax = new System.Drawing.Size(DEFAULT_THUMBNAIL_WIDTH_MAX, DEFAULT_THUMBNAIL_HEIGHT_MAX);
            AutoFitColumnHeaders = true;
            m_hoverZoomPercent = 200;
            m_hoverZoomEnabled = true;
            m_hoverZoomWidth = 480;
            m_hoverZoomHeight = 360;
            m_hoverZoomDelay = 350;

            m_viewMode = ViewMode.VerticalPairTable;

            SetDefaultVerticalColumns();
            SetDefaultHorizontalColumns();
        }

        public void Check()
        {
            if (m_hoverZoomPercent != 100 && m_hoverZoomPercent != 150 &&
                m_hoverZoomPercent != 200 && m_hoverZoomPercent != 300 &&
                m_hoverZoomPercent != 400 && m_hoverZoomPercent != 600 &&
                m_hoverZoomPercent != 800)
                m_hoverZoomPercent = 200;

            if (m_hoverZoomWidth < 240 || m_hoverZoomWidth > 1200)
                m_hoverZoomWidth = 480;
            if (m_hoverZoomHeight < 180 || m_hoverZoomHeight > 900)
                m_hoverZoomHeight = 360;
            if (m_hoverZoomDelay != 0 && m_hoverZoomDelay != 100 &&
                m_hoverZoomDelay != 200 && m_hoverZoomDelay != 350 &&
                m_hoverZoomDelay != 500)
                m_hoverZoomDelay = 350;

            // A settings file may contain null, undersized, oversized, or
            // malformed column arrays. Rebuild them from known defaults while
            // preserving every usable saved entry.
            ResultsOptions defaults = new ResultsOptions();
            columnOptionsVertical = NormalizeColumnOptions(columnOptionsVertical, defaults.columnOptionsVertical);
            columnOptionsHorizontal = NormalizeColumnOptions(columnOptionsHorizontal, defaults.columnOptionsHorizontal);
        }

        private static ColumnOptions[] NormalizeColumnOptions(ColumnOptions[] saved, ColumnOptions[] defaults)
        {
            int count = defaults.Length;
            ColumnOptions[] normalized = new ColumnOptions[count];
            List<int> orderedIndices = new List<int>(count);
            List<int> missingIndices = new List<int>();

            for (int i = 0; i < count; ++i)
            {
                if (saved == null || i >= saved.Length || saved[i].width <= 0)
                {
                    // Width zero is never a valid DataGridView column width.
                    // Older profiles also left GroupSize and the horizontal
                    // filename columns uninitialized. Treat those as newly
                    // inserted columns, rather than letting their default
                    // DisplayIndex collide with an existing saved column.
                    normalized[i] = defaults[i];
                    missingIndices.Add(i);
                    continue;
                }

                ColumnOptions option = saved[i];
                option.width = Math.Max(MINIMUM_COLUMN_WIDTH, Math.Min(MAXIMUM_COLUMN_WIDTH, option.width));
                normalized[i] = option;
                orderedIndices.Add(i);
            }

            // Preserve the relative order of every usable saved column. This
            // also repairs duplicate, negative, or out-of-range DisplayIndex
            // values deterministically, with original column identity as the
            // tie-breaker.
            orderedIndices.Sort((left, right) =>
            {
                int orderComparison = normalized[left].order.CompareTo(normalized[right].order);
                return orderComparison != 0 ? orderComparison : left.CompareTo(right);
            });

            // Insert columns absent from an older or damaged profile at their
            // canonical positions. Inserting in ascending default order keeps
            // old user-defined relative ordering while placing newly added
            // fields next to the appropriate filename/metadata columns.
            missingIndices.Sort((left, right) => defaults[left].order.CompareTo(defaults[right].order));
            foreach (int columnIndex in missingIndices)
            {
                int insertionIndex = Math.Max(0, Math.Min(defaults[columnIndex].order, orderedIndices.Count));
                orderedIndices.Insert(insertionIndex, columnIndex);
            }

            for (int displayIndex = 0; displayIndex < orderedIndices.Count; ++displayIndex)
            {
                int columnIndex = orderedIndices[displayIndex];
                ColumnOptions option = normalized[columnIndex];
                option.order = displayIndex;
                normalized[columnIndex] = option;
            }

            return normalized;
        }

        private void SetDefaultVerticalColumns()
        {
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Type].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Type].width = 35;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Type].order = 0;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Group].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Group].width = 40;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Group].order = 1;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.GroupSize].visible = false;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.GroupSize].width = 40;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.GroupSize].order = 2;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Difference].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Difference].width = 40;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Difference].order = 3;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Defect].visible = false;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Defect].width = 25;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Defect].order = 4;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Transform].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Transform].width = 35;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Transform].order = 5;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Hint].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Hint].width = 30;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Hint].order = 6;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileName].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileName].width = 100;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileName].order = 7;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileDirectory].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileDirectory].width = 230;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileDirectory].order = 8;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageSize].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageSize].width = 70;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageSize].order = 9;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageType].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageType].width = 40;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.ImageType].order = 10;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blockiness].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blockiness].width = 55;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blockiness].order = 11;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blurring].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blurring].width = 55;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.Blurring].order = 12;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileSize].visible = true;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileSize].width = 55;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileSize].order = 13;

            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileTime].visible = false;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileTime].width = 115;
            columnOptionsVertical[(int)ResultsListView.ColumnsTypeVertical.FileTime].order = 14;
        }

        private void SetDefaultHorizontalColumns()
        {
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Type].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Type].width = 35;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Type].order = 0;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Group].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Group].width = 40;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Group].order = 1;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize].visible = false;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize].width = 40;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize].order = 2;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Difference].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Difference].width = 40;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Difference].order = 3;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Defect].visible = false;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Defect].width = 25;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Defect].order = 4;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Transform].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Transform].width = 35;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Transform].order = 5;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Hint].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Hint].width = 30;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.Hint].order = 6;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName].width = 130;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName].order = 7;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory].width = 230;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory].order = 8;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize].width = 70;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize].order = 9;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType].width = 40;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType].order = 10;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness].order = 11;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring].order = 12;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize].order = 13;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime].visible = false;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime].width = 115;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime].order = 14;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName].width = 130;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName].order = 15;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory].width = 230;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory].order = 16;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize].width = 70;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize].order = 17;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType].width = 40;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType].order = 18;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness].order = 19;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring].order = 20;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize].visible = true;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize].width = 55;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize].order = 21;

            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime].visible = false;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime].width = 115;
            columnOptionsHorizontal[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime].order = 22;
        }

    }
}

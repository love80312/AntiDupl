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
using System.Collections.Generic;
using System.Drawing;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// A line segment on the external contour of one or more joined difference cells.
    /// </summary>
    public struct DifferenceBoundarySegment
    {
        /// <summary>Gets the start point of the contour segment.</summary>
        public Point Start { get; private set; }

        /// <summary>Gets the end point of the contour segment.</summary>
        public Point End { get; private set; }

        /// <summary>Creates a contour segment between two bitmap coordinates.</summary>
        /// <param name="start">The segment start point.</param>
        /// <param name="end">The segment end point.</param>
        public DifferenceBoundarySegment(Point start, Point end)
        {
            Start = start;
            End = end;
        }
    }

    /// <summary>
    /// Groups highlighted fragments without changing the image-comparison result.
    /// Four-neighbour cells always join. Diagonal cells join only when the actual
    /// pixel-difference mask contains a four-connected path around their corner.
    /// </summary>
    public static class DifferenceRegionMerger
    {
        private const long MaxDifferenceMaskPixels = 16L * 1024L * 1024L;

        /// <summary>
        /// Builds a one-byte-per-pixel continuity mask from the same grayscale samples
        /// used by the preview marker. The similarity threshold is translated to the
        /// smallest integer pixel delta that exceeds the corresponding MSE limit.
        /// </summary>
        /// <param name="firstFragments">Grayscale fragments from the first image.</param>
        /// <param name="secondFragments">Grayscale fragments from the second image.</param>
        /// <param name="fragmentRectangles">Normalized image rectangles for the fragments.</param>
        /// <param name="imageWidth">Width of the normalized image.</param>
        /// <param name="imageHeight">Height of the normalized image.</param>
        /// <param name="similarityThreshold">The existing preview similarity threshold.</param>
        /// <param name="cancelRequested">Optional callback checked while the mask is built.</param>
        /// <returns>A byte-per-pixel difference mask, or null when input is invalid or cancelled.</returns>
        public static byte[] BuildDifferencePixelMask(
            byte[][] firstFragments,
            byte[][] secondFragments,
            Rectangle[] fragmentRectangles,
            int imageWidth,
            int imageHeight,
            float similarityThreshold,
            Func<bool> cancelRequested = null)
        {
            if (firstFragments == null || secondFragments == null || fragmentRectangles == null ||
                firstFragments.Length == 0 || firstFragments.Length != secondFragments.Length ||
                firstFragments.Length != fragmentRectangles.Length ||
                imageWidth <= 0 || imageHeight <= 0)
                return null;

            long pixelCount = (long)imageWidth * imageHeight;
            if (pixelCount <= 0 || pixelCount > MaxDifferenceMaskPixels)
                return null;

            byte[] mask = new byte[(int)pixelCount];
            int minimumPixelDelta = GetMinimumPixelDelta(similarityThreshold);
            if (minimumPixelDelta > 255)
                return mask;

            for (int fragmentIndex = 0; fragmentIndex < fragmentRectangles.Length; ++fragmentIndex)
            {
                if (cancelRequested != null && cancelRequested())
                    return null;

                Rectangle rectangle = fragmentRectangles[fragmentIndex];
                if (rectangle.Width <= 0 || rectangle.Height <= 0 || rectangle.X < 0 || rectangle.Y < 0 ||
                    rectangle.Right > imageWidth || rectangle.Bottom > imageHeight)
                    return null;

                long expectedLength = (long)rectangle.Width * rectangle.Height;
                byte[] first = firstFragments[fragmentIndex];
                byte[] second = secondFragments[fragmentIndex];
                if (expectedLength <= 0 || expectedLength > int.MaxValue ||
                    first == null || second == null || first.Length != expectedLength || second.Length != expectedLength)
                    return null;

                int sourceIndex = 0;
                for (int y = 0; y < rectangle.Height; ++y)
                {
                    if (cancelRequested != null && cancelRequested())
                        return null;

                    int destinationIndex = (rectangle.Y + y) * imageWidth + rectangle.X;
                    for (int x = 0; x < rectangle.Width; ++x)
                    {
                        int delta = Math.Abs((int)first[sourceIndex] - (int)second[sourceIndex]);
                        if (delta >= minimumPixelDelta)
                            mask[destinationIndex + x] = 1;
                        ++sourceIndex;
                    }
                }
            }

            return mask;
        }

        /// <summary>
        /// Returns connected groups of marked fragment indices. Fragment indices are
        /// row-major (y * fragmentCountX + x). A null pixel mask disables diagonal joins.
        /// </summary>
        /// <param name="markedFragments">The per-cell marker decisions from the existing preview metric.</param>
        /// <param name="differencePixelMask">Pixel-level continuity data, or null to disable diagonal joins.</param>
        /// <param name="imageWidth">Width of the normalized image.</param>
        /// <param name="imageHeight">Height of the normalized image.</param>
        /// <param name="fragmentCountX">Number of fragments across the image.</param>
        /// <param name="fragmentCountY">Number of fragments down the image.</param>
        /// <param name="fragmentWidth">Normalized width of each fragment.</param>
        /// <param name="fragmentHeight">Normalized height of each fragment.</param>
        /// <param name="cornerSearchRadius">Pixel radius used for diagonal continuity checks.</param>
        /// <returns>Connected groups of marked fragment indices, ordered by first index.</returns>
        public static List<List<int>> Merge(
            bool[] markedFragments,
            byte[] differencePixelMask,
            int imageWidth,
            int imageHeight,
            int fragmentCountX,
            int fragmentCountY,
            int fragmentWidth,
            int fragmentHeight,
            int cornerSearchRadius)
        {
            List<List<int>> result = new List<List<int>>();
            if (markedFragments == null || fragmentCountX <= 0 || fragmentCountY <= 0 ||
                fragmentWidth <= 0 || fragmentHeight <= 0 || imageWidth <= 0 || imageHeight <= 0)
                return result;

            long fragmentCount = (long)fragmentCountX * fragmentCountY;
            long imagePixelCount = (long)imageWidth * imageHeight;
            if (fragmentCount != markedFragments.Length || fragmentCount > 4096 ||
                (long)fragmentCountX * fragmentWidth > imageWidth ||
                (long)fragmentCountY * fragmentHeight > imageHeight ||
                (differencePixelMask != null && differencePixelMask.Length != imagePixelCount))
                return result;

            int count = markedFragments.Length;
            int[] parent = new int[count];
            byte[] rank = new byte[count];
            for (int i = 0; i < count; ++i)
                parent[i] = i;

            // Four-direction connectivity is deterministic and unconditional.
            for (int y = 0; y < fragmentCountY; ++y)
            {
                for (int x = 0; x < fragmentCountX; ++x)
                {
                    int index = y * fragmentCountX + x;
                    if (!markedFragments[index])
                        continue;

                    if (x > 0 && markedFragments[index - 1])
                        Union(parent, rank, index, index - 1);
                    if (y > 0 && markedFragments[index - fragmentCountX])
                        Union(parent, rank, index, index - fragmentCountX);
                }
            }

            // Only diagonally touching marked cells need pixel-level continuity checks.
            if (differencePixelMask != null && cornerSearchRadius > 0)
            {
                for (int y = 0; y < fragmentCountY; ++y)
                {
                    for (int x = 0; x < fragmentCountX; ++x)
                    {
                        int index = y * fragmentCountX + x;
                        if (!markedFragments[index])
                            continue;

                        if (x + 1 < fragmentCountX && y + 1 < fragmentCountY)
                        {
                            int diagonal = (y + 1) * fragmentCountX + x + 1;
                            if (markedFragments[diagonal] && HasFourConnectedCornerPath(
                                differencePixelMask, imageWidth, imageHeight,
                                fragmentWidth, fragmentHeight, x, y, x + 1, y + 1, cornerSearchRadius))
                                Union(parent, rank, index, diagonal);
                        }

                        if (x > 0 && y + 1 < fragmentCountY)
                        {
                            int diagonal = (y + 1) * fragmentCountX + x - 1;
                            if (markedFragments[diagonal] && HasFourConnectedCornerPath(
                                differencePixelMask, imageWidth, imageHeight,
                                fragmentWidth, fragmentHeight, x, y, x - 1, y + 1, cornerSearchRadius))
                                Union(parent, rank, index, diagonal);
                        }
                    }
                }
            }

            Dictionary<int, List<int>> groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < count; ++i)
            {
                if (!markedFragments[i])
                    continue;

                int root = Find(parent, i);
                List<int> group;
                if (!groups.TryGetValue(root, out group))
                {
                    group = new List<int>();
                    groups.Add(root, group);
                }
                group.Add(i);
            }

            foreach (List<int> group in groups.Values)
                result.Add(group);
            result.Sort(delegate (List<int> first, List<int> second)
            {
                return first[0].CompareTo(second[0]);
            });
            return result;
        }

        /// <summary>
        /// Returns only external edges of the union of the supplied rectangles.
        /// Shared cell edges cancel, preserving holes and irregular region shapes.
        /// </summary>
        /// <param name="rectangles">The selected cell rectangles, in bitmap pixel coordinates.</param>
        /// <returns>The remaining external contour segments.</returns>
        public static List<DifferenceBoundarySegment> BuildBoundarySegments(IList<Rectangle> rectangles)
        {
            Dictionary<string, DifferenceBoundarySegment> edges =
                new Dictionary<string, DifferenceBoundarySegment>();
            if (rectangles == null)
                return new List<DifferenceBoundarySegment>();

            for (int i = 0; i < rectangles.Count; ++i)
            {
                Rectangle rectangle = rectangles[i];
                if (rectangle.Width <= 0 || rectangle.Height <= 0)
                    continue;

                ToggleEdge(edges, true, rectangle.X, rectangle.Y, rectangle.Right, rectangle.Y);
                ToggleEdge(edges, true, rectangle.X, rectangle.Bottom, rectangle.Right, rectangle.Bottom);
                ToggleEdge(edges, false, rectangle.X, rectangle.Y, rectangle.X, rectangle.Bottom);
                ToggleEdge(edges, false, rectangle.Right, rectangle.Y, rectangle.Right, rectangle.Bottom);
            }

            return new List<DifferenceBoundarySegment>(edges.Values);
        }

        private static void ToggleEdge(
            Dictionary<string, DifferenceBoundarySegment> edges,
            bool horizontal,
            int x1,
            int y1,
            int x2,
            int y2)
        {
            Point start;
            Point end;
            string key;
            if (horizontal)
            {
                int left = Math.Min(x1, x2);
                int right = Math.Max(x1, x2);
                start = new Point(left, y1);
                end = new Point(right, y1);
                key = "H:" + y1 + ":" + left + ":" + right;
            }
            else
            {
                int top = Math.Min(y1, y2);
                int bottom = Math.Max(y1, y2);
                start = new Point(x1, top);
                end = new Point(x1, bottom);
                key = "V:" + x1 + ":" + top + ":" + bottom;
            }

            if (edges.ContainsKey(key))
                edges.Remove(key);
            else
                edges.Add(key, new DifferenceBoundarySegment(start, end));
        }

        private static int GetMinimumPixelDelta(float similarityThreshold)
        {
            if (float.IsNaN(similarityThreshold))
                return 256;

            double threshold = similarityThreshold;
            double maximumSquaredDifference = (100.0 - threshold) * 65025.0 / 100.0;
            if (maximumSquaredDifference < 0.0)
                maximumSquaredDifference = 0.0;
            if (maximumSquaredDifference > 65025.0)
                return 256;

            int minimum = (int)Math.Floor(Math.Sqrt(maximumSquaredDifference)) + 1;
            return Math.Max(1, Math.Min(256, minimum));
        }

        private static bool HasFourConnectedCornerPath(
            byte[] mask,
            int imageWidth,
            int imageHeight,
            int fragmentWidth,
            int fragmentHeight,
            int firstGridX,
            int firstGridY,
            int secondGridX,
            int secondGridY,
            int requestedRadius)
        {
            int radius = Math.Min(8, Math.Min(requestedRadius, Math.Min(fragmentWidth, fragmentHeight)));
            if (radius <= 0)
                return false;

            int cornerX = Math.Max(firstGridX, secondGridX) * fragmentWidth;
            int cornerY = Math.Max(firstGridY, secondGridY) * fragmentHeight;
            int left = cornerX - radius;
            int top = cornerY - radius;
            int patchWidth = radius * 2;
            int patchHeight = radius * 2;
            if (left < 0 || top < 0 || left + patchWidth > imageWidth || top + patchHeight > imageHeight)
                return false;

            bool firstIsLeft = firstGridX < secondGridX;
            bool firstIsAbove = firstGridY < secondGridY;
            bool[] patch = new bool[patchWidth * patchHeight];
            bool[] visited = new bool[patch.Length];
            int[] queue = new int[patch.Length];
            for (int y = 0; y < patchHeight; ++y)
            {
                int sourceRow = (top + y) * imageWidth + left;
                int targetRow = y * patchWidth;
                for (int x = 0; x < patchWidth; ++x)
                    patch[targetRow + x] = mask[sourceRow + x] != 0;
            }

            int head = 0;
            int tail = 0;
            for (int y = 0; y < patchHeight; ++y)
            {
                for (int x = 0; x < patchWidth; ++x)
                {
                    bool inFirstQuadrant = (firstIsLeft ? x < radius : x >= radius) &&
                        (firstIsAbove ? y < radius : y >= radius);
                    int index = y * patchWidth + x;
                    if (inFirstQuadrant && patch[index])
                    {
                        visited[index] = true;
                        queue[tail++] = index;
                    }
                }
            }

            if (tail == 0)
                return false;

            while (head < tail)
            {
                int current = queue[head++];
                int x = current % patchWidth;
                int y = current / patchWidth;
                bool inSecondQuadrant = (firstIsLeft ? x >= radius : x < radius) &&
                    (firstIsAbove ? y >= radius : y < radius);
                if (inSecondQuadrant)
                    return true;

                EnqueueNeighbour(current - 1, x > 0, patch, visited, queue, ref tail);
                EnqueueNeighbour(current + 1, x + 1 < patchWidth, patch, visited, queue, ref tail);
                EnqueueNeighbour(current - patchWidth, y > 0, patch, visited, queue, ref tail);
                EnqueueNeighbour(current + patchWidth, y + 1 < patchHeight, patch, visited, queue, ref tail);
            }

            return false;
        }

        private static void EnqueueNeighbour(
            int index,
            bool inside,
            bool[] patch,
            bool[] visited,
            int[] queue,
            ref int tail)
        {
            if (!inside || index < 0 || index >= patch.Length || visited[index] || !patch[index])
                return;

            visited[index] = true;
            queue[tail++] = index;
        }

        private static int Find(int[] parent, int value)
        {
            int root = value;
            while (parent[root] != root)
                root = parent[root];

            while (parent[value] != value)
            {
                int next = parent[value];
                parent[value] = root;
                value = next;
            }
            return root;
        }

        private static void Union(int[] parent, byte[] rank, int first, int second)
        {
            int rootFirst = Find(parent, first);
            int rootSecond = Find(parent, second);
            if (rootFirst == rootSecond)
                return;

            if (rank[rootFirst] < rank[rootSecond])
                parent[rootFirst] = rootSecond;
            else if (rank[rootFirst] > rank[rootSecond])
                parent[rootSecond] = rootFirst;
            else
            {
                parent[rootSecond] = rootFirst;
                ++rank[rootFirst];
            }
        }
    }
}

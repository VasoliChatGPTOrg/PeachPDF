using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The height a cell that spans rows needs beyond them, and which of the rows it goes to.</summary>
    internal sealed partial class CssLayoutEngineTable
    {
        /// <summary>The heights of the cells that span rows as their content makes them, before they are closed with their last row.</summary>
        private readonly Dictionary<CssBox, double> _heightsOfSpanningCells = [];

        /// <summary>The bottom of the row laid out last by its own cells and height alone, without the cells that end with it.</summary>
        private double _ownBottomOfTheRow;

        /// <summary>
        /// Shares the height that the cells ending with row <paramref name="last"/> need beyond the rows they span among these rows. CSS 2.1 section 17.5.3 leaves open which rows get it, and
        /// layout gave all of it to the last; browsers agree on the order here.
        /// </summary>
        /// <remarks>
        /// The rows are laid out by then. Their cells move by what the rows above them gained, and their content by its share of what the cell gained, which is as much as aligning it anew gives. The
        /// bottom of the last row stays where it is, so nothing below it moves, and the rows are on one page, so nothing leaves it.
        /// </remarks>
        /// <param name="rows">the rows of the group</param>
        /// <param name="from">the first row that is whole on the page being filled</param>
        /// <param name="last">the row just placed</param>
        /// <param name="spans">the cells whose spans end with it</param>
        /// <returns>the first row that changed and by how much the ones after it were moved down, or null where the rows stay</returns>
        private (int First, double[] Shifts)? ShareTheHeightOfSpanningCells(List<CssBox> rows, int from, int last, List<CssBox> spans)
        {
            if (_isVertical || last <= from) return null;

            var ending = new List<(int First, double Height)>();
            foreach (var cell in spans)
            {
                var first = last;
                while (first >= from && !ReferenceEquals(rows[first], cell.ParentBox)) first--;

                if (first >= from && first < last && _heightsOfSpanningCells.TryGetValue(cell, out var height)) ending.Add((first, height));
            }

            if (ending.Count == 0) return null;

            var top = ending.Min(cell => cell.First);
            var heights = new double[last - top + 1];
            for (var i = top; i < last; i++) heights[i - top] = rows[i].ActualBottom - rows[i].Location.Y;
            heights[^1] = Math.Max(0, _ownBottomOfTheRow - rows[last].Location.Y);

            foreach (var (first, height) in ending.OrderByDescending(cell => cell.First)) Share(first, height);

            var shifts = new double[last - top];
            for (var i = top; i < last; i++) shifts[i - top] = (i > top ? shifts[i - top - 1] : 0) + heights[i - top] - (rows[i].ActualBottom - rows[i].Location.Y);

            // What the last row has left is what the cells need: the arithmetic above may not take more.
            if (rows[last].Location.Y + shifts[^1] + heights[^1] > rows[last].ActualBottom + 0.01) return null;

            MoveTheRows(rows, top, last, shifts);
            return shifts[^1] > 0 ? (top, shifts) : null;

            void Share(int first, double needed)
            {
                var free = needed;
                for (var i = first; i <= last; i++) free -= heights[i - top] + (i > first ? rows[i].Location.Y - rows[i - 1].ActualBottom : 0);
                if (free <= 0) return;

                var all = Enumerable.Range(first, last - first + 1).ToList();
                var beginSpans = all.FindAll(i => i > first && rows[i].Boxes.Exists(cell => cell is not CssSpacingBox && GetRowSpan(cell) > 1));
                if (beginSpans.Count > 0)
                {
                    foreach (var i in beginSpans) heights[i - top] += free / beginSpans.Count;
                    return;
                }

                var filled = all.FindAll(i => heights[i - top] > 0);
                if (filled.Count == 0)
                {
                    heights[^1] += free;
                    return;
                }

                var open = filled.FindAll(i => !StatesItsHeight(rows[i]));
                if (open.Count == 0) open = filled;

                var total = open.Sum(i => heights[i - top]);
                foreach (var i in open) heights[i - top] += free * (heights[i - top] / total);
            }
        }

        private static bool StatesItsHeight(CssBox row) =>
            States(row) || row.Boxes.Exists(cell => cell is not CssSpacingBox && GetRowSpan(cell) == 1 && States(cell));

        private static bool States(CssBox box) => CssValueParser.IsValidLength(box.Height) && !CssValueParser.DependsOnPercentage(box.Height);

        private static void MoveTheRows(List<CssBox> rows, int top, int last, double[] shifts)
        {
            var bottoms = new double[last - top + 1];
            for (var i = top; i <= last; i++) bottoms[i - top] = rows[i].ActualBottom + (i < last ? shifts[i - top] : 0);

            // The cells that end with a row above the last, from the placeholders that stand for them there.
            for (var i = top; i <= last; i++)
            {
                var shift = i > top ? shifts[i - top - 1] : 0;
                var row = rows[i];

                foreach (var cell in row.Boxes)
                {
                    if (cell is CssSpacingBox spacer)
                    {
                        if (spacer.EndRow == i && i < last) Stretch(spacer.ExtendedBox, bottoms[i - top]);
                        continue;
                    }

                    if (shift > 0) cell.OffsetTop(shift);
                    if (GetRowSpan(cell) == 1) Stretch(cell, bottoms[i - top]);
                }

                row.Location = new PaintPoint(row.Location.X, row.Location.Y + shift);
                row.ActualBottom = bottoms[i - top];
            }

            static void Stretch(CssBox cell, double bottom)
            {
                var gained = bottom - cell.ActualBottom;
                if (Math.Abs(gained) < 0.001) return;

                cell.ActualBottom = bottom;

                var share = cell.VerticalAlign.Value.Keyword switch { VerticalAlignment.Middle => gained / 2, VerticalAlignment.Bottom => gained, _ => 0 };
                if (share != 0) CssLayoutEngine.OffsetCellContent(cell, share, isVertical: false);
            }
        }
    }
}

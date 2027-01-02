using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace PeachBrackets.Html.Fragmentation
{
    /// <summary>
    /// The lines of a flexbox, or the rows of a grid, that go on from one column of a multi-column container to the next.
    /// </summary>
    /// <remarks>
    /// Over pages the items keep the place and the height they were measured at, for the pages stand one below the other. A column begins again at the top beside the one before
    /// it, so an item that goes on has only the height of the content it has left there, and what follows it stands below that, at the distance it was measured at.
    /// </remarks>
    /// <param name="container">the flexbox or the grid</param>
    /// <param name="column">the column being filled</param>
    /// <param name="rows">the items by row, from the top down</param>
    /// <param name="sequence">which of the runs of rows that stand side by side this is; a wrapped flexbox with its items one below the other has several</param>
    internal sealed class RowsOverColumns(CssBox container, FragmentainerContext column, IReadOnlyList<IReadOnlyList<CssBox>> rows, int sequence)
    {
        private static readonly ConditionalWeakTable<CssBox, Dictionary<int, Distances>> Measured = [];

        /// <param name="Gaps">how far each row begins below the end of the one above it</param>
        /// <param name="Below">how far the container ends below its last row</param>
        /// <param name="Items">where each item begins, from the left edge of the container and the top of its row, and how high it is</param>
        private sealed record Distances(double[] Gaps, double Below, Dictionary<CssBox, (double Left, double Top, double Height)> Items);

        /// <summary>The rows of <paramref name="container"/> in the column being filled, or null where that is a page.</summary>
        internal static RowsOverColumns? In(CssBox container, IReadOnlyList<IReadOnlyList<CssBox>> rows, int sequence = 0) =>
            container.HtmlContainer?.CurrentFragmentainer is { HasOwnBand: true } column && !container.WritingMode.Value.IsVertical() ? new(container, column, rows, sequence) : null;

        private double? _end;

        private Distances? Known => Measured.TryGetValue(container, out var measured) ? measured.GetValueOrDefault(sequence) : null;

        /// <summary>Keeps the distances between the rows as they were measured, before any of them goes on, and forgets what an earlier attempt at the columns stated.</summary>
        internal void Measure()
        {
            foreach (var box in rows.SelectMany(static row => row)) container.HtmlContainer!.ClearContinuationShells(box);

            var gaps = new double[rows.Count];
            for (var row = 1; row < rows.Count; row++) gaps[row] = TopOf(rows[row]) - BottomOf(rows[row - 1]);

            Measured.GetValue(container, static _ => [])[sequence] =
                new Distances(gaps, container.ActualBottom - BottomOf(rows[^1]), rows.SelectMany(static row => row.Select(box => (Box: box, Top: TopOf(row)))).ToDictionary(
                    item => item.Box, item => (item.Box.Location.X - container.Location.X, item.Box.Location.Y - item.Top, item.Box.ActualBottom - item.Box.Location.Y)));
        }

        /// <summary>
        /// Whether a row that has not begun goes to the next column whole: it begins below the foot of this one, or its first lines or an item that may not be cut do not fit
        /// above it and do in a column of its own.
        /// </summary>
        internal bool WaitsForTheNextColumn(int row)
        {
            var top = TopOf(rows[row]);
            var foot = column.Band.Bottom + HtmlContainerInt.PageBoundaryEpsilon;
            var first = row == 0 ? BreakPropagation.AnchorForBreakBefore(container) : null;
            var begins = Math.Min(top, first?.Location.Y ?? top);

            if (begins - column.Band.Top <= HtmlContainerInt.PageBoundaryEpsilon) return false;
            if (top >= foot - 2 * HtmlContainerInt.PageBoundaryEpsilon) return true;

            // A row that stays with the one below it needs room for what that one begins with.
            var last = row;
            while (last + 1 < rows.Count && StaysWithTheNext(last)) last++;

            var needed = rows[last].Max(box => box.ActualBottom <= foot ? double.MinValue : CssBox.BottomOfTheFirstContent(box) ?? double.MinValue);
            return needed > foot && needed - begins <= (column.FreshPageBandHeight ?? column.BandHeight);
        }

        private bool StaysWithTheNext(int row) =>
            rows[row].Any(earlier => rows[row + 1].Any(later => BreakPropagation.KeepsTogether(earlier, later, FragmentationContext.Column)));

        /// <summary>The page the next column is on.</summary>
        internal int SlotOfTheNextColumn => HtmlContainerInt.FallsPast(column.Band.Bottom, container.HtmlContainer!.BandOfSlot(column.SlotIndex)) ? column.SlotIndex + 1 : column.SlotIndex;

        /// <summary>Puts what is left of a row at the top of the column. An item that goes on is as high as the content it has left, unless the author gave it a height.</summary>
        internal void BeginWith(int row, IReadOnlyList<CssBox> goingOn)
        {
            var top = container.Location.Y + (container.BoxDecorationBreak.Value == BoxDecorationBreakMode.Clone ? container.ActualBorderTopWidth + container.ActualPaddingTop : 0);

            if (Known is not { } distances) return;

            // The margin above a row that begins a column is cut off, as that of any block is.
            if (goingOn.Count == 0) Place(row, top - rows[row].Min(box => distances.Items[box].Top));

            foreach (var box in goingOn)
            {
                box.Location = new PaintPoint(container.Location.X + distances.Items[box].Left, top);
                if (!HasAutoHeight(box)) continue;

                box.Height = Keywords.Auto;
                box.ActualBottom = top;
            }
        }

        /// <summary>
        /// Places the rows from <paramref name="row"/> on below <paramref name="top"/>, as they were measured. Said in full and not as a move, for the columns are filled several times
        /// over until they are even, and each time finds the items where the last one left them.
        /// </summary>
        private void Place(int row, double top)
        {
            if (Known is not { } distances) return;

            for (; row < rows.Count; row++)
            {
                foreach (var box in rows[row])
                {
                    var (left, below, height) = distances.Items[box];
                    box.Location = new PaintPoint(container.Location.X + left, top + below);
                    ItemContentCommit.EndAt(box, box.Location.Y + height);
                }

                if (row + 1 < rows.Count) top = BottomOf(rows[row]) + distances.Gaps[row + 1];
            }
        }

        /// <summary>
        /// Ends a row whose last item is finished: the items that stretch end with the longest, those that finished in an earlier column have an empty box beside it, and the
        /// rows below stand under it.
        /// </summary>
        /// <param name="row">the row</param>
        /// <param name="finishedBefore">its items that finished in an earlier column</param>
        /// <param name="stretches">whether an item is as high as its row</param>
        internal void End(int row, IReadOnlyList<CssBox> finishedBefore, Func<CssBox, bool> stretches)
        {
            var here = rows[row].Where(box => !finishedBefore.Contains(box)).ToList();
            var bottom = BottomOf(here);
            _end = Math.Max(_end ?? bottom, bottom);

            foreach (var box in here)
                if (stretches(box) && HasAutoHeight(box)) ItemContentCommit.EndAt(box, Math.Max(box.ActualBottom, bottom - box.ActualMarginBottom));

            StateBoxesOf(finishedBefore.Where(stretches), TopOf(here), bottom);

            if (row + 1 < rows.Count && Known is { } distances) Place(row + 1, bottom + distances.Gaps[row + 1]);
        }

        /// <summary>
        /// Ends the container, and the finished items of a row that goes on, with the column. Their measured height, which is that of all rows below each other, made the column
        /// look higher than the others, and they were not balanced.
        /// </summary>
        internal void EndWithTheColumn(IEnumerable<CssBox> finished)
        {
            foreach (var box in finished) ItemContentCommit.EndAt(box, Math.Min(box.ActualBottom, column.Band.Bottom));

            container.ActualBottom = Math.Min(container.ActualBottom, column.Band.Bottom);
        }

        /// <summary>The empty boxes of the items that finished in an earlier column, beside those that go on through this one.</summary>
        internal void GoOn(int row, IReadOnlyList<CssBox> finishedBefore, Func<CssBox, bool> stretches) =>
            StateBoxesOf(finishedBefore.Where(stretches), container.Location.Y, column.Band.Bottom);

        /// <summary>Where the container ends when its last row stands in this column and the author gave it no height.</summary>
        internal double? Bottom() =>
            CssValueParser.IsValidLength(container.Height) || Known is not { } distances ? null : _end + distances.Below;

        private void StateBoxesOf(IEnumerable<CssBox> items, double top, double bottom)
        {
            if (Known is not { } distances) return;

            foreach (var box in items)
            {
                container.HtmlContainer!.RecordContinuationShell(box, column.SlotIndex, new Rect(
                    container.Location.X + distances.Items[box].Left, top, box.ActualRight - box.Location.X, Math.Max(0, bottom - box.ActualMarginBottom - top)));
            }
        }

        private static bool HasAutoHeight(CssBox box) => !CssValueParser.IsValidLength((box.ItemContentSizeEverPinned ? box.HeightBeforeItemPin : box.Height) ?? Keywords.Auto);

        private static double TopOf(IReadOnlyList<CssBox> items) => items.Min(box => box.Location.Y - box.ActualMarginTop);

        private static double BottomOf(IReadOnlyList<CssBox> items) => items.Max(box => box.ActualBottom + box.ActualMarginBottom);
    }
}

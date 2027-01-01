using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Utils;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The floats of a block in the columns of a multi-column container: the ones a column has no room for, and the ones that go on in the next.</summary>
    internal partial class CssBox
    {
        /// <summary>
        /// Lays out the block children, and names in the break they end with the floats that the next column begins with. A float is beside the text after it, so the text goes on
        /// in the column the float runs out of, and beside the rest of the float in the next one (css-break-3 section 2, parallel flows).
        /// </summary>
        private async ValueTask<bool> LayoutBlockChildrenAndTheirFloats(Canvas g, BreakToken? resume)
        {
            if (!await LayoutBlockChildren(g, resume)) return false;

            if (_floatsOfTheNextColumn is { } floats)
            {
                _floatsOfTheNextColumn = null;

                // One behind the place of the break is reached again from there.
                if (PendingBreakToken is BlockBreakToken stopped && ReferenceEquals(stopped.Box, this))
                {
                    if (!stopped.OwesOnlyDeferredFloats) floats.RemoveAll(floated => IsReachedAgainFrom(stopped, floated.Box));
                    if (floats.Count > 0) PendingBreakToken = stopped with { Floats = new FloatsOfTheNextColumn(floats) };
                }
            }

            return true;
        }

        /// <summary>
        /// The block whose formatting context <paramref name="floated"/> is in, which the column it is laid out in fills child by child, or null where that is another kind of
        /// layout. What comes after the box the float is in stands beside the float, so the float is not that box's to carry on.
        /// </summary>
        internal static CssBox? FormattingContextThatKeeps(CssBox floated)
        {
            var box = floated.ParentBox;
            while (box is not null && !DomUtils.ContainsItsFloats(box)) box = box.ParentBox;

            return box is not null && box.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.InlineFlex or Keywords.Grid or Keywords.InlineGrid or Keywords.Table or Keywords.InlineTable)
                && !DomUtils.ContainsInlinesOnly(box) ? box : null;
        }

        /// <summary>Whether the pass that goes on from <paramref name="stopped"/> comes to <paramref name="floated"/> again.</summary>
        private static bool IsReachedAgainFrom(BlockBreakToken stopped, CssBox floated)
        {
            for (BreakToken? link = stopped; link is BlockBreakToken block; link = block.ChildToken)
            {
                var child = floated;
                while (!ReferenceEquals(child.ParentBox, block.Box)) child = child.ParentBox!;

                var index = block.Box.Boxes.IndexOf(child);
                if (index != block.ResumeChildIndex || block.ChildToken is null) return index >= block.ResumeChildIndex;
                if (block.ChildToken is InlineBreakToken lines) return lines.Box.FloatsOfTheDiscardedLine?.Contains(floated) == true;
            }

            return false;
        }

        /// <summary>Leaves <paramref name="floated"/> to the next column, from its beginning or, with a record, from where it stopped.</summary>
        private void LeaveToTheNextColumn(CssBox floated, BreakToken? from)
        {
            (_floatsOfTheNextColumn ??= []).Add(new FloatOfTheNextColumn(floated, from, (from is null ? floated.ContainingBlock.Location.X : floated.Location.X) - ClientLeft));
            floated.PendingBreakToken = null;

            if (from is not null || HtmlContainer?.CurrentFragmentainer is not { HasOwnBand: true } column) return;

            // What comes after it in this column is not beside it, nor is its last line, whose leading may reach over the foot.
            floated.Location = floated.Location with { Y = column.BandBottom + column.BandHeight + floated.ActualMarginTop };
            floated.ActualBottom = floated.Location.Y;
        }

        /// <summary>Leaves <paramref name="floated"/>, of which too little would be in this column, to the next one as a whole.</summary>
        internal void LeaveWholeToTheNextColumn(CssBox floated)
        {
            _floatsOfTheNextColumn?.RemoveAll(earlier => ReferenceEquals(earlier.Box, floated));
            LeaveToTheNextColumn(floated, from: null);
        }

        /// <summary>Whether nothing of <paramref name="floated"/> is in this column.</summary>
        internal bool IsLeftWholeToTheNextColumn(CssBox floated) =>
            _floatsOfTheNextColumn?.Exists(left => ReferenceEquals(left.Box, floated) && left.From is null) == true;

        /// <summary>Whether this is a box that keeps clear of floats, and one before it was left whole to the next column.</summary>
        private bool IsBelowAFloatOfTheNextColumn =>
            KeepsClearOfFloats && FormattingContextThatKeeps(this)?._floatsOfTheNextColumn?.Exists(static left => left.From is null) == true;

        /// <summary>
        /// Whether <paramref name="floated"/>, laid out in <paramref name="column"/>, is left to the next column: as a whole when it has no room below what is there and a column holds
        /// it, or when nothing of it fits, and otherwise with the rest of its content.
        /// </summary>
        internal bool GoesToTheNextColumn(CssBox floated, FragmentainerContext column)
        {
            // Laid out again in the same column, it is decided again.
            _floatsOfTheNextColumn?.RemoveAll(earlier => ReferenceEquals(earlier.Box, floated));

            if (floated.PendingBreakToken is not { } stopped)
            {
                if (floated.ActualBottom + floated.ActualMarginBottom <= column.BandBottom) return false;

                // A float with nothing above it, or one taller than any column, has nowhere better to be and stays, unless the page cut the columns short and the next has room.
                var height = floated.ActualBottom - floated.Location.Y + floated.ActualMarginTop + floated.ActualMarginBottom;
                if (height > column.BandHeight)
                {
                    // It reaches below the columns, as far as the page does.
                    var page = column.Container;
                    if (column.NestedInAColumn || !page.HasRealPageGrid
                        || floated.ActualBottom <= page.PageBottomOf(column.SlotIndex) - page.TotalBandEndReservationFor(column.SlotIndex) + HtmlContainerInt.PageBoundaryEpsilon) return false;

                    // Balanced columns are made as high as it is, where the page has that room.
                    column.HeightForItsFirstLines = System.Math.Max(column.HeightForItsFirstLines, height);
                    if (!(height <= column.FreshPageBandHeight)) return false;
                }
                else if (!HasRoomAboveInThisFragmentainer(floated))
                {
                    return false;
                }

                LeaveToTheNextColumn(floated, from: null);
                return true;
            }

            if (stopped is BlockBreakToken { EscapesNestedFragmentainer: true }) return false;

            if (BreaksBeforeAnyContent(stopped) || KeepsFewerLinesThanOrphans(stopped, floated))
            {
                if (!HasRoomAboveInThisFragmentainer(floated)) return false;

                LeaveToTheNextColumn(floated, from: null);
                return true;
            }

            LeaveToTheNextColumn(floated, stopped);
            floated.ActualBottom = column.BandBottom;
            return true;
        }

        /// <summary>Ends the column with a break for the floats alone where some are left to the next one after every other child was placed. Returns whether it did.</summary>
        private bool StopsForTheFloatsAlone()
        {
            if (_floatsOfTheNextColumn is not { Count: > 0 } floats || HtmlContainer?.CurrentFragmentainer is not { HasOwnBand: true } column) return false;

            var last = floats[^1].Box;
            while (!ReferenceEquals(last.ParentBox, this)) last = last.ParentBox!;

            PendingBreakToken = new BlockBreakToken(
                this, column.SlotIndex, Boxes.IndexOf(last), null, IsBreakBefore: true, null, OwesOnlyDeferredFloats: true);
            return true;
        }

        /// <summary>
        /// Ends the columns before the box that spans them next behind the child at <paramref name="index"/>, where the floats the run before it left to this column were the last of
        /// it. Returns whether there is such a box.
        /// </summary>
        private bool StopsBeforeTheSpanBehind(int index)
        {
            if (!EstablishesMultiColumnContext || HtmlContainer?.CurrentFragmentainer is not { HasOwnBand: true } column || !ReferenceEquals(column.ContextRoot, this)) return false;

            var span = Boxes.FindIndex(index + 1, static box => box.IsInTheFlowOfColumns && box.ColumnSpan.Value == ColumnSpanMode.All);
            if (span < 0) return false;

            PendingBreakToken = new BlockBreakToken(this, column.SlotIndex, span, null, IsBreakBefore: true, null, IsColumnSpanHandoff: true);
            return true;
        }

        /// <summary>Lays out the floats the column before left to this one, at its top.</summary>
        private async ValueTask LayoutTheFloatsOfTheColumnBefore(Canvas g, FloatsOfTheNextColumn floats)
        {
            var here = new List<CssBox>();
            CarriedFloatsInThisColumn = here;

            foreach (var left in floats.Floats)
            {
                // The box it is in may have ended in the column before, and is where it was there.
                var container = left.Box.ContainingBlock;
                var place = container.Location;
                if (!ReferenceEquals(container, this)) container.Location = place with { X = ClientLeft + left.InlineOffset };

                try
                {
                    await PlaceHere(left);
                }
                finally
                {
                    if (!ReferenceEquals(container, this)) container.Location = place;
                }
            }

            return;

            async ValueTask PlaceHere(FloatOfTheNextColumn left)
            {
                var (floated, from, inlineOffset) = left;
                var column = HtmlContainer?.CurrentFragmentainer is { HasOwnBand: true } current ? current : null;
                // One that goes on is placed at the top of the column by the resumption itself.
                var columnTop = column is null ? ClientTop : ContentTopOfTheContainingBlockIn(column, this);
                double? top = column is null || from is not null ? null : columnTop;

                await LayOut();

                // Below another one of them it may have no room, as below the content of the column.
                if (column is not null && from is null && GoesToTheNextColumn(floated, column))
                {
                    if (_floatsOfTheNextColumn![^1].From is not null) here.Add(floated);
                    return;
                }

                here.Add(floated);

                if (floated.PendingBreakToken is not { } stopped || column is null) return;

                if (from is null || HtmlContainerInt.IsSameProgress(from, stopped))
                {
                    // Nothing of it fits a whole column: the rest is laid out in one piece.
                    var detached = HtmlContainer!.DetachFragmentainer();

                    try
                    {
                        floated.PendingBreakToken = null;
                        await LayOut();
                    }
                    finally
                    {
                        HtmlContainer.RestoreFragmentainer(detached);
                    }

                    return;
                }

                LeaveToTheNextColumn(floated, stopped);
                floated.ActualBottom = column.BandBottom;

                return;

                async ValueTask LayOut()
                {
                    PassRewind.RollBackTo(from, [floated]);
                    floated.PlaceInTheNextColumn = from is null ? null : new PaintPoint(ClientLeft + inlineOffset, columnTop);
                    floated.ResumeAt(from, top);
                    await floated.ParentBox!.LayoutBlockChild(g, floated);
                }
            }
        }
    }
}

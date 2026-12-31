using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Threading.Tasks;
using PeachDrawing.Core;

namespace PeachBrackets.Html.Dom
{
    internal partial class CssBox
    {
        private const int MaximumPlacementsBesideFloats = 5;

        /// <summary>
        /// Whether this block keeps its border box, not only its lines, clear of the floats beside it: a formatting context of its own in normal flow does
        /// (<see href="https://www.w3.org/TR/CSS21/visuren.html#floats">CSS 2.1 section 9.5</see>). A multi-column container is one too, with code of
        /// its own; <c>hr</c> is one by the rendering section of the HTML Standard (<c>overflow: hidden</c>).
        /// </summary>
        private bool KeepsClearOfFloats =>
            HtmlContainer is { HasFloatedBoxes: true }
            && ParentBox?.ParentBox is not null
            && !IsFloated && !IsPageFloated && !IsOutOfFlow && !IsRunningPositioned
            && !PositionAssignedByEngine
            && !EstablishesMultiColumnContext
            && DerivedStyle.ActualDisplay is Keywords.Block or Keywords.ListItem or Keywords.Flex or Keywords.Grid or Keywords.Table
            && !WritingMode.Value.IsVertical() && !ContainingBlock.WritingMode.Value.IsVertical()
            && (HtmlTag is { Name: "hr" } || DomUtils.EstablishesIndependentFormattingContext(this));

        /// <summary>
        /// Finds the place of this block beside the floats at its top edge, once it has been placed as if there were none: narrowed to the room they leave when
        /// its width is automatic, below them when it does not fit.
        /// </summary>
        /// <returns>The top edge it goes to, or null when it stays as it is. <see cref="RoomBesideFloats"/> holds the rest.</returns>
        private async ValueTask<double?> FindRoomBesideFloats(Canvas g)
        {
            RoomBesideFloats = null;
            // A table finds its place when its columns are known (CssLayoutEngineTable.PlaceBesideFloats).
            if (!KeepsClearOfFloats || DerivedStyle.ActualDisplay is Keywords.Table) return null;

            // Asked where the block stands in the flow: its lines, and so the floats as it sees them, are moved with it by a relative offset.
            var top = StaticTop;
            var (relativeX, relativeY) = (RelativeOffsetX, RelativeOffsetY);
            RelativeOffsetX = RelativeOffsetY = 0;

            var placedAt = await FindRoomBesideFloats(g, top);

            RelativeOffsetX = relativeX;
            RelativeOffsetY = relativeY;

            return placedAt;
        }

        /// <summary>Whether the layout of this box has found that it has to be laid out again elsewhere: nothing it measured holds.</summary>
        internal bool StartsAgain => _earlyBreakRetryTop is not null;

        /// <summary>
        /// Asks for this box to be laid out again from <paramref name="top"/>, from inside its own layout: a table that goes to the next page finds other floats
        /// beside it there. What asks for it moves the box further down every time.
        /// </summary>
        internal void StartAgainAt(double top) => _earlyBreakRetryTop = top;

        /// <summary>
        /// Asks for a break before this box where a float that goes on over the foot of the page, or clearance past one, has taken it to a later page than the
        /// one being filled: the box is laid out by the pass of that page, in its place there.
        /// </summary>
        internal bool RequestBreakBelowFloats()
        {
            if (HtmlContainer is not { IsFragmenting: true, CurrentFragmentainer: { HasOwnBand: false } context } container
                || container.SlotStartingAt(Location.Y) <= context.SlotIndex
                || !IsBelowAFragmentedFloat)
                return false;

            RequestBreakBefore(Location.Y);
            return true;
        }

        /// <summary>
        /// Whether a float that went on over the foot of a page, before this box in its formatting context, has pushed the box down. The gap that leaves above the box
        /// is a break point of its own in the block that holds both (css-break-3 section 3.1, class C): the block keeps its place where the box is its first child.
        /// </summary>
        internal bool IsBelowAFragmentedFloat
        {
            get
            {
                if (Clear.Value is ClearMode.None && RoomBesideFloats is null) return false;

                for (var (box, parent) = (this, ParentBox); parent is not null; (box, parent) = (parent, parent.ParentBox))
                {
                    var before = parent.Boxes.IndexOf(box);
                    for (var i = 0; i < before; i++)
                    {
                        if (parent.Boxes[i].FragmentedAcrossFloatPasses || parent.Boxes[i].HoldsAFloatThatRanAcrossFragmentainers()) return true;
                    }

                    if (DomUtils.EstablishesIndependentFormattingContext(parent)) return false;
                }

                return false;
            }
        }

        private async ValueTask<double?> FindRoomBesideFloats(Canvas g, double top)
        {
            var isAuto = Width == Keywords.Auto || string.IsNullOrEmpty(Width);
            var edges = ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth;
            var needed = isAuto ? Math.Max(1, edges) : await CssLayoutEngine.GetBoxWidth(g, this, top) + ActualBoxSizeIncludedWidth;

            if (CssLayoutEngine.FindRoomBesideFloats(this, top, needed) is not { } room) return null;

            RoomBesideFloats = (0, room.Right - room.Left);
            var width = await CssLayoutEngine.GetBoxWidth(g, this, room.Top) + ActualBoxSizeIncludedWidth;

            // A `min-width` can ask for more than the room it was measured in.
            if (isAuto && width > room.Right - room.Left + 0.5)
            {
                if (CssLayoutEngine.FindRoomBesideFloats(this, top, width) is not { } wider) return null;

                room = wider;
                RoomBesideFloats = (0, room.Right - room.Left);
                width = await CssLayoutEngine.GetBoxWidth(g, this, room.Top) + ActualBoxSizeIncludedWidth;
            }

            RoomBesideFloats = (CssLayoutEngine.PlaceInRoom(this, room.Left, room.Right, width) - ContainingBlock.ClientLeft, room.Right - room.Left);

            return room.Top;
        }
    }
}

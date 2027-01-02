using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Utils;
using System;
using System.Linq;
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
        private bool KeepsClearOfFloats => MayKeepClearOfFloats && (!WritingMode.Value.IsVertical() || !HasAutomaticWidth);

        private bool HasAutomaticWidth => Width == Keywords.Auto || string.IsNullOrEmpty(Width);

        private bool MayKeepClearOfFloats =>
            HtmlContainer is { HasFloatedBoxes: true }
            && ParentBox?.ParentBox is not null
            && !IsFloated && !IsPageFloated && !IsOutOfFlow && !IsRunningPositioned
            && !PositionAssignedByEngine
            && (!EstablishesMultiColumnContext || WritingMode.Value.IsVertical())
            && DerivedStyle.ActualDisplay is Keywords.Block or Keywords.ListItem or Keywords.Flex or Keywords.Grid or Keywords.Table
            && !ContainingBlock.WritingMode.Value.IsVertical()
            && (HtmlTag is { Name: "hr" } || IsReplacedBlockWrapper && !Boxes[0].IsFloated || DomUtils.EstablishesIndependentFormattingContext(this));

        /// <summary>
        /// For the block around a block-level picture that has floats beside it: how far the border box of the picture is from the content edge of the containing block.
        /// The picture takes its place like a formatting context of its own, and its horizontal margins are spent on finding it. Null with no float beside it.
        /// </summary>
        internal double? PictureLeftBesideFloats
        {
            get => _rare?.PictureLeftBesideFloats;
            set
            {
                if (_rare is null && value is null) return;

                (_rare ??= new BoxRareState()).PictureLeftBesideFloats = value;
            }
        }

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

        /// <summary>
        /// Puts a box of vertical text whose width follows from its lines, or a table of vertical text, where a border box of that width goes beside the floats, now that the width
        /// is known. Further down in the flow it is laid out again. False when no float is beside it.
        /// </summary>
        internal bool MovesBesideFloatsNowThatItsWidthIsKnown()
        {
            if (!MayKeepClearOfFloats || !HasAutomaticWidth && DerivedStyle.ActualDisplay is not Keywords.Table) return false;

            var width = ActualRight - Location.X;
            var (top, relativeX, relativeY) = (StaticTop, RelativeOffsetX, RelativeOffsetY);
            RelativeOffsetX = RelativeOffsetY = 0;
            var found = CssLayoutEngine.FindRoomBesideFloats(this, top, width);
            (RelativeOffsetX, RelativeOffsetY) = (relativeX, relativeY);

            if (found is not { } room) return false;

            var toItsPlace = CssLayoutEngine.PlaceInRoom(this, room.Left, room.Right, width) + relativeX - Location.X;
            if (Math.Abs(toItsPlace) > 1e-6) OffsetLeft(toItsPlace);
            if (room.Top > top + 1e-6) StartAgainAt(room.Top);

            return true;
        }

        /// <summary>Whether the layout of this box has found that it has to be laid out again elsewhere: nothing it measured holds.</summary>
        internal bool StartsAgain => _earlyBreakRetryTop is not null;

        /// <summary>
        /// Asks for this box to be laid out again from <paramref name="top"/>, from inside its own layout: a table that goes to the next page finds other floats
        /// beside it there. What asks for it moves the box further down every time.
        /// </summary>
        internal void StartAgainAt(double top)
        {
            if (!StaysWhereItBegins) _earlyBreakRetryTop = top;
        }

        /// <summary>
        /// Set where a box was laid out from the start <see cref="MaximumStarts"/> times in one pass and would go elsewhere still: nothing moves it any more, so that the layout
        /// ends. What does not fit there is divided, or runs over the foot of the page.
        /// </summary>
        internal bool StaysWhereItBegins
        {
            get => _rare is { StaysWhereItBegins: true };
            set
            {
                if (_rare is not null || value) (_rare ??= new BoxRareState()).StaysWhereItBegins = value;
            }
        }

        /// <summary>How many times a box may begin again in one pass. Each start is to be further down than the one before, past a float or on the next page, which a few of them settle.</summary>
        private const int MaximumStarts = 32;

        /// <summary>
        /// Asks for a break before this box where a float that goes on over the foot of the page, or clearance past one, has taken it to a later page than the
        /// one being filled: the box is laid out by the pass of that page, in its place there. A float that begins on the next page may leave no room there either.
        /// </summary>
        /// <param name="isTheNextPageLeftToIt">whether a box that is not below a divided float and begins on the next page is laid out here: a table there would put its headings on it and its rows off it</param>
        internal bool RequestBreakBelowFloats(bool isTheNextPageLeftToIt = true)
        {
            if (HtmlContainer is not { IsFragmenting: true, CurrentFragmentainer: { HasOwnBand: false } context } container
                || container.SlotStartingAt(StaticTop) is var slot && slot <= context.SlotIndex
                || !IsBelowAFragmentedFloat && (isTheNextPageLeftToIt && slot <= context.SlotIndex + 1 || !container.HasFloatedBoxes))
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

        /// <summary>
        /// Whether a float in this box, which asks not to be broken, went to the page after the one of <paramref name="constraint"/> or reaches over its foot, and the next page has room for the box with the
        /// float in it: the two are on one page there. The box itself may fit this page: a float does not make the box around it higher.
        /// </summary>
        private bool LeavesAFloatToTheNextPage(BlockConstraint constraint)
        {
            if (FloatFree || HtmlContainer is not { HasRealPageGrid: true } || constraint.Fragmentainer is not { HasOwnBand: false } || Location.Y >= constraint.AbsoluteBandBottom) return false;

            var height = HeightWithTheFloatsFrom(constraint.AbsoluteBandBottom - HtmlContainerInt.PageBoundaryEpsilon, this);
            return height > 0 && Math.Max(height, ActualBottom - Location.Y) <= constraint.AtNextSlot().RemainingBlockSize;
        }

        /// <summary>
        /// How high <paramref name="whole"/> is with the floats in this box that reach below <paramref name="foot"/>, each with its margins where it was placed first, or 0 with none
        /// there. One whose place is not known is taken to begin at the end of the box.
        /// </summary>
        private double HeightWithTheFloatsFrom(double foot, CssBox whole)
        {
            var deepest = 0d;
            foreach (var child in Boxes)
            {
                if (child.FloatFree || child.DerivedStyle.ActualDisplay is Keywords.None) continue;

                if (!child.IsFloated) deepest = Math.Max(deepest, child.HeightWithTheFloatsFrom(foot, whole));
                else if (Math.Max(child.Location.Y, child.ActualBottom - 2 * HtmlContainerInt.PageBoundaryEpsilon) >= foot)
                {
                    var top = child.TopOnThePageItLeft ?? (child.Location.Y < foot ? child.StaticTop - child.ActualMarginTop : whole.ActualBottom);
                    deepest = Math.Max(deepest, top - whole.Location.Y + child.ActualBottom - child.Location.Y + child.ActualMarginTop + child.ActualMarginBottom);
                }
            }

            return deepest;
        }

        /// <summary>
        /// Whether a float may be in the way of <paramref name="first"/>, the first child of this box, which has <c>clear</c>: there is clearance then, and the margins above it do
        /// not adjoin (CSS 2.1 sections 8.3.1 and 9.5.2). Asked before this box is placed, so of the floats that reach below where the margins alone would put it.
        /// </summary>
        private bool MayHaveClearance(CssBox first)
        {
            if (HtmlContainer is not { HasFloatedBoxes: true }) return false;
            if (WritingMode.Value.IsVertical() || Boxes.TakeWhile(box => box != first).Any(static box => !box.FloatFree)) return true;

            return CssLayoutEngine.LowestFloatBottomBeforeContainingBlock(this, first.EffectiveClear) > WhereTheMarginsWouldPut(first) + 0.01;
        }

        /// <summary>
        /// Where the margins above <paramref name="first"/>, the first child of this box, would put it if they adjoined: below what is before it in the flow or the top of the box
        /// around it that keeps the margins in. Above everything where a float stands between: it is placed with these margins and is not yet.
        /// </summary>
        private double WhereTheMarginsWouldPut(CssBox first)
        {
            var margin = Math.Max(0, first.ActualMarginTop);

            for (var (box, parent) = (this, ParentBox); parent is not null; (box, parent) = (parent, parent.ParentBox))
            {
                margin = Math.Max(margin, box.ActualMarginTop);

                for (var i = parent.Boxes.IndexOf(box) - 1; i >= 0; i--)
                {
                    var before = parent.Boxes[i];
                    if (!before.FloatFree && (before.IsFloated || IsBlockAroundAnOutOfFlowBox(before))) return double.NegativeInfinity;
                    if (before.IsExcludedFromFlow || before.DerivedStyle.ActualDisplay is Keywords.None || IsBlockAroundAnOutOfFlowBox(before)) continue;

                    return before.StaticBottom + Math.Max(margin, before.ActualMarginBottom);
                }

                if (parent.ParentBox is null || DomUtils.ContainsItsFloats(parent) || parent.ActualBorderTopWidth >= 0.1 || parent.ActualPaddingTop >= 0.1) return parent.ClientTop + margin;
            }

            return double.NegativeInfinity;
        }

        /// <summary>Whether this box, now placed, begins below the top of its container because it clears floats or found no room beside them.</summary>
        internal bool FloatsPushItBelowTheTopOfItsContainer =>
            HtmlContainer is { HasFloatedBoxes: true }
            && PlacesItselfAsBlockBox
            && (EffectiveClear is not ClearMode.None || DomUtils.EstablishesIndependentFormattingContext(this))
            && StaticTop > ParentBox!.ClientTop + Math.Max(0, ActualMarginTop) + HtmlContainerInt.PageBoundaryEpsilon;

        private async ValueTask<double?> FindRoomForThePicture(Canvas g, CssBox picture, double top)
        {
            await picture.MeasureWordsSize(g);

            var width = picture.FirstWord.Width + picture.ActualBoxSizeIncludedWidth;
            if (CssLayoutEngine.FindRoomBesideFloats(this, top, width, picture) is not { } room) return null;

            PictureLeftBesideFloats = CssLayoutEngine.PlaceInRoom(picture, room.Left, room.Right, width) - ContainingBlock.ClientLeft;

            return room.Top;
        }

        private async ValueTask<double?> FindRoomBesideFloats(Canvas g, double top)
        {
            if (IsReplacedBlockWrapper) return await FindRoomForThePicture(g, Boxes[0], top);

            var isAuto = HasAutomaticWidth;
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

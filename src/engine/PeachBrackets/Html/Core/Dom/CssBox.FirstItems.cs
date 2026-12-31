using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Dom
{
    internal partial class CssBox
    {
        /// <summary>
        /// Sends this flex or grid container to the next page when all its <paramref name="items"/> have just been moved there: what stays would be its empty box, and
        /// above it a heading without what it is a heading of. The container is laid out again at the top of the page, with the boxes above it that stay with it.
        /// </summary>
        /// <returns>Whether it is laid out again, so that nothing measured here holds.</returns>
        /// <remarks>
        /// The epilogue does the same for one that fits on a page (<see cref="LeavesOnlyItsBoxOnThePageItBegins"/>). One that does not is not finished in this pass
        /// and has no epilogue in it, and only what it begins with has to find room below the heading.
        /// </remarks>
        internal bool GoesToTheNextPageWithItsItems(IReadOnlyList<CssBox> items)
        {
            if (items.Count == 0 || PositionAssignedByEngine || IsPartOfAVerticalFlow || CssValueParser.IsValidLength(Height)
                || HtmlContainer is not { IsFragmenting: true, HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: false } filling } container)
            {
                return false;
            }

            var top = double.MaxValue;
            foreach (var item in items) top = Math.Min(top, item.Location.Y);

            var slot = Math.Min(container.SlotStartingAt(Location.Y), filling.SlotIndex);
            if (container.SlotStartingAt(top) != slot + 1 || top - ClientTop <= HtmlContainerInt.PageBoundaryEpsilon) return false;

            var bottom = top;
            foreach (var item in items)
            {
                if (item.Location.Y - top > HtmlContainerInt.PageBoundaryEpsilon) continue;
                if (LineRelocation.ForcedBreakBefore(item) is not null) return false;

                bottom = Math.Max(bottom, BottomOfTheFirstContent(item) ?? item.ActualBottom);
            }

            var height = ClientTop - Location.Y + bottom - top;
            var pageTop = container.PageTopOf(slot);
            var (run, extraAbove, _) = EarlyBreak.TravellingRun(this, Location.Y, pageTop, height, container.PageBandHeightOf(slot + 1));

            if (run.Count == 0) return false;

            if (IsLaidOutAgainWithTheRunAboveIt)
            {
                RequestBreakBefore(container.PageTopOf(slot + 1));
                return true;
            }

            var offset = container.PageTopOf(slot + 1) - Location.Y + extraAbove;
            foreach (var member in run) member.OffsetTop(offset);

            StartAgainAt(Location.Y + offset);
            return true;
        }
    }
}

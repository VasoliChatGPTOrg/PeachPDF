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
            var (run, _, _) = EarlyBreak.TravellingRun(this, Location.Y, pageTop, height, container.PageBandHeightOf(slot + 1));

            if (TakesTheHeadingAtTheEndOfTheBoxBefore(run.Count > 0 ? run[0] : this, slot, Location.Y + height)) return true;
            if (run.Count == 0) return false;

            RequestBreakBefore(container.PageTopOf(slot + 1));
            return true;
        }

        /// <summary>
        /// Has the pass run again that placed a heading at the end of the box before <paramref name="first"/>, which is this box or the run above it that goes to the page after
        /// <paramref name="slot"/> with it, for the heading to begin that page. This box then only ends the pass.
        /// </summary>
        internal bool TakesTheHeadingAtTheEndOfTheBoxBefore(CssBox first, int slot, double bottomOfTheFirstContent)
        {
            if (HtmlContainer is not { IsFragmenting: true, HasRealPageGrid: true, CurrentFragmentainer: { HasOwnBand: false } } container) return false;

            var top = container.PageTopOf(slot + 1);
            if (EarlyBreak.HeadAtTheEndOfTheBoxBefore(first, container.PageTopOf(slot), bottomOfTheFirstContent, container.PageBandHeightOf(slot + 1)) is not { } head
                || !container.RequestPassRewind(head, top))
            {
                return false;
            }

            RequestBreakBefore(top);
            return true;
        }

        /// <summary>
        /// Sends this multi-column container from the foot of page <paramref name="slot"/> to the next, where there is room for what it begins with, which ends at
        /// <paramref name="bottomOfTheFirstContent"/>: with the boxes above it that stay with it, and the containers it begins.
        /// </summary>
        /// <returns>Whether it goes there as a box. One that an engine of its own places goes on there instead.</returns>
        internal bool GoesToTheNextPageWhole(int slot, double bottomOfTheFirstContent)
        {
            if (PositionAssignedByEngine || IsPartOfAVerticalFlow || !PlacesItselfAsBlockBox || StaysWhereItBegins) return false;

            ActualBottom = bottomOfTheFirstContent;
            var top = HtmlContainer!.PageTopOf(slot + 1);

            if (TakesTheHeadingAtTheEndOfTheBoxBefore(this, slot, bottomOfTheFirstContent)) return true;

            if (IsLaidOutAgainWithTheRunAboveIt) RequestBreakBefore(top);
            else if (EarlyBreak.Discover(this, top, EarlyBreakReason.KeepWithNext) is var decision && ReferenceEquals(decision.BeforeBox, this)) StartAgainAt(top);
            else TakeEarlyBreak(decision);

            return true;
        }
    }
}

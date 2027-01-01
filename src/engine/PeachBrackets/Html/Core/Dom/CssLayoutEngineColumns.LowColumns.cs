using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using System;

namespace PeachBrackets.Html.Dom
{
    internal static partial class CssLayoutEngineColumns
    {
        /// <summary>
        /// The height columns have on the next page, where those on this one begin so far down it that they are lower; null otherwise, and for columns that go on from the page before.
        /// Only what begins here can choose the next page, so it does so once.
        /// </summary>
        /// <param name="resume">where the run goes on from, or null where it begins on this page</param>
        /// <param name="pageBudget">the height of the columns here</param>
        /// <param name="slot">this page</param>
        /// <param name="htmlContainer">the container that holds the pages</param>
        private static double? HigherColumnsOnTheNextPage(BreakToken? resume, double pageBudget, int slot, HtmlContainerInt htmlContainer)
        {
            if (resume is not null || !htmlContainer.HasRealPageGrid) return null;
            if (htmlContainer.CurrentFragmentainer is not { IsFragmenting: true, HasOwnBand: false } page) return null;

            var height = htmlContainer.PageBandHeightOf(slot + 1) - (page.HeaderRoomOnTheNextPage is { } header ? header + page.FooterRoomOnTheNextPage : 0);
            return height > pageBudget + HtmlContainerInt.PageBoundaryEpsilon ? height : null;
        }

        /// <summary>
        /// Whether a column that began at <paramref name="start"/> and stopped at <paramref name="stop"/> holds nothing but the beginning of something that is to be kept in one piece:
        /// a box that avoids a break inside it, fewer lines than <c>orphans</c> asks for, the caption of a table, or a heading without what it is a heading of. It has room
        /// in columns <paramref name="height"/> high.
        /// </summary>
        private static bool HoldsOnlyWhatGoesOnWhole(BreakToken? start, BreakToken? stop, double boxTop, double height)
        {
            return WhereItStoppedAfterItBegan(start, stop) is { } column && StopsInTheFirstPiece(column.Stop, column.First, boxTop, height);
        }

        /// <summary>
        /// Where a column stopped, in the box that held what it began with, and the index of that child there. Null where the break is forced or is one for a box that
        /// spans the columns, and where what the column began with is the rest of something.
        /// </summary>
        private static (BlockBreakToken Stop, int First)? WhereItStoppedAfterItBegan(BreakToken? start, BreakToken? stop)
        {
            var from = start as BlockBreakToken;
            var to = stop as BlockBreakToken;

            if (to is null or { EscapesNestedFragmentainer: true } or { OwesOnlyDeferredFloats: true } || IsColumnSpanBoundary(to) || EndsAtAForcedColumnBreak(to)) return null;
            if (start is null) return to.Floats is null ? (to, 0) : null;

            while (from is { IsBreakBefore: false })
            {
                if (to is not { IsBreakBefore: false } || !ReferenceEquals(from.Box, to.Box) || from.ResumeChildIndex != to.ResumeChildIndex) return null;

                from = from.ChildToken as BlockBreakToken;
                to = to.ChildToken as BlockBreakToken;
            }

            return from is { Floats: null } && to is { Floats: null } && ReferenceEquals(from.Box, to.Box) ? (to, from.ResumeChildIndex) : null;
        }

        /// <summary>
        /// The height a column would have to have for the headings it holds nothing but to have below them what they are the headings of, which went to the next one; zero where it
        /// holds something else. A heading the column begins with cannot go there with it, and a balanced container that chose lower columns takes this height instead.
        /// </summary>
        private static double HeightForWhatItsHeadingsAreOf(BreakToken? start, BreakToken? stop, double boxTop, double tried)
        {
            if (WhereItStoppedAfterItBegan(start, stop) is not ({ } at, var first)) return 0;

            while (true)
            {
                CssBox? last = null;

                for (var i = first; i < at.ResumeChildIndex; i++)
                {
                    var child = at.Box.Boxes[i];
                    if (!BreakPropagation.IsInFlow(child)) continue;
                    if (last is not null && !BreakPropagation.KeepsTogether(last, child, FragmentationContext.Column)) return 0;

                    last = child;
                }

                if (at.IsBreakBefore) return last is null ? 0 : HeightDownToWhatTheHeadingsAreOf(at, last, boxTop, tried);

                if (last is not null || at.ChildToken is not BlockBreakToken { Floats: null } inside) return 0;

                (at, first) = (inside, 0);
            }
        }

        private static double HeightDownToWhatTheHeadingsAreOf(BlockBreakToken stop, CssBox last, double boxTop, double tried)
        {
            var bottom = last.ActualBottom - boxTop;
            var needed = 0.0;

            // A heading above another one stays with that and with what follows it. Those below the break have the height they were measured with.
            for (var i = stop.ResumeChildIndex; i < stop.Box.Boxes.Count; i++)
            {
                var next = stop.Box.Boxes[i];
                if (!BreakPropagation.IsInFlow(next)) continue;
                if (!BreakPropagation.KeepsTogether(last, next, FragmentationContext.Column)) break;

                bottom += Math.Max(last.ActualMarginBottom, next.ActualMarginTop);
                needed = bottom + next.HeightOfWhatItBeginsWith;
                bottom += next.ActualBottom - next.Location.Y;
                last = next;
            }

            // Where it had no room in that height a little more is tried.
            return needed == 0 || needed > tried ? needed : tried + last.ActualLineHeight / 2;
        }

        /// <summary>
        /// Whether the box that stopped at <paramref name="stop"/> has nothing between its child at <paramref name="first"/> and the break but what stays with the boxes after it,
        /// and the break is before content that is to be kept in one piece with the lines above it.
        /// </summary>
        private static bool StopsInTheFirstPiece(BlockBreakToken stop, int first, double boxTop, double height)
        {
            CssBox? earlier = null;
            CssBox? heading = null;

            for (var i = first; i <= stop.ResumeChildIndex && i < stop.Box.Boxes.Count; i++)
            {
                var child = stop.Box.Boxes[i];
                if (!BreakPropagation.IsInFlow(child)) continue;
                if (earlier is not null && !BreakPropagation.KeepsTogether(earlier, child, FragmentationContext.Column)) return false;

                if (i < stop.ResumeChildIndex) heading = child;
                earlier = child;
            }

            // A heading goes on where it finds room above what it is the heading of.
            if (stop.IsBreakBefore) return heading is null || HeightDownToWhatTheHeadingsAreOf(stop, heading, boxTop, 0) <= height + HtmlContainerInt.PageBoundaryEpsilon;
            if (stop.ChildToken is not { } inside) return false;

            var box = stop.Box.Boxes[stop.ResumeChildIndex];
            if (BreakValues.AvoidsBreak(box.BreakInside.Value, FragmentationContext.Column) && box.UndividedHeight is { } undivided)
                return box.Location.Y - boxTop + undivided <= height + HtmlContainerInt.PageBoundaryEpsilon;

            return inside switch
            {
                BlockBreakToken block => StopsInTheFirstPiece(block, 0, boxTop, height),
                TableBreakToken table => table.HasNoRowYet || table.ResumeRowIndex == 0 && AnyHasNoRoom(table),
                _ => CssBox.HasNoRoomForItsBeginning(inside)
            };

            static bool AnyHasNoRoom(TableBreakToken table)
            {
                foreach (var cell in table.UnfinishedCells)
                {
                    if (CssBox.HasNoRoomForItsBeginning(cell.Token)) return true;
                }

                return false;
            }
        }
    }
}

using PeachBrackets.Css;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;

namespace PeachBrackets.Html.Dom
{
    /// <summary>The last line of a block at the foot of a page, and the edge of the box around it.</summary>
    internal static partial class CssLayoutEngine
    {
        /// <summary>
        /// Takes a break before the last line of <paramref name="blockBox"/> where the line fits the page or column being filled and the bottom edge of the box around it does not.
        /// There is no place for a break between the two (css-break-3 section 4.1, class C): the edge went on alone, and the next page began with a strip of an empty box.
        /// </summary>
        /// <remarks>
        /// Asked once the flow has placed all of its content, since only then is the line the last one. The lines that go with it for <c>widows</c> are found as for any
        /// other break, when the block ends.
        /// </remarks>
        private static void BreakBeforeALastLineWithoutItsEdge(CssBox blockBox, CssLineBoxCoordinates coordinates, bool isTheOnlyLineOfThePass)
        {
            if (coordinates is not { Break: null, ClampedStop: false, Fragmentainer: not null, Line: { FlowTop: { } lineTop } line }
                || blockBox.IsFixed || blockBox.WritingMode.Value.IsVertical()
                || blockBox.HtmlContainer is not { HasRealPageGrid: true, SuppressWordPageBreaks: false, CurrentFragmentainer: { } filling } container
                || line.Words.TrueForAll(static word => word.IsLineBreak) && !HoldsAnAtomicInline(line)) return;

            var edge = VisibleEdgeBelow(blockBox, coordinates.MaxBottom);
            if (edge <= 0) return;

            var (clonedTop, clonedBottom) = MonolithicContent.ClonedBlockInsets(blockBox, container);
            var slot = container.SlotStartingAt(lineTop);
            var reservedEnd = clonedBottom + filling.BandEndInsetOf(slot);
            var (bottom, depth) = (coordinates.MaxBottom + edge, coordinates.MaxBottom + edge - lineTop);
            var band = filling.HasOwnBand ? filling.Band : container.BandBeingFilled(lineTop, container.BandStartingAt(lineTop));

            // One that a fresh page would not hold either, or that is the first on its page, stays where it is and the edge goes on without it.
            if (!HtmlContainerInt.FallsPast(bottom + reservedEnd, band)
                || MonolithicContent.FitsNoFragmentainer(depth, clonedTop, container.ReservedOnEveryPage(lineTop, reservedEnd), container)
                || (filling.HasOwnBand && !MonolithicContent.FitsInBand(depth, clonedTop, reservedEnd, filling.FreshPageBandHeight ?? filling.BandHeight))
                || isTheOnlyLineOfThePass
                || lineTop - filling.ResumeContentInset - band.Top <= HtmlContainerInt.PageBoundaryEpsilon) return;

            coordinates.Break = new InlineBreakToken(
                blockBox, HtmlContainerInt.FallsPast(bottom + reservedEnd, container.BandOfSlot(slot)) ? slot + 1 : slot, [], coordinates.LineStartOrdinal, CompletedLineCount: 0,
                FollowsForcedBreak: line.FollowsForcedBreak, ConsecutiveHyphenatedLines: coordinates.ConsecutiveHyphenatedLines);
        }

        /// <summary>
        /// Where the visible edge below the last line of <paramref name="item"/> ends, which that line does not go without (<see cref="VisibleEdgeBelow"/>), or null where it has none
        /// or more than what the item may not be left without (which ends at <paramref name="firstContentBottom"/>) comes before that line.
        /// </summary>
        internal static double? BottomOfTheEdgeBelowItsFirstContent(CssBox item, double firstContentBottom)
        {
            var last = item;
            while (last.LineBoxes.Count == 0 && BreakPropagation.LastInFlowChild(last) is { } inner) last = inner;

            if (last.LineBoxes.Count == 0 || last.LineBoxes[^1].LineTop >= firstContentBottom) return null;

            var lineBottom = Math.Max(last.ClientBottom, last.LineBoxes[^1].LineTop);
            return VisibleEdgeBelow(last, lineBottom) is > 0 and var edge ? lineBottom + edge : null;
        }

        private static bool HoldsAnAtomicInline(CssLineBox line)
        {
            foreach (var box in line.Rectangles.Keys)
            {
                if (DomUtils.IsAtomicInline(box)) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether nothing but the edge of <paramref name="container"/>, a flexbox or a grid, is below <paramref name="item"/>, which ends at <paramref name="bottom"/> with its
        /// margin: it is the last of a column, or one of the last line or row, and not one that is shorter than the items beside it.
        /// </summary>
        private static bool EndsItsContainer(CssBox item, CssBox container, double bottom) =>
            container.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.Grid && !container.WritingMode.Value.IsVertical()
            && (container.FlexDirection.Value is FlexDirection.Column && container.DerivedStyle.ActualDisplay is Keywords.Flex
                ? container.FlexWrap.Value is FlexWrap.NoWrap && ReferenceEquals(BreakPropagation.LastInFlowChild(container), item)
                  && container.Boxes.TrueForAll(static other => other.Order is "0")
                : bottom >= container.ClientBottom - 0.5);

        /// <summary>Whether what is left of a paragraph after a break is text that has room on one line. Asked where the paragraph stops, before the rest is laid out.</summary>
        internal static bool HasOneLineLeft(InlineBreakToken stopped)
        {
            var (room, ordinal) = (stopped.Box.ClientRight - stopped.Box.ClientLeft, 0);

            return Has(stopped.Box) && ordinal > stopped.ResumeWordIndex;

            bool Has(CssBox box)
            {
                foreach (var child in box.Boxes)
                {
                    if (child.DerivedStyle.ActualDisplay == Keywords.None || CssBox.IsOutsideMarker(child)) continue;

                    if (child.IsFloated || child.IsExcludedFromFlow || child.IsBlock || IsPlacedAsOneWord(child)) return false;

                    foreach (var word in child.Words)
                    {
                        if (ordinal++ < stopped.ResumeWordIndex) continue;

                        // The line break that ended the line above is the first word of this one.
                        if (ordinal - 1 == stopped.ResumeWordIndex && word.IsLineBreak) continue;

                        room -= word.FullWidth;
                        if (word.IsLineBreak || room + word.ActualWordSpacing < 0) return false;
                    }

                    if (!Has(child)) return false;
                }

                return true;
            }
        }

        /// <summary>Gives the lines past the ones <see cref="FragmentainerContext.MostLines"/> allows to the next column, with the break.</summary>
        private static InlineBreakToken LeaveLinesForTheNextColumn(CssBox blockBox, FragmentainerContext? context, InlineBreakToken stopped, int completedLines)
        {
            if (context?.MostLines?.TryGetValue(blockBox, out var most) is not true || most < completedLines || blockBox.LineBoxes.Count <= most
                || !HtmlContainerInt.TryRebuildForBudget(stopped with { CompletedLineCount = blockBox.LineBoxes.Count }, blockBox, most, out var shorter)) return stopped;

            var goesOn = (InlineBreakToken)shorter;

            // The floats on those lines are placed again with them. One at the very place of the break was put on the line before it, unless that line had been ended by a line break.
            var lastLineIsEnded = most > 0 && blockBox.LineBoxes[most - 1].Words is [.., { IsLineBreak: true }];
            blockBox.FloatsKeptAtTheStop = [];
            blockBox.FloatsOfTheDiscardedLine ??= [];

            foreach (var (box, ordinal) in CssLayoutEngineColumns.FloatsAndBoxesOfTheFlow(blockBox))
            {
                if (!box.IsFloated || ordinal < goesOn.ResumeWordIndex) continue;
                if (ordinal == goesOn.ResumeWordIndex && !lastLineIsEnded && most > 0) blockBox.FloatsKeptAtTheStop.Add(box);
                else if (!blockBox.FloatsOfTheDiscardedLine.Contains(box)) blockBox.FloatsOfTheDiscardedLine.Add(box);
            }

            blockBox.DiscardLineBoxesFrom(most);
            return goesOn;
        }

        /// <summary>
        /// How far below the last line of <paramref name="block"/> the last border or background around it ends that begins to end with it: the paddings, borders and margins of the
        /// boxes it is the last content of. Zero where nothing is drawn there. Paddings alone may be cut by the foot of a page, as a margin is.
        /// </summary>
        /// <remarks>The edges of a table cell are those of its row, which the table's own engine ends, and the ones that <c>box-decoration-break: clone</c> repeats have their room on every page.</remarks>
        /// <param name="block">the block the line is in, or the table a last row is in</param>
        /// <param name="lineBottom">where the line or the row ends</param>
        internal static double VisibleEdgeBelow(CssBox block, double lineBottom)
        {
            var (visible, edge, margin) = (0d, 0d, 0d);

            for (var box = block; box is { IsRoot: false } && box.HtmlTag?.Name is not "body"; box = box.ParentBox!)
            {
                if (box.DerivedStyle.ActualDisplay == Keywords.TableCell || CssValueParser.IsValidLength(box.MinHeight)) break;

                // A flexbox or a grid writes the height it gave an item into the item. One as high as the row beside a longer item ends below its own text.
                if (box.ItemContentSizeEverPinned
                        ? CssValueParser.IsValidLength(box.HeightBeforeItemPin ?? Keywords.Auto)
                          || lineBottom + edge + margin + box.ActualPaddingBottom + box.ActualBorderBottomWidth < box.Location.Y + CssValueParser.ParseLength(box.Height, 0, box) + box.ActualBoxSizeIncludedHeight - 0.5
                        : HasDefiniteHeight(box)) break;

                if (box.BoxDecorationBreak.Value != BoxDecorationBreakMode.Clone)
                {
                    var own = box.ActualPaddingBottom + box.ActualBorderBottomWidth;

                    if (own > 0)
                    {
                        edge += margin + own;
                        margin = 0;
                        if (box.ActualBorderBottomWidth > 0 || box.HasOwnBackground) visible = edge;
                    }
                }

                if (box.IsOutOfFlow || DomUtils.IsAtomicInline(box) || box.ParentBox is not { } parent || parent.EstablishesMultiColumnContext
                    || !(box.PositionAssignedByEngine
                        ? EndsItsContainer(box, parent, lineBottom + edge + Math.Max(margin, box.ActualMarginBottom))
                        : ReferenceEquals(BreakPropagation.LastInFlowChild(parent), box))) break;

                margin = Math.Max(margin, box.ActualMarginBottom);
            }

            return visible;
        }
    }
}

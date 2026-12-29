using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PeachDrawing.Core;
using PeachBrackets.Css;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Dom
{
    internal static partial class CssLayoutEngine
    {
        /// <summary>How far above the baseline the letters of a base are taken to reach, and below it, in its em: what an ideograph and a capital with a mark take.</summary>
        private const double RubyBaseAscent = 0.89, RubyBaseDescent = 0.21;

        /// <summary>
        /// Puts the annotation of a ruby column over its base (css-ruby-1 section 3.4), once both are laid out one after the other. The annotation goes right over the letters of
        /// the base, into the space the line height leaves there and as much of what the line before leaves below its letters, so lines set with room for annotations keep their distance; the column is
        /// higher than the base only by what does not fit into that.
        /// </summary>
        /// <param name="column">the ruby column, laid out as a block container of the base and the annotation</param>
        /// <param name="line">the line the column is on, or null when that is not known yet</param>
        private static void ArrangeRubyColumn(CssBox column, CssLineBox? line)
        {
            if (column.Boxes is not [var baseBox, var annotation]) return;

            var isVertical = column.WritingMode.Value.IsVertical();
            var isUnder = annotation.RubyPosition.Value == RubyPositionMode.Under;
            var em = baseBox.GetEmHeight() * (column.HtmlContainer?.RenderContext.LayoutUnitsPerPoint ?? 1);
            var annotationSize = isVertical ? annotation.ActualBoxSizingWidth : annotation.ActualBoxSizingHeight;
            var baseSize = isVertical ? baseBox.ActualBoxSizingWidth : baseBox.ActualBoxSizingHeight;

            // What the line height leaves on either side of the letters. A character of a vertical line is centered on it.
            var letters = isVertical ? em : (RubyBaseAscent + RubyBaseDescent) * em;
            var leading = Math.Max(0, (baseBox.ActualLineHeight - letters) / 2);
            var baseline = isVertical ? null : BaselineAlignment.GetItemBaselineOffset(baseBox);
            var over = baseline - RubyBaseAscent * em ?? leading;
            var under = baseSize - over - letters;

            // The annotations inside the base are a part of it.
            foreach (var inner in AnnotationsWithin(baseBox))
            {
                over = Math.Min(over, isVertical ? baseBox.ActualRight - inner.ActualRight : inner.Location.Y - baseBox.Location.Y);
                under = Math.Min(under, isVertical ? inner.Location.X - baseBox.Location.X : baseBox.ActualBottom - inner.ActualBottom);
            }

            // Over the line there is as much room again below the letters of the line before, and for the first line in the margin or padding of its block.
            var before = isUnder ? 0 : line?.OwnerBox is { LineBoxes: [var first, ..] } block && ReferenceEquals(first, line)
                ? Math.Max(0, block.ActualMarginTop) + block.ActualPaddingTop
                : leading;
            if (!isVertical && line is not null) before = Math.Min(before, RoomAboveLine(column));

            var growth = Math.Max(0, annotationSize - (isUnder ? under : over) - before);

            if (isVertical)
            {
                // The line over side of a vertical line is its right one, whichever way the lines follow one another (css-writing-modes-4 section 6.3).
                var left = column.ClientLeft + (isUnder ? growth : 0);
                baseBox.OffsetLeft(left - baseBox.Location.X);
                annotation.OffsetLeft((isUnder ? left + under - annotationSize : left + baseSize - over) - annotation.Location.X);
                column.ActualRight = column.ClientLeft + baseSize + growth + column.ActualPaddingRight + column.ActualBorderRightWidth;
            }
            else
            {
                var top = column.ClientTop + (isUnder ? 0 : growth);
                baseBox.OffsetTop(top - baseBox.Location.Y);
                annotation.OffsetTop((isUnder ? top + baseSize - under : top + over - annotationSize) - annotation.Location.Y);
                column.ActualBottom = column.ClientTop + baseSize + growth + column.ActualPaddingBottom + column.ActualBorderBottomWidth;
            }
        }

        /// <summary>How far below the top of its page or column the line begins that holds <paramref name="column"/>: an annotation does not go above that.</summary>
        private static double RoomAboveLine(CssBox column)
        {
            if (column.HtmlContainer is not { HasRealPageGrid: true, CurrentFragmentainer: { } filling } container) return double.PositiveInfinity;

            var top = filling.HasOwnBand ? filling.BandTop : container.PageTopOf(container.SlotStartingAt(column.Location.Y));
            return Math.Max(0, column.Location.Y - top - filling.ResumeContentInset);
        }

        /// <summary>How far above its base the annotation begins that <paramref name="box"/> is in; 0 for anything else, and in vertical text, where an annotation stands beside its base.</summary>
        internal static double RubyRiseOf(CssBox box)
        {
            if (box.HtmlContainer is not { HasRuby: true } || box.WritingMode.Value.IsVertical()) return 0;

            var rise = 0d;
            for (var current = box; current.ParentBox is { } parent; current = parent)
            {
                if (parent is { IsRubyColumn: true, Boxes: [var baseBox, var annotation] } && ReferenceEquals(annotation, current))
                    rise += Math.Max(0, baseBox.Location.Y - annotation.Location.Y);
            }

            return rise;
        }

        private static IEnumerable<CssBox> AnnotationsWithin(CssBox box) =>
            box.Boxes.SelectMany(child => child is { IsRubyColumn: true, Boxes: [_, var annotation] } ? AnnotationsWithin(child).Append(annotation) : AnnotationsWithin(child));

        /// <summary>
        /// Lets an annotation longer than its base reach over the text on either side (css-ruby-1 section 4.4, <c>ruby-overhang: auto</c>), as far as the base leaves its end of the column empty, by at
        /// most half the size of the annotation's letters, and over text no larger than that of the base: the margins of the column take that much back.
        /// </summary>
        private static async ValueTask LetRubyOverhang(Canvas g, CssBox column, bool vertical)
        {
            if (column.Boxes is not [var baseBox, var annotation]) return;

            var unitsPerPoint = column.HtmlContainer?.RenderContext.LayoutUnitsPerPoint ?? 1;
            var length = 0d;
            if (!annotation.IsOutOfFlow && baseBox.Boxes.Count > 0)
            {
                var free = vertical
                    ? await LengthOfWords(g, annotation) - await LengthOfWords(g, baseBox)
                    : await GetMaxContentWidth(g, annotation) - await GetMaxContentWidth(g, baseBox);
                length = Math.Max(0, Math.Min(free / unitsPerPoint * RubyShareBefore(baseBox, 0, OpportunitiesWithin(baseBox)), annotation.GetEmHeight() / 2));
            }

            var before = length > 0 && TakesOverhang(column, before: true) ? -length : 0;
            var after = length > 0 && TakesOverhang(column, before: false) ? -length : 0;
            if (vertical)
            {
                column.MarginTop = MarginOf(before);
                column.MarginBottom = MarginOf(after);
            }
            else
            {
                column.MarginLeft = MarginOf(before);
                column.MarginRight = MarginOf(after);
            }
        }

        /// <summary>How long the words of <paramref name="box"/> are along a line of vertical text. Their width is only that until they are placed, then it is how thick they stand in the line.</summary>
        private static async ValueTask<double> LengthOfWords(Canvas g, CssBox box)
        {
            await MeasureWords(box, g);
            return LengthWithin(box);

            double LengthWithin(CssBox root) =>
                root.Words.Sum(word => NaturalWordSize(g, word).Width + word.FullWidth - word.Width)
                + root.Boxes.Where(static child => !child.IsOutOfFlow && child.DerivedStyle.ActualDisplay != Keywords.None).Sum(LengthWithin);
        }

        private static CssProperty<CssKeywordOrValue<AutoKeyword, LengthOrCalc>> MarginOf(double points) =>
            CssKeywordOrValueParser.FromCssText<AutoKeyword, LengthOrCalc>(points.ToString("0.###", CultureInfo.InvariantCulture) + "pt",
                Map.AutoKeywords, CssValueParser.TryParseLengthOrCalc, AutoKeyword.Auto);

        private static int OpportunitiesWithin(CssBox box)
        {
            CssRect? previous = null;
            var count = 0;
            Walk(box);

            return count;

            void Walk(CssBox within)
            {
                foreach (var word in within.Words)
                {
                    if (previous is not null && (word.HasSpaceBefore || IsJustificationOpportunity(previous, word))) count++;
                    previous = word;
                }

                foreach (var child in within.Boxes)
                {
                    if (child.DerivedStyle.ActualDisplay != Keywords.None && !child.IsOutOfFlow) Walk(child);
                }
            }
        }

        /// <summary>The box with the content of the line right before <paramref name="box"/> (<paramref name="before"/>) or right after it: one that holds words, or an atomic inline-level one.</summary>
        private static CssBox? NeighborOnLine(CssBox box, bool before)
        {
            while (true)
            {
                if (box.ParentBox is not { } parent) return null;

                // What is not shown, such as the parentheses of a ruby element, is not between them.
                var step = before ? -1 : 1;
                var next = parent.Boxes.IndexOf(box) + step;
                while (next >= 0 && next < parent.Boxes.Count && parent.Boxes[next].DerivedStyle.ActualDisplay == Keywords.None) next += step;

                if (next >= 0 && next < parent.Boxes.Count)
                {
                    box = parent.Boxes[next];
                    break;
                }

                if (!parent.IsInline || DomUtils.IsAtomicInline(parent)) return null;

                box = parent;
            }

            while (box is { IsInline: true, Words.Count: 0, Boxes.Count: > 0 } && !DomUtils.IsAtomicInline(box))
                box = box.Boxes[before ? ^1 : 0];

            return box.IsInline && !box.IsOutOfFlow && box.DerivedStyle.ActualDisplay != Keywords.None ? box : null;
        }

        /// <summary>Whether what comes right before a ruby column, or right after it, is text its annotation may hang over.</summary>
        private static bool TakesOverhang(CssBox column, bool before) =>
            NeighborOnLine(column, before) is { Words.Count: > 0 } text && !DomUtils.IsAtomicInline(text) && text.GetEmHeight() <= column.GetEmHeight()
            && text.Words[before ? ^1 : 0] is { IsImage: false, IsLineBreak: false };

        /// <summary>The width of the ruby column after <paramref name="word"/>, the last one of its box, when a line may not end between the two: an opening bracket goes with its base.</summary>
        private static async ValueTask<double> RubyWidthGluedAfter(Canvas g, CssBox box, CssRect word)
        {
            if (word is not CssRectWord || box.HtmlContainer is not { HasRuby: true } || NeighborOnLine(box, before: false) is not { IsRubyColumn: true } column) return 0;

            var width = await GetMaxContentWidth(g, column);
            return FirstWordOf(column.Boxes[0]) is { } first && !HasOrdinaryWrapOpportunityBefore(word, first) ? width : 0;
        }

        /// <summary>The width of the word after a ruby column when a line may not end between the two: a comma goes with the base before it.</summary>
        private static async ValueTask<double> WordWidthGluedAfterRuby(Canvas g, CssBox column)
        {
            if (!column.IsRubyColumn || NeighborOnLine(column, before: false) is not { Words: [CssRectWord, ..] } text) return 0;

            await text.MeasureWordsSize(g);
            return LastWordOf(column.Boxes[0]) is { } last && !HasOrdinaryWrapOpportunityBefore(last, text.Words[0]) ? text.Words[0].Width : 0;
        }

        private static CssRect? FirstWordOf(CssBox box) => box.Words.Count > 0 ? box.Words[0] : box.Boxes.Select(FirstWordOf).FirstOrDefault(word => word is not null);

        private static CssRect? LastWordOf(CssBox box) => box.Words.Count > 0 ? box.Words[^1] : box.Boxes.Select(LastWordOf).LastOrDefault(word => word is not null);

        /// <summary>
        /// Gives the shorter of the base and the annotation of a vertical ruby column the length of the other. A block of vertical text is as long as what it holds, where a horizontal one
        /// fills the width of the column, so there was nothing to place the shorter one in.
        /// </summary>
        private static async ValueTask EvenOutVerticalRubyColumn(Canvas g, CssBox column)
        {
            if (column.Boxes is not [var baseBox, var annotation] || !column.WritingMode.Value.IsVertical()) return;

            var difference = annotation.ActualBoxSizingHeight - baseBox.ActualBoxSizingHeight;
            if (Math.Abs(difference) < 0.01) return;

            var (shorter, longer) = difference > 0 ? (baseBox, annotation) : (annotation, baseBox);
            var length = longer.ActualBoxSizingHeight / (column.HtmlContainer?.RenderContext.LayoutUnitsPerPoint ?? 1);
            shorter.Height = length.ToString("0.###", CultureInfo.InvariantCulture) + "pt";
            await LayoutContentUnbroken(g, column);
            shorter.Height = Keywords.Auto;
        }

        /// <summary>How far the annotation of a ruby column of vertical text hangs over what follows, which it does not do at the end of a line.</summary>
        private static double RubyOverhangAtLineEnd(CssRect word, WritingModeFrame frame) =>
            word is CssRectAtomicInline { OwnerBox: { IsRubyColumn: true } column } ? -(frame.InlineStartIsBottom ? column.ActualMarginTop : column.ActualMarginBottom) : 0;

        /// <summary>Takes back what a ruby column of vertical text hangs over at its start, where it opens a line; false when that is nothing.</summary>
        private static bool EndRubyOverhangAtLineStart(CssRect word, WritingModeFrame frame)
        {
            if (word is not CssRectAtomicInline { OwnerBox: { IsRubyColumn: true } column, NaturalSize: { } size }) return false;

            var overhang = -(frame.InlineStartIsBottom ? column.ActualMarginBottom : column.ActualMarginTop);
            if (overhang <= 0) return false;

            if (frame.InlineStartIsBottom) column.MarginBottom = MarginOf(0);
            else column.MarginTop = MarginOf(0);

            word.NaturalSize = (size.Width + overhang, size.Height);
            return true;
        }

        /// <summary>The first or last word of the base of a ruby column, or null when <paramref name="box"/> is not one or its base holds no text of its own.</summary>
        private static CssRect? EdgeWordOfRubyBase(CssBox? box, bool last) =>
            box is { IsRubyColumn: true, Boxes: [{ LineBoxes: [.., var line] } baseBox, _] } ? last ? line.Words.LastOrDefault() : baseBox.LineBoxes[0].Words.FirstOrDefault() : null;

        /// <summary>
        /// Places what a base or an annotation holds in its ruby column, as <c>ruby-align</c> says (css-ruby-1 section 4.3): the shorter of the two is spread over the length of the
        /// other where its text may be stretched, which is between CJK characters and at spaces, and is centered where it may not.
        /// </summary>
        private static void ApplyRubyAlignment(CssLineBox line)
        {
            var leftover = line.AlignmentRight - LineContentEnd(line);
            var items = LineItemsOf(line);
            if (leftover <= 0 || items.Count == 0) return;

            var opportunities = CountJustificationOpportunities(line);
            var seen = 0;
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0 && IsJustificationOpportunityBetween(items[i - 1], items[i])) seen++;

                var offset = leftover * RubyShareBefore(line.OwnerBox, seen, opportunities);
                if (items[i].Word is { } word) word.Left += offset;
                else MoveAtomicLineUnit(line, items[i].Unit!, offset);
            }
        }

        /// <summary><see cref="ApplyRubyAlignment"/> for a line of vertical text, where a box is one of the words.</summary>
        private static void ApplyVerticalRubyAlignment(CssLineBox line, WritingModeFrame frame, double clientTop, double clientBottom)
        {
            if (line.Words.Count == 0) return;

            var (contentTop, contentBottom) = GetColumnContentExtent(line, frame);
            var leftover = Math.Max(0, clientBottom - clientTop - (contentBottom - contentTop));
            var anchor = frame.InlineStartIsBottom ? clientBottom - contentBottom : clientTop - contentTop;
            var opportunities = 0;
            for (var i = 1; i < line.Words.Count; i++)
            {
                if (IsJustificationOpportunity(line.Words[i - 1], line.Words[i])) opportunities++;
            }

            var seen = 0;
            for (var i = 0; i < line.Words.Count; i++)
            {
                if (i > 0 && IsJustificationOpportunity(line.Words[i - 1], line.Words[i])) seen++;

                var offset = leftover * RubyShareBefore(line.OwnerBox, seen, opportunities);
                line.Words[i].Top += anchor + (frame.InlineStartIsBottom ? -offset : offset);
            }
        }

        /// <summary>The part of the free length of a ruby column that goes before an item with <paramref name="seen"/> of the <paramref name="opportunities"/> on its line before it.</summary>
        private static double RubyShareBefore(CssBox box, int seen, int opportunities) => box.RubyAlign.Value switch
        {
            RubyAlignMode.Start => box.Direction.Value == DirectionMode.Rtl && !box.WritingMode.Value.IsVertical() ? 1 : 0,
            RubyAlignMode.SpaceBetween when opportunities > 0 => (double)seen / opportunities,
            RubyAlignMode.SpaceAround => (seen + 0.5) / (opportunities + 1),
            _ => 0.5
        };
    }
}

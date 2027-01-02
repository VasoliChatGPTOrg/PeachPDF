using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Utils;
using System;

namespace PeachBrackets.Html.Parse
{
    internal sealed partial class DomParser
    {
        /// <summary>
        /// Gives every inline box that has nothing in it, but a margin, border or padding along the line, a word without text, so that it takes its place on a line and is drawn there.
        /// </summary>
        /// <remarks>
        /// A line is made of words, and the rectangles of an inline box are those around its words: <c>&lt;span class="blank"&gt;&lt;/span&gt;</c> with a border, or a
        /// <c>::before</c> of <c>content: ""</c> with one, would take the room of its edges and draw nothing. An inline without edges is left alone: it does not
        /// show, and a line with nothing else is treated as not existing (CSS 2.1 §9.4.2).
        /// </remarks>
        private static void GiveEmptyInlinesAPlace(CssBox box)
        {
            if (box is CssBoxSvg or CssBoxMath or CssBoxMarker) return;

            // A line break moved out of a child comes right after it, and is visited next.
            for (var i = 0; i < box.Boxes.Count; i++)
                GiveEmptyInlinesAPlace(box.Boxes[i]);

            if (box.DerivedStyle.ActualDisplay is Keywords.ListItem) GiveAnEmptyListItemALine(box);

            if (box.DerivedStyle.ActualDisplay != Keywords.Inline || !box.IsInline || DomUtils.IsAtomicInline(box) || box.IsBrElement || box.HtmlTag is null && !box.IsPseudoElement) return;

            var endsWithAnEdge = HasEdgeAt(box.ComputedStyle, LogicalPropertyResolver.InlineEnd(box.WritingMode.Value, box.Direction.Value));
            if (endsWithAnEdge) EndBeforeItsLastLineBreak(box);

            if (!endsWithAnEdge && !HasEdgeAt(box.ComputedStyle, LogicalPropertyResolver.InlineStart(box.WritingMode.Value, box.Direction.Value))) return;

            if (!HoldsNothingOnTheLine(box)) return;

            // Beside other boxes (collapsed white space, a float) the word needs a box of its own.
            var holder = box.Boxes.Count == 0 ? box : CssBox.CreateBox(box);
            holder.Words.Add(new CssRectWord(holder, string.Empty, hasSpaceBefore: false, hasSpaceAfter: false)
            {
                StandsForAnEmptyInline = true,
                SuppressWrapBefore = true,
                BidiLevel = box.Direction.Value == DirectionMode.Rtl ? (byte)1 : (byte)0
            });
        }

        /// <summary>
        /// Gives a list item with an outside marker and nothing else to show a line, which is the one the marker stands on: the item is as high as that line, and the marker of the
        /// next one is below it (<see href="https://www.w3.org/TR/css-lists-3/#list-style-position-outside">CSS Lists 3 section 3.5</see>).
        /// </summary>
        private static void GiveAnEmptyListItemALine(CssBox item)
        {
            if (item.Boxes.Find(CssBox.IsOutsideMarker) is not CssBoxMarker marker || marker is { Words.Count: 0, MarkerShape: null, ContentImage: null } || !HoldsNothingInTheFlow(item)) return;

            // Before the blocks of the item, whose margins are below the line; after what is out of the flow, which stands beside it.
            var first = item.Boxes.Find(static child => !child.IsInline && !child.IsOutOfFlow && !child.IsFloated && child.DerivedStyle.ActualDisplay != Keywords.None);
            var holder = CssBox.CreateBox(first is null ? item : CssBox.CreateBlock(item, null, first));
            holder.Words.Add(new CssRectWord(holder, string.Empty, hasSpaceBefore: false, hasSpaceAfter: false)
            {
                StandsForAnEmptyInline = true,
                BidiLevel = item.Direction.Value == DirectionMode.Rtl ? (byte)1 : (byte)0
            });
        }

        /// <summary>Whether nothing of <paramref name="box"/> takes room in the flow: no text, no picture, no edges and no height of its own.</summary>
        private static bool HoldsNothingInTheFlow(CssBox box)
        {
            if (box.ContentImage is not null || !box.Words.TrueForAll(static word => word.IsSpaces && !word.IsLineBreak) || box.PreservesSpaces && box.Text is { Length: > 0 }) return false;

            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsFloated || child.IsOutOfFlow || CssBox.IsOutsideMarker(child)) continue;
                if (child.IsBrElement || child.DerivedStyle.ActualDisplay is not (Keywords.Inline or Keywords.Block or Keywords.ListItem) || child.GetType() != typeof(CssBox)) return false;
                if (!child.IsInline && (CssValueParser.IsValidLength(child.Height) || IsNotZero(child.MinHeight) || TakesRoomAt(child.ComputedStyle, PhysicalSide.Top) || TakesRoomAt(child.ComputedStyle, PhysicalSide.Bottom))) return false;
                if (!HoldsNothingInTheFlow(child)) return false;
            }

            return true;
        }

        /// <summary>
        /// Moves a <c>&lt;br&gt;</c> that ends an inline box behind the box. The line ends at the break and so does the box, whose end edge belongs to that line and not to the next one.
        /// </summary>
        private static void EndBeforeItsLastLineBreak(CssBox box)
        {
            var at = box.Boxes.Count - 1;
            while (at >= 0 && box.Boxes[at] is { HtmlTag: null, IsPseudoElement: false, PreservesSpaces: false, Text: not null, Boxes.Count: 0, IsSpaceOrEmpty: true }) at--;
            if (at < 0 || !box.Boxes[at].IsBrElement || box.ParentBox is not { } parent) return;

            var behind = parent.Boxes.IndexOf(box) + 1;
            foreach (var moved in box.Boxes.GetRange(at, box.Boxes.Count - at))
            {
                moved.ParentBox = parent;
                parent.Boxes.Remove(moved);
                parent.Boxes.Insert(behind++, moved);
            }
        }

        private static bool HoldsNothingOnTheLine(CssBox box)
        {
            if (box.ContentImage is not null || !box.Words.TrueForAll(word => word.IsSpaces && !word.IsLineBreak)) return false;

            foreach (var child in box.Boxes)
            {
                if (child.DerivedStyle.ActualDisplay == Keywords.None || child.IsFloated || child.IsAbsolutelyPositioned) continue;
                if (!child.IsInline || DomUtils.IsAtomicInline(child) || child.IsBrElement || child.PreservesSpaces && child.Text is { Length: > 0 } || !HoldsNothingOnTheLine(child)) return false;
            }

            return true;
        }

        /// <summary>Whether a box of <paramref name="style"/> has a margin, a border or padding on <paramref name="side"/>.</summary>
        private static bool HasEdgeAt(ComputedStyle style, PhysicalSide side) => TakesRoomAt(style, side) || IsNotZero(side switch
        {
            PhysicalSide.Left => style.BoxModel.MarginLeft.ToString(),
            PhysicalSide.Right => style.BoxModel.MarginRight.ToString(),
            PhysicalSide.Top => style.BoxModel.MarginTop.ToString(),
            _ => style.BoxModel.MarginBottom.ToString()
        });

        /// <summary>Whether a box of <paramref name="style"/> has a border or padding on <paramref name="side"/>.</summary>
        private static bool TakesRoomAt(ComputedStyle style, PhysicalSide side)
        {
            var (padding, border, width) = side switch
            {
                PhysicalSide.Left => (style.BoxModel.PaddingLeft.ToString(), style.Border.BorderLeftStyle.Value, style.Border.BorderLeftWidth.ToString()),
                PhysicalSide.Right => (style.BoxModel.PaddingRight.ToString(), style.Border.BorderRightStyle.Value, style.Border.BorderRightWidth.ToString()),
                PhysicalSide.Top => (style.BoxModel.PaddingTop.ToString(), style.Border.BorderTopStyle.Value, style.Border.BorderTopWidth.ToString()),
                _ => (style.BoxModel.PaddingBottom.ToString(), style.Border.BorderBottomStyle.Value, style.Border.BorderBottomWidth.ToString())
            };

            // The widths that are keywords (thin, medium, thick) are none of them zero.
            return IsNotZero(padding) || border is not (LineStyle.None or LineStyle.Hidden) && (IsNotZero(width) || !width.AsSpan().ContainsAnyInRange('0', '9'));
        }

        private static bool IsNotZero(string? value) => value.AsSpan().ContainsAnyInRange('1', '9');
    }
}

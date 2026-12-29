using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;

namespace PeachBrackets.Html.Dom
{
    internal partial class CssBox
    {
        /// <summary>
        /// The room along the inline axis (physical height) of a vertical box whose own inline size is not known before its content is laid out: what its lines wrap against,
        /// given by the vertical box that holds it. The box ends as long as its content. Null in a box that stands in horizontal flow, and in one whose size is known
        /// (<see cref="StripInlineExtent"/>).
        /// </summary>
        internal double? VerticalInlineRoom
        {
            get => _rare?.VerticalInlineRoom;
            set
            {
                if (_rare is null)
                {
                    if (value is null) return;
                    _rare = new BoxRareState();
                }

                _rare.VerticalInlineRoom = value;
            }
        }

        private double VerticalInlineEdges => ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

        /// <summary>The room for the lines of a vertical box when nothing states its inline size: what its container gives, else a page's height less the box's own edges.</summary>
        internal double VerticalLineRoom() => Math.Max(1, VerticalInlineRoom
            ?? (HtmlContainer?.PageSize.Height ?? 1) - VerticalInlineEdges - Math.Max(0, ActualMarginTop) - Math.Max(0, ActualMarginBottom));

        /// <summary>
        /// The root element and the body of a printed document are as long as the page along their lines, whatever they hold: their writing mode is that of the page
        /// (<see href="https://www.w3.org/TR/css-writing-modes-4/#principal-flow">CSS Writing Modes 4 section 8</see>), so they are not orthogonal flows sized to their content.
        /// </summary>
        private void StateInlineExtentOfThePrincipalFlow()
        {
            if (ParentBox is not null && ParentBox.WritingMode.Value.IsVertical()) return;

            VerticalInlineRoom = null;
            StripInlineExtent = null;

            if (HtmlContainer is not { HasRealPageGrid: true } container || CssValueParser.IsValidLength(Height) || !IsInFlow || !IsRootOrBodyOfTheDocument) return;

            var slot = container.SlotStartingAt(Location.Y);
            var bottom = ActualPaddingBottom + ActualBorderBottomWidth + Math.Max(0, ActualMarginBottom);
            for (var outer = ParentBox; outer is not null; outer = outer.ParentBox) bottom += outer.ActualPaddingBottom + outer.ActualBorderBottomWidth + Math.Max(0, outer.ActualMarginBottom);

            // The pages may differ in height (a first page with margins of its own) and the lines have one length.
            var height = Math.Min(container.BandOfSlot(slot).Height, Math.Min(container.BandOfSlot(slot + 1).Height, container.BandOfSlot(slot + 2).Height));
            var extent = height - (ClientTop - container.PageTopOf(slot)) - bottom;
            if (extent > 0) StripInlineExtent = extent;
        }

        private bool IsTheElement(string name) => HtmlTag?.Name.Equals(name, StringComparison.OrdinalIgnoreCase) == true;

        internal bool IsRootOrBodyOfTheDocument => IsTheElement("html") || IsTheElement("body") && ParentBox?.IsTheElement("html") == true;

        private bool IsInFlow => !IsOutOfFlow && !PositionAssignedByEngine;

        /// <summary>The content size along the lines that <paramref name="declared"/> states for this box, or null for one that states none (a percentage of an unknown size does not).</summary>
        private double? DeclaredVerticalInlineExtent(string declared, double? basis)
        {
            if (!CssValueParser.IsValidLength(declared) || basis is null && CssValueParser.DependsOnPercentage(declared)) return null;

            return CssValueParser.ParseLength(declared, basis ?? 0, this) + ActualBoxSizeIncludedHeight - VerticalInlineEdges;
        }

        /// <summary>
        /// States how long the lines of <paramref name="child"/>, a block of this vertical box, are: its own <c>height</c>, else the room this box has for it, which it fills when
        /// the size of this box is known (<paramref name="extent"/>) and only wraps against when it is not (<see href="https://www.w3.org/TR/css-writing-modes-4/#dimension-mapping">
        /// CSS Writing Modes 4 section 7.1</see>: the inline size of a block is the width rule of CSS 2.1 section 10.3.3 along the other axis).
        /// </summary>
        internal static void StateInlineExtentOf(CssBox child, double? extent, double room, double? percentageBasis)
        {
            child.StripInlineExtent = null;
            child.VerticalInlineRoom = null;
            if (!child.WritingMode.Value.IsVertical()) return;

            var available = room - child.VerticalInlineEdges - child.ActualMarginTop - child.ActualMarginBottom;
            var most = child.DeclaredVerticalInlineExtent(child.MaxHeight, percentageBasis) ?? double.PositiveInfinity;
            var least = child.DeclaredVerticalInlineExtent(child.MinHeight, percentageBasis) ?? 0;
            var own = child.DeclaredVerticalInlineExtent(child.Height, percentageBasis) ?? (extent is null ? null : available);

            if (own is { } known) child.StripInlineExtent = Math.Max(1, Math.Max(least, Math.Min(most, known)));
            else child.VerticalInlineRoom = Math.Max(1, Math.Max(least, Math.Min(most, available)));
        }

        /// <summary>Shares out what <paramref name="child"/> leaves of the inline axis of its container to its <c>auto</c> margins there (CSS 2.1 section 10.3.3 along the lines).</summary>
        private static void PlaceByAutoInlineMargins(CssBox child, double extent, bool startsAtBottom)
        {
            var (start, end) = startsAtBottom ? (child.MarginBottom.Value, child.MarginTop.Value) : (child.MarginTop.Value, child.MarginBottom.Value);
            if (!start.IsKeyword) return;

            var free = extent - (child.ActualBottom - child.Location.Y) - child.ActualMarginTop - child.ActualMarginBottom;
            if (free > 0) child.OffsetTop(end.IsKeyword ? free / 2 : free);
        }
    }
}

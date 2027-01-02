using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Utils;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Fragmentation
{
    /// <summary>
    /// Which break point a break value really states something about, per
    /// <see href="https://www.w3.org/TR/css-break-3/#break-between">CSS Fragmentation Level 3 §3.1</see>:
    /// a <c>break-before</c> on a container's <i>first</i> in-flow child, and a <c>break-after</c> on its
    /// <i>last</i>, are values at the break point before or after the <b>container</b>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Propagation moves the break, not only its target.</b> <c>CssBox.PerformLayoutPrologue</c> already
    /// resolves a first child's forced break against a predecessor found by climbing the same chain
    /// (<see cref="DomUtils.PrecedingBoxAcrossFirstChildChain"/>), which puts the break in the right place
    /// while leaving the containers the box begins where they were — so each of them spans the boundary and
    /// paints an empty stub of its own chrome on the page being left. Reading the value through the chain
    /// instead lets the outermost such container take the break, and the boxes inside it simply start where
    /// they always did relative to it.
    /// </para>
    /// <para>
    /// <b>Propagation stops before the fragmentation context root</b> (§3.1's "propagation stops before
    /// breaking through the nearest matching fragmentation context"), and before a box whose children a
    /// layout engine places for itself. The first is why a document whose very first element carries a
    /// forced break does not manufacture a blank page in front of itself: the chain reaches the root, finds
    /// nothing before it in the flow, and no break is taken. The second is the #166 engine-independence
    /// boundary — a multi-column child, for one, is positioned by its engine rather than by block flow, so a
    /// break travelling out of it would name a position the engine is about to overwrite. A forced page break
    /// at the edge of a flexbox, a grid, a table or a row goes out of it all the same: the container reads the
    /// values of the items, parts or cells there (<see cref="ItemsWhoseBreaksAreTheContainers"/>) and takes the break itself.
    /// </para>
    /// </remarks>
    internal static class BreakPropagation
    {
        /// <summary>
        /// Whether the break point before <paramref name="box"/> <i>is</i> the break point before its
        /// container — so a forced break there is taken by the container, and this box does not take one of
        /// its own.
        /// </summary>
        internal static bool PropagatesBreakBeforeOutward(CssBox box) =>
            CanTravelOutOf(box) && FirstInFlowChild(box.ParentBox!) == box;

        /// <summary>
        /// The break-after counterpart of <see cref="PropagatesBreakBeforeOutward"/>.
        /// </summary>
        internal static bool PropagatesBreakAfterOutward(CssBox box) =>
            CanTravelOutOf(box) && LastInFlowChild(box.ParentBox!) == box;

        /// <summary>
        /// The outermost box whose break point before it is the same one as before <paramref name="box"/> —
        /// <paramref name="box"/> itself when nothing propagates. This is the box that travels when the
        /// break is taken. A box that floats have pushed below the top of its container has a break point of its own (css-break-3 section 3.1, class C). Not a flex or grid item while its content is laid out where the engine placed it: the item stays and what begins it goes on.
        /// </summary>
        internal static CssBox AnchorForBreakBefore(CssBox box)
        {
            var anchor = box;

            while (PropagatesBreakBeforeOutward(anchor) && !anchor.ParentBox!.PositionAssignedByEngine && !anchor.FloatsPushItBelowTheTopOfItsContainer)
            {
                anchor = anchor.ParentBox!;
            }

            return anchor;
        }

        /// <summary>
        /// The break-after counterpart of <see cref="AnchorForBreakBefore"/>: the outermost box whose break
        /// point after it is the same one as after <paramref name="box"/>.
        /// </summary>
        internal static CssBox AnchorForBreakAfter(CssBox box)
        {
            var anchor = box;

            while (PropagatesBreakAfterOutward(anchor))
            {
                anchor = anchor.ParentBox!;
            }

            return anchor;
        }

        /// <summary>
        /// The forced break value that applies at the break point <i>before</i> <paramref name="box"/> —
        /// its own <c>break-before</c> combined with every value propagating outward to it from the chain
        /// of boxes it begins. Null when none of them is forced.
        /// </summary>
        internal static BreakMode? ForcedBreakBeforeAt(CssBox box, FragmentationContext context)
        {
            if (IsInertPageContext(box, context)) return null;

            var value = Forced(box.BreakBefore.Value, context);

            for (var child = FirstInFlowChild(box);
                 child is not null && PropagatesBreakBeforeOutward(child) && !IsARowOfCells(box, context);
                 child = FirstInFlowChild(child))
            {
                value = Combine(value, Forced(child.BreakBefore.Value, context));
                box = child;
            }

            foreach (var item in ItemsWhoseBreaksAreTheContainers(box, first: true, context)) value = Combine(value, ForcedBreakBeforeAt(item, context));

            return value;
        }

        /// <summary>Whether <paramref name="box"/> is a row of a table: its cells begin and end together, so a page break forced at the beginning of any of them is one before the row.</summary>
        private static bool IsARowOfCells(CssBox box, FragmentationContext context) =>
            context is FragmentationContext.Page && box.DerivedStyle.ActualDisplay is Keywords.TableRow;

        /// <summary>
        /// The items of <paramref name="container"/>, a flexbox or a grid, that begin it, or end it, and likewise the first or last part of a table and all cells of a row: a page break forced before the first of them or after the last is one before or
        /// after the container (<see href="https://www.w3.org/TR/css-flexbox-1/#pagination">css-flexbox-1 section 10</see>, css-grid-2 section 12), which has no content above or
        /// below it. Empty where the items are laid out in another order than they are in the document, and for a container that is not placed in the flow of blocks.
        /// </summary>
        internal static List<CssBox> ItemsWhoseBreaksAreTheContainers(CssBox container, bool first, FragmentationContext context)
        {
            if (IsARowOfCells(container, context)) return container.Boxes.FindAll(IsInFlow);

            // A table begins and ends with its rows, its header and footer, or a caption on that side.
            if (context is FragmentationContext.Page && container.DerivedStyle.ActualDisplay is Keywords.Table && IsInFlow(container) && !container.WritingMode.Value.IsVertical())
            {
                var parts = container.Boxes.FindAll(box => IsInFlow(box)
                    && (box.DerivedStyle.ActualDisplay is not Keywords.TableCaption || box.CaptionSide.Value is CaptionSideMode.Bottom != first));

                return parts.Count == 0 ? [] : [first ? parts[0] : parts[^1]];
            }

            if (context is not FragmentationContext.Page || container.DerivedStyle.ActualDisplay is not (Keywords.Flex or Keywords.Grid) || !IsInFlow(container)
                || container.WritingMode.Value.IsVertical()) return [];

            var items = container.Boxes.FindAll(IsInFlow);
            if (items.Count == 0) return [];

            if (container.DerivedStyle.ActualDisplay is Keywords.Flex)
            {
                if (container.FlexWrap.Value is FlexWrap.WrapReverse || container.FlexDirection.Value is FlexDirection.ColumnReverse) return [];
                if (container.FlexWrap.Value is FlexWrap.NoWrap && container.FlexDirection.Value is FlexDirection.Row or FlexDirection.RowReverse) return items;
            }

            if (items.Exists(static item => item.Order is not "0")) return [];

            // Which items stand beside the first one is not known yet. Where another asks for a left or a right page, its value may win over that of the first, and the line decides.
            if (first) return items.FindIndex(1, item => BreakValues.SideOf(Forced(item.BreakBefore.Value, context)) is not PageSide.Any) < 0 ? [items[0]] : [];
            if (container.DerivedStyle.ActualDisplay is Keywords.Flex && container.FlexDirection.Value is FlexDirection.Column) return [items[^1]];

            // The container is laid out when it is asked what comes after it: the last row is known.
            return items.FindAll(item => item.Location.Y < items[^1].ActualBottom && items[^1].Location.Y < item.ActualBottom);
        }

        /// <summary>
        /// The break-after counterpart of <see cref="ForcedBreakBeforeAt"/>, read through the chain of boxes
        /// <paramref name="box"/> ends.
        /// </summary>
        internal static BreakMode? ForcedBreakAfterAt(CssBox box, FragmentationContext context)
        {
            if (IsInertPageContext(box, context)) return null;

            var value = Forced(box.BreakAfter.Value, context);
            if (box.HtmlContainer is { HasFloatedBoxes: true } && DomUtils.ContainsItsFloats(box) && EndsWithAFloat(box)) return value;

            for (var child = LastInFlowChild(box);
                 child is not null && PropagatesBreakAfterOutward(child) && !IsARowOfCells(box, context);
                 child = LastInFlowChild(child))
            {
                value = Combine(value, Forced(child.BreakAfter.Value, context));
                box = child;
            }

            foreach (var item in ItemsWhoseBreaksAreTheContainers(box, first: false, context)) value = Combine(value, ForcedBreakAfterAt(item, context));

            return value;
        }

        /// <summary>
        /// Whether a float stands behind the last content of <paramref name="box"/>, which holds its floats (css 2.1 10.6.7): a break behind the content has the float below it,
        /// and what follows the box begins under that.
        /// </summary>
        private static bool EndsWithAFloat(CssBox box)
        {
            for (var last = LastInFlowChild(box); last is not null; (box, last) = (last, LastInFlowChild(last)))
            {
                if (box.Boxes.FindIndex(box.Boxes.IndexOf(last) + 1, static child => child.IsFloated && child.DerivedStyle.ActualDisplay != Keywords.None) >= 0) return true;
            }

            return false;
        }

        /// <summary>
        /// Whether a break between two siblings next to each other is to be avoided. Both are read through the boxes they end and begin with, and a forced break on either side
        /// takes precedence over an <c>avoid</c> on the other (§3.1).
        /// </summary>
        internal static bool KeepsTogether(CssBox earlier, CssBox later, FragmentationContext context) =>
            ForcedBreakAfterAt(earlier, context) is null && ForcedBreakBeforeAt(later, context) is null
            && (AvoidsBreakAfter(earlier, context) || AvoidsBreakBefore(later, context));

        /// <summary>
        /// Whether a break after <paramref name="box"/> is to be avoided, also for its last child: a heading in a box of its own. One that can be divided above that child does not go
        /// to the next page as a whole for it.
        /// </summary>
        internal static bool AvoidsBreakAfter(CssBox box, FragmentationContext context)
        {
            if (BreakValues.AvoidsBreak(box.BreakAfter.Value, context)) return true;
            if (box.DerivedStyle.ActualDisplay is Keywords.Flex or Keywords.Grid) return ItemsAvoidABreakAfter(box, context);
            if (LastInFlowChild(box) is not { } last || !PropagatesBreakAfterOutward(last) || !AvoidsBreakAfter(last, context)) return false;
            if (BreakValues.AvoidsBreak(box.BreakInside.Value, context)) return true;

            CssBox? earlier = null;
            foreach (var child in box.Boxes)
            {
                if (!IsInFlow(child)) continue;
                if (earlier is not null && !KeepsTogether(earlier, child, context)) return false;

                earlier = child;
            }

            return true;
        }

        /// <summary>
        /// The same for a flex or grid container. What a break after the items beside each other on one line is to do, is what any of them says: a heading with a date beside it.
        /// Where there are more lines than one, all of the items have to ask for it. The container is laid out when it is asked what comes after it: its lines are known.
        /// </summary>
        private static bool ItemsAvoidABreakAfter(CssBox container, FragmentationContext context)
        {
            var items = container.Boxes.FindAll(IsInFlow);
            var isOneRow = container.DerivedStyle.ActualDisplay is Keywords.Flex && container.FlexWrap.Value is FlexWrap.NoWrap
                && container.FlexDirection.Value is FlexDirection.Row or FlexDirection.RowReverse
                || items.Count > 0 && items.Max(static item => item.Location.Y) < items.Min(static item => item.ActualBottom);

            return items.Count > 0 && (isOneRow ? items.Exists(item => AvoidsBreakAfter(item, context)) : items.TrueForAll(item => AvoidsBreakAfter(item, context)));
        }

        /// <summary>
        /// The first of the boxes at the end of <paramref name="earlier"/> that are to stay with <paramref name="later"/>, its next sibling, where a break before it divides
        /// <paramref name="earlier"/>: a section that ends with the heading of the next one. Null when there is none, or where the whole box stays with it.
        /// </summary>
        internal static CssBox? HeadAtTheEndOf(CssBox earlier, CssBox later, FragmentationContext context)
        {
            if (ForcedBreakAfterAt(earlier, context) is not null || ForcedBreakBeforeAt(later, context) is not null || AvoidsBreakAfter(earlier, context)) return null;

            var last = LastInFlowChild(earlier);
            while (last is not null && PropagatesBreakAfterOutward(last) && !AvoidsBreakAfter(last, context)) last = LastInFlowChild(last);
            if (last is null || !PropagatesBreakAfterOutward(last)) return null;

            while (DomUtils.GetPreviousSibling(last, false) is { } above && KeepsTogether(above, last, context)) last = above;

            return last;
        }

        internal static bool AvoidsBreakBefore(CssBox box, FragmentationContext context) =>
            BreakValues.AvoidsBreak(box.BreakBefore.Value, context)
            || (FirstInFlowChild(box) is { } first && PropagatesBreakBeforeOutward(first) && AvoidsBreakBefore(first, context));

        /// <summary>
        /// Combines two forced break values that apply at one break point, per §3.1's "if multiple forced
        /// break values apply, all of them are honored".
        /// </summary>
        /// <remarks>
        /// A directional value forces a page break as well as naming a side, so it satisfies a plain
        /// <c>page</c> and wins over one outright. Two <i>conflicting</i> directional values cannot both be
        /// honored, and there §3.1 is explicit: the value on the latest element in flow wins — which, for a
        /// value travelling outward, is the deeper one. A page break subsumes a <c>column</c> one for the
        /// same reason a directional value subsumes <c>page</c>: honoring it honors both, since a column
        /// cannot span pages.
        /// </remarks>
        /// <param name="outer">the value already resolved for the enclosing box</param>
        /// <param name="inner">the value propagating outward from the box it begins, later in flow</param>
        private static BreakMode? Combine(BreakMode? outer, BreakMode? inner)
        {
            if (BreakValues.SideOf(inner) is not PageSide.Any) return inner;
            if (BreakValues.SideOf(outer) is not PageSide.Any) return outer;

            if (BreakValues.IsForcedPageBreak(inner)) return inner;
            if (BreakValues.IsForcedPageBreak(outer)) return outer;

            return outer ?? inner;
        }

        // Screen media has no pages: a break value about the page only has an effect in a paginated context (css-break-3 §3.1). Column
        // breaks, which a multi-column container still establishes, are asked in the Column context and are not affected.
        private static bool IsInertPageContext(CssBox box, FragmentationContext context) =>
            context is FragmentationContext.Page && box.HtmlContainer is { Continuous: true };

        private static BreakMode? Forced(BreakMode value, FragmentationContext context) =>
            BreakValues.IsForcedBreak(value, context) ? value : null;

        /// <summary>
        /// Whether a break value on <paramref name="box"/> may travel out to its parent at all — see the
        /// type's own remarks for the two things that stop it.
        /// </summary>
        private static bool CanTravelOutOf(CssBox box) =>
            IsInFlow(box)
            && box.ParentBox is { ParentBox: not null } parent
            && !MonolithicContent.PaginatesItsOwnContent(parent);

        internal static CssBox? FirstInFlowChild(CssBox box)
        {
            foreach (var child in box.Boxes)
            {
                if (IsInFlow(child)) return child;
            }

            return null;
        }

        internal static CssBox? LastInFlowChild(CssBox box)
        {
            for (var i = box.Boxes.Count - 1; i >= 0; i--)
            {
                if (IsInFlow(box.Boxes[i])) return box.Boxes[i];
            }

            return null;
        }

        /// <summary>
        /// The same set of boxes <see cref="DomUtils.GetPreviousSibling"/> walks with floats excluded, so
        /// "the first in-flow child" and "has no previous in-flow sibling" cannot name different boxes.
        /// </summary>
        /// <remarks>
        /// That is why an <c>outside</c> <c>::marker</c> is excluded here too: it is <c>Boxes[0]</c> of every
        /// list item, so counting it left the item's first <i>real</i> child looking like a second one, and
        /// §3.1's "a break before a container's own first in-flow child is the break point before the
        /// container" never fired for a list item. The item stayed behind as an empty stub of its own chrome
        /// with the bullet beside nothing, while its content — and no number — went to the next
        /// fragmentainer. A captioned table's grid decoration box (<see cref="CssBox.TableGridDecorationBox"/>,
        /// issue #721) is excluded for the identical reason: it is that table's own <c>Boxes[0]</c>, ahead of
        /// the caption a forced break-before/after should actually be read from and propagated on behalf of.
        /// So is the anonymous block around boxes that are out of the flow, a date in the margin of a block for one: it has no content of its own.
        /// </remarks>
        internal static bool IsInFlow(CssBox box) =>
            box.DerivedStyle.ActualDisplay != Keywords.None
            && box.Position.Value is not (PositionMode.Absolute or PositionMode.Fixed or PositionMode.Running)
            && !box.IsFloated
            && !CssBox.IsOutsideMarker(box)
            && !box.IsTableGridDecorationBox
            && !box.HoldsOnlyOutOfFlowBoxes;
    }
}

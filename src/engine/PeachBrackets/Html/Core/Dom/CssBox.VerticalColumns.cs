using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    internal partial class CssBox
    {
        /// <summary>
        /// The inline-axis extent (physical height) of the multi-column strip this box's content is being
        /// laid out in, set by <see cref="TryLayoutVerticalColumnsAsync"/> on a vertical-writing-mode
        /// multi-column container and passed down to the vertical block descendants it stacks.
        /// </summary>
        /// <remarks>
        /// A vertical box with an auto <c>height</c> normally wraps against one full page's depth and then
        /// shrinks to what it holds. Inside a column that is wrong on both counts: the column is the line
        /// length, and a block-level box stretches across it
        /// (<see href="https://www.w3.org/TR/css-multicol-1/#column-gaps-and-rules">css-multicol-1</see> §3 -
        /// a column is the containing block of what it holds). A box carrying this value treats its
        /// inline extent as definite and equal to it, exactly as if its <c>height</c> had been that length.
        /// Null everywhere else, which keeps every vertical box outside a column laid out as it always was.
        /// </remarks>
        internal double? StripInlineExtent
        {
            get => _rare?.StripInlineExtent;
            set
            {
                if (_rare is null)
                {
                    if (value is null) return;
                    _rare = new BoxRareState();
                }

                _rare.StripInlineExtent = value;
            }
        }

        /// <summary>
        /// The whole inline extent of a vertical multi-column container while it lays out its columns: what a
        /// <c>column-span: all</c> child stretches across, where its other children stretch across one column.
        /// </summary>
        internal double? ColumnsFullInlineExtent
        {
            get => _rare?.ColumnsFullInlineExtent;
            set
            {
                if (_rare is null)
                {
                    if (value is null) return;
                    _rare = new BoxRareState();
                }

                _rare.ColumnsFullInlineExtent = value;
            }
        }

        /// <summary>
        /// The rules between the strips of a vertical-writing-mode multi-column container: each is a
        /// horizontal line at <c>Y</c> from <c>Left</c> to <c>Right</c>, in document space. The
        /// counterpart of <see cref="ColumnRuleSegments"/>, whose lines are vertical.
        /// </summary>
        internal List<(double Y, double Left, double Right)>? BlockAxisColumnRuleSegments
        {
            get => _rare?.BlockAxisColumnRuleSegments;
            set
            {
                if (_rare is null)
                {
                    if (value is null) return;
                    _rare = new BoxRareState();
                }

                _rare.BlockAxisColumnRuleSegments = value;
            }
        }

        /// <summary>
        /// Lays out this vertical-writing-mode multi-column container's content in its columns, or returns
        /// <see langword="false"/> - having touched nothing - when it resolves to fewer than two columns.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Columns run along the container's inline axis (<see href="https://www.w3.org/TR/css-multicol-1/#column-gaps-and-rules">
        /// css-multicol-1</see>), which under <c>vertical-rl</c>/<c>vertical-lr</c> is physical Y, so the columns
        /// are horizontal strips stacked top to bottom; the content of each flows along the block axis
        /// (physical X: right to left for <c>vertical-rl</c>, left to right for <c>vertical-lr</c>) and is
        /// <i>fragmented</i> along it, so a column is as wide as the container's block size and a longer
        /// flow continues in the next strip.
        /// </para>
        /// <para>
        /// The flow is laid out once as one long strip with the column's inline size, by the same
        /// vertical line and block flow every other vertical box uses, and is then cut at the break
        /// points css-break-3 allows - between line boxes and between block siblings, honouring
        /// <c>break-before</c>/<c>break-after</c>/<c>break-inside</c> and <c>orphans</c>/<c>widows</c>.
        /// Cutting after layout instead of resuming a layout pass is what this engine can do here: a
        /// vertical box's fragmentation axis is its block axis, the one axis the page-grid fragmentainer
        /// bands do not describe, so the cut pieces are stated to the fragment emitter as nested
        /// fragmentainers (<c>RecordCapturedInstance</c>) with the geometry each piece ended up with.
        /// </para>
        /// </remarks>
        internal async ValueTask<bool> TryLayoutVerticalColumnsAsync(Canvas g)
        {
            var container = HtmlContainer;
            if (container is null) return false;

            ColumnsToCut = null;
            var heightIsAuto = !CssValueParser.IsValidLength(Height);
            var inline = heightIsAuto
                ? Math.Max(1, StripInlineExtent ?? VerticalLineRoom())
                : Math.Max(1, CssLayoutEngine.DefiniteContentHeight(this));

            var gap = CssLayoutEngineColumns.ColumnGap(this, inline);

            // A box that is as long as its content along the lines (a float, an inline-block, a flex item) is no longer than its columns need.
            if (heightIsAuto && StripInlineExtent is null && CssLayoutEngineColumns.ResolveColumns(this, inline, gap).Count >= 2)
            {
                inline = Math.Max(1, Math.Min(inline, await ExtentOfVerticalColumns(g)));
                gap = CssLayoutEngineColumns.ColumnGap(this, inline);
            }

            var (count, columnSize) = CssLayoutEngineColumns.ResolveColumns(this, inline, gap);
            (_rare ??= new BoxRareState()).VerticalColumnCount = count;
            if (count < 2 || columnSize <= 0) return false;

            var widthIsAuto = !CssValueParser.IsValidLength(Width);
            var frame = WritingModeFrame.For(this);
            var clientTop = ClientTop;
            var clientLeft = ClientLeft;
            var clientRight = ClientRight;
            var available = Math.Max(0, clientRight - clientLeft);

            // The width of a box of vertical text is that of its columns when none is stated. What is placed later (a cell, a flex item) has only a provisional one here, which does not limit them.
            if (widthIsAuto) available = Math.Max(available, container.PageSize.Width);

            // One long strip with the column's inline size: the container stands in for the column, which is
            // what every vertical block descendant measures its own inline size against.
            ActualBottom = clientTop + columnSize + ActualPaddingBottom + ActualBorderBottomWidth;
            StripInlineExtent = columnSize;
            ColumnsFullInlineExtent = inline;

            await LayOutAsOneLongColumn(g, clientLeft, clientRight);

            ResolvePendingVerticalStateWithinStrip(clientTop, columnSize);

            var axis = new VerticalColumnFlow.BlockAxis(clientLeft, clientRight, frame.BlockStartIsRight);
            var root = VerticalColumnFlow.Build(this, axis);

            var balances = ColumnFill.Value != ColumnFillMode.Auto;

            var (strips, used) = VerticalColumnFlow.PackAll(root, count, available, balances);

            // A box that begins the flow itself is as tall as the page, so that its notes stand beside its columns also when these need no second page.
            if (heightIsAuto && widthIsAuto && root.Kids.Count > 0
                && (StandsInAFlowThatGoesOnOverPages
                    || BeginsAFlowOfPages
                        && (IsRootOrBodyOfTheDocument || strips.Exists(strip => strip.Index >= count || strip.Opener is not null)
                            || container.HasFootnotes && container.FootnoteCallsIn(this).Count > 0)))
            {
                CssLayoutEngine.ShrinkAutoWidthTo(this, frame, root.Kids[^1].End);
                ActualBottom = clientTop + inline + ActualPaddingBottom + ActualBorderBottomWidth;
                StripInlineExtent = null;
                ColumnsFullInlineExtent = null;
                BlockAxisColumnRuleSegments = null;
                container.ClearCapturedInstances(this);
                ColumnsToCut = new VerticalColumnFlow.UncutColumns(count, columnSize, gap, inline, frame.InlineStartIsBottom, balances);
                return true;
            }

            var pitch = columnSize + gap;
            var inlineStartIsBottom = frame.InlineStartIsBottom;

            foreach (var strip in strips)
            {
                // A spanning child covers the whole inline axis; a column sits at its place along it, counted from
                // the inline start (the bottom edge under direction: rtl).
                strip.Height = strip.IsSpan ? inline : columnSize;
                strip.Dy = strip.IsSpan ? 0
                    : inlineStartIsBottom ? inline - columnSize - strip.Index * pitch
                    : strip.Index * pitch;
            }

            VerticalColumnFlow.Move(root, axis, strips);

            if (widthIsAuto)
            {
                CssLayoutEngine.ShrinkAutoWidthTo(this, frame, used);

                // The box may have been moved to its place in the containing block at the width it has now, and its content with it.
                var moved = MovedFrom(clientLeft, clientRight);
                axis = new VerticalColumnFlow.BlockAxis(clientLeft + moved, clientRight + moved, frame.BlockStartIsRight);
            }

            ActualBottom = clientTop + inline + ActualPaddingBottom + ActualBorderBottomWidth;
            StripInlineExtent = null;
            ColumnsFullInlineExtent = null;

            RecordVerticalColumnRules(strips, clientTop, gap, inlineStartIsBottom, axis);

            // Every strip is a fragmentainer (css-break-3 §2: "a column in multi-column layout"). A box cut
            // across strips has the geometry of its last piece alone, so each strip states what it holds.
            RecordStrips(root, axis, strips, clientTop);

            // Absolutely positioned children resolve against the container once it has its final size.
            await LayoutOutOfFlowChildrenAgain(g);

            return true;
        }

        /// <summary>Lays out the content of this vertical box as one column as long as it needs along the block axis, with the box itself left where it was: its width is settled from the columns.</summary>
        private async ValueTask LayOutAsOneLongColumn(Canvas g, double clientLeft, double clientRight)
        {
            var container = HtmlContainer!;
            var (left, right, sizeBefore) = (Location.X, ActualRight, container.ActualSize);

            var detached = container.DetachFragmentainer();
            var previousSuppress = container.SuppressWordPageBreaks;
            container.SuppressWordPageBreaks = true;

            try
            {
                if (DomUtils.ContainsInlinesOnly(this))
                {
                    await CssLayoutEngine.CreateVerticalLineBoxes(g, this);
                }
                else
                {
                    await LayoutVerticalBlockChildren(g);
                }
            }
            finally
            {
                container.RestoreFragmentainer(detached);
                container.SuppressWordPageBreaks = previousSuppress;
            }

            // The long strip is not a real extent of the document, and the box's own width is settled below
            // from the strips actually used - not from the length of the long one.
            container.ActualSize = sizeBefore;
            if (MovedFrom(clientLeft, clientRight) is var placed && placed != 0) OffsetLeft(-placed);
            Location = Location with { X = left };
            ActualRight = right;
        }

        /// <summary>How long the columns of this vertical box make it along the lines: as a horizontal one is wide, see <see cref="WidthOfColumns"/>.</summary>
        private async ValueTask<double> ExtentOfVerticalColumns(Canvas g)
        {
            var bottom = ActualBottom;
            await LayOutAsOneLongColumn(g, ClientLeft, ClientRight);
            var content = Math.Max(0, ActualBottom - Location.Y - VerticalInlineEdges);
            ActualBottom = bottom;

            return WidthOfColumns(this, content);
        }

        /// <summary>How far the edge that the block axis of this vertical box starts at is from where it was, at the content edges <paramref name="clientLeft"/> and <paramref name="clientRight"/>.</summary>
        private double MovedFrom(double clientLeft, double clientRight) =>
            WritingModeFrame.For(this).BlockStartIsRight ? ClientRight - clientRight : ClientLeft - clientLeft;

        /// <summary>States what each of <paramref name="strips"/> holds, for the fragments of the pages, and returns the fragmentainer each of them is.</summary>
        /// <param name="root">the measured content of the box</param>
        /// <param name="axis">where the block axis of the box runs</param>
        /// <param name="strips">the pieces the content is cut into</param>
        /// <param name="clientTop">the content edge the lines begin at</param>
        /// <param name="contextOf">the fragmentainer a strip is in, or null when it is the page that is being laid out</param>
        private List<(int Slot, (double Top, double Bottom) Band, FragmentainerContext Context)> RecordStrips(
            VerticalColumnFlow.Node root, VerticalColumnFlow.BlockAxis axis, List<VerticalColumnFlow.Strip> strips, double clientTop,
            Func<VerticalColumnFlow.Strip, FragmentainerContext?>? contextOf = null)
        {
            var container = HtmlContainer!;
            container.ClearCapturedInstances(this);
            var recorded = new List<(int Slot, (double Top, double Bottom) Band, FragmentainerContext Context)>(strips.Count);
            if (root.Kids.Count == 0 || root.Kids[0].Line is not null) return recorded;

            var lineStrips = VerticalColumnFlow.LineStrips(root);

            IReadOnlySet<CssBox>? continuedFrom = null;

            for (var j = 0; j < strips.Count; j++)
            {
                var strip = strips[j];
                var top = clientTop + strip.Dy;
                var band = (top, top + strip.Height);
                var slot = container.HasRealPageGrid ? container.SlotStartingAt(top) : 0;
                var (snapshot, continuing) = VerticalColumnFlow.SnapshotOf(root, j, axis, strips, lineStrips);
                var (stripLeft, stripRight) = axis.Physical(strip.Origin, strip.Origin + strip.Extent);
                var stripContext = new FragmentainerContext(container, this, slot, band, inheritsSuppression: true);

                container.RecordCapturedInstance(
                    this, slot, band, (stripLeft, stripRight), snapshot, continuing,
                    stripContext, contextOf?.Invoke(strip) ?? container.CurrentFragmentainer, blockAxisIsHorizontal: true, continuedFrom);
                continuedFrom = continuing;
                recorded.Add((slot, band, stripContext));
            }

            RecordRepeatedGroupsAgain(this, recorded);
            return recorded;
        }

        /// <summary>
        /// The columns of this vertical multi-column box when it stands in a vertical flow that goes on over pages. The box is laid out as one long column then, and
        /// <see cref="ContinueVerticalFlowOnFollowingPagesAsync"/> cuts it with the flow, which knows where the box begins on its page.
        /// </summary>
        internal VerticalColumnFlow.UncutColumns? ColumnsToCut
        {
            get => _rare?.ColumnsToCut;
            set
            {
                if (_rare is null)
                {
                    if (value is null) return;
                    _rare = new BoxRareState();
                }

                _rare.ColumnsToCut = value;
            }
        }

        /// <summary>States the columns of <paramref name="node"/>, the node of this box in a flow that was cut and moved, whose pages are <paramref name="pages"/>.</summary>
        private async ValueTask FinishColumnsOnPages(
            Canvas g, VerticalColumnFlow.Node node, List<(int Slot, (double Top, double Bottom) Band, FragmentainerContext Context)> pages, double clientTop)
        {
            var rows = node.Rows!;
            RecordVerticalColumnRules(rows.Strips, clientTop, rows.Columns.Gap, rows.Columns.StartsAtBottom, rows.Axis);
            RecordStrips(rows.Root, rows.Axis, rows.Strips, clientTop, strip => pages.Count > 0 ? pages[node.Splits![strip.Page].Strip].Context : null);
            await LayoutOutOfFlowChildrenAgain(g);
        }

        /// <summary>The headers and footers of the tables in this flow were recorded where the tables were laid out, on the long strip: here each is recorded in the strip it went to.</summary>
        private static void RecordRepeatedGroupsAgain(CssBox box, List<(int Slot, (double Top, double Bottom) Band, FragmentainerContext Context)> strips)
        {
            var isCleared = false;

            foreach (var child in box.Boxes)
            {
                if (child is not CssProxyBox proxy)
                {
                    RecordRepeatedGroupsAgain(child, strips);
                    continue;
                }

                if (proxy.SourceGeometry is not { } geometry) continue;

                var container = box.HtmlContainer!;
                if (!isCleared) container.ClearCapturedInstances(box);
                isCleared = true;

                var middle = (proxy.Location.Y + proxy.ActualBottom) / 2;
                var at = strips.FindLastIndex(strip => strip.Band.Top <= middle + 0.01);
                var (slot, band, context) = strips[Math.Max(0, at)];
                var self = new FragmentainerContext(container, proxy.SourceBox, slot, band, inheritsSuppression: true);
                container.RecordRepeatingGroupInstance(box, slot, band, geometry, proxy.SourceBox, self, context);
            }
        }

        /// <summary>
        /// The state a vertical box's layout leaves for its epilogue - the right-to-left reflection of its
        /// stacked children, its line-right floats, and its lines' text alignment - settled against the
        /// strip it was laid out in. The epilogue would settle them against the container's final height,
        /// which is the whole stack of strips and not the one these were laid out in.
        /// </summary>
        private void ResolvePendingVerticalStateWithinStrip(double clientTop, double stripSize)
        {
            var stripBottom = clientTop + stripSize;

            if (_pendingCrossAxisRtlReflection is { Count: > 0 } stacked)
            {
                foreach (var childBox in stacked)
                {
                    var delta = (clientTop + stripBottom - childBox.ActualBottom) - childBox.Location.Y;
                    if (delta != 0) childBox.OffsetTop(delta);
                }
            }

            _pendingCrossAxisRtlReflection = null;

            if (_pendingBottomFloats is { Count: > 0 } bottomFloats)
            {
                foreach (var (floated, inlineFromBottom) in bottomFloats)
                {
                    var height = floated.ActualBottom - floated.Location.Y;
                    var target = stripBottom - inlineFromBottom - floated.ActualMarginBottom - height;
                    if (target != floated.Location.Y) floated.OffsetTop(target - floated.Location.Y);
                }
            }

            _pendingBottomFloats = null;

            if (_pendingVerticalInlineFinalize)
            {
                var stripFrame = WritingModeFrame.ForContentBox(
                    ClientLeft, clientTop, ClientRight, stripBottom, WritingMode.Value, Direction.Value);
                CssLayoutEngine.FinalizeVerticalLineBoxes(this, stripFrame, clientTop, stripBottom);
                _pendingVerticalInlineFinalize = false;
            }
        }

        private void RecordVerticalColumnRules(
            List<VerticalColumnFlow.Strip> strips, double clientTop, double gap, bool inlineStartIsBottom,
            VerticalColumnFlow.BlockAxis axis)
        {
            BlockAxisColumnRuleSegments = null;
            if (ActualColumnRuleWidth <= 0 || ColumnRuleStyle.Value is LineStyle.None or LineStyle.Hidden) return;

            List<(double Y, double Left, double Right)>? rules = null;

            foreach (var strip in strips)
            {
                // A rule runs across the content of its run of columns, in the middle of the gap between a strip and
                // the one before it; a spanning child has none.
                if (strip.IsSpan || strip.Index == 0) continue;

                var run = strips.Where(other => other.Segment == strip.Segment).ToList();
                var runExtent = run.Max(other => other.Extent);
                var (left, right) = axis.Physical(strip.Origin, strip.Origin + runExtent);
                var pitch = strip.Height + gap;

                var y = clientTop + strip.Dy + (inlineStartIsBottom ? pitch : 0) - gap / 2;

                (rules ??= []).Add((y, left, right));
            }

            BlockAxisColumnRuleSegments = rules;
        }
    }
}

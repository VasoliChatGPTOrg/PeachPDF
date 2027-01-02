using PeachPDF;
using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    internal sealed class CssLayoutEngineFlex
    {
        private readonly CssBox _flexBox;
        private bool _isRow;
        private bool _isReverse;
        private bool _isWrap;
        private bool _isWrapReverse;

        // ─── Writing-mode axis mapping ────────────────────────────────────────────
        //
        // _isRow/_isReverse/_isWrapReverse above are LOGICAL: "row" always means "main axis = inline
        // axis" and "reverse"/"wrap-reverse" always mean "flow-first item/line renders at the far end",
        // regardless of writing-mode (CSS Flexbox 1 §3's own definition) - row-gap/column-gap selection
        // (ParseMainGap/ParseCrossGap) and flow-order reversal (BuildColumnLines/BuildColumnItemGroups)
        // read them directly for exactly that reason. Everything else in this engine reads or writes a
        // PHYSICAL CSS property (Width/Height, margins, Client edges) or a physical coordinate, which
        // needs to know which physical axis is main, not which logical one - that is what these three
        // fields resolve, once, from the container's own resolved WritingMode (matching WritingModeFrame's
        // own "resolve once from this box's own edges" composition model, so nested/orthogonal flex
        // containers need no transform stack here either).
        private bool _mainAxisIsPhysicalX;
        // Whichever physical end (of whichever axis) main-start/cross-start actually lands on, from
        // writing-mode alone - NOT yet combined with _isReverse/_isWrapReverse, matching how
        // MainMarginBefore/MainMarginAfter already ignored _isReverse before this file understood
        // writing-mode at all (row-reverse's "before" margin was always ActualMarginLeft, never
        // ActualMarginRight) - preserved here rather than fixed, since correcting that is a pre-existing,
        // out-of-scope reverse-margin question, not a writing-mode one.
        private bool _mainStartIsAtMax;
        private bool _crossStartIsAtMax;
        // _mainStartIsAtMax combined with _isReverse: true when the item nearest flow-start (offset 0)
        // ends up rendering at its axis's physical-max end. Computed once here (both ComputeMainOffsets'
        // justify-content: left/right handling and AssignLocations' own coordinate formula need exactly
        // this XOR) rather than re-derived at each call site, so the two can't drift out of sync.
        private bool _effectiveMainStartIsAtMax;

        /// <summary>The cross size a stretched item of a single-line container has from the start (CSS Flexbox 1 section 9.8.1), its margins included, or null when the container's is not known.</summary>
        private double? _crossSizeOfStretchedItems;

        private CssLayoutEngineFlex(CssBox flexBox)
        {
            _flexBox = flexBox;
        }

        /// <summary>
        /// Resolves which physical axis is this container's main axis, and which physical end its
        /// main-start/cross-start land on, from the container's own resolved <c>writing-mode</c> and
        /// <c>direction</c> (CSS Flexbox 1 §5.1: a row's main-start is the inline-start side, the right edge
        /// for <c>rtl</c>; a column's cross-start is too). "Row" means main = inline axis
        /// (CSS Flexbox 1 §3); which physical axis and end that is comes from
        /// <see cref="LogicalPropertyResolver"/>, the same abstract-to-physical table
        /// <see cref="WritingModeFrame"/> reuses, rather than a second independently-derived mapping.
        /// </summary>
        private void ComputeAxisMapping()
        {
            var writingMode = _flexBox.WritingMode.Value;
            var direction = _flexBox.Direction.Value;
            var mainStartSide = _isRow
                ? LogicalPropertyResolver.InlineStart(writingMode, direction)
                : LogicalPropertyResolver.BlockStart(writingMode);
            var crossStartSide = _isRow
                ? LogicalPropertyResolver.BlockStart(writingMode)
                : LogicalPropertyResolver.InlineStart(writingMode, direction);

            _mainAxisIsPhysicalX = mainStartSide is PhysicalSide.Left or PhysicalSide.Right;
            _mainStartIsAtMax = mainStartSide is PhysicalSide.Right or PhysicalSide.Bottom;
            _crossStartIsAtMax = crossStartSide is PhysicalSide.Right or PhysicalSide.Bottom;
            // _isReverse is already resolved (ParseFlexDirection runs before this) - safe to combine here.
            _effectiveMainStartIsAtMax = _mainStartIsAtMax != _isReverse;
        }

        /// <param name="g">the graphics context layout is running against</param>
        /// <param name="flexBox">the flex container to lay out</param>
        /// <param name="resume">
        /// a <see cref="FlexBreakToken"/> or <see cref="FlexColumnBreakToken"/> naming which of this
        /// container's items (or, for column-direction, which lines and where in each) did not finish
        /// their own content on an earlier fragmentainer pass, or null to lay the container out from the
        /// start. A row/row-reverse container publishes the former for any line count; a column/
        /// column-reverse container publishes the latter — see <see cref="CommitLineContent"/>'s and
        /// <see cref="CommitColumnContent"/>'s own remarks.
        /// </param>
        public static async ValueTask PerformLayout(Canvas g, CssBox flexBox, BreakToken? resume = null)
        {
            try
            {
                await new CssLayoutEngineFlex(flexBox).Layout(g, resume);
            }
            catch (Exception ex) when (HtmlContainerInt.IsWrappableFailure(ex))
            {
                if (flexBox.HtmlContainer is { } container)
                    throw container.RenderError(HtmlRenderErrorType.Layout, "Failed flex layout", ex);
            }
        }

        /// <summary>
        /// States the container's own border box for the fragmentainer this pass fills, when that
        /// fragmentainer's measure differs from the one the container started in.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/css-break-3/#varying-size-boxes">css-break-3 §5.1</see>: each
        /// fragment of a stretch-fit (auto, percentage, or clamped by min/max) box sizes to its own
        /// fragmentainer. The container's one <see cref="CssBox.ActualRight"/> describes the fragmentainer it
        /// started in, so every other fragmentainer's frame is a per-slot delta from it
        /// (<see cref="HtmlContainerInt.RecordInlineFrame"/>) - the emitter derives the same delta for an
        /// ordinary block (<c>FragmentEmitter.ComputeInlineExtentDelta</c>) but cannot for a flex container,
        /// whose engine sizes it (this file's <c>Layout</c>, from <c>GetBoxWidth</c> exactly as the delta
        /// here is). An explicit width resolves to the same value on every page, so it states nothing, and
        /// an <c>inline-flex</c> container is atomic and shrink-wraps, so it is left alone.
        /// </remarks>
        private async ValueTask StateContainerFrame(Canvas g, bool resumed)
        {
            if (_flexBox.HtmlContainer is not { UseVariableInlineMeasure: true } container) return;
            if (_flexBox.DerivedStyle.ActualDisplay != Keywords.Flex) return;

            if (!resumed)
            {
                // A fresh layout decides every fragmentainer's frame again - the container's, its items',
                // and those of the blocks inside them.
                container.ClearInlineFramesUnder(_flexBox);
                return;
            }

            if (container.CurrentFragmentainer is not { } filling) return;

            var top = filling.ResumeContentTop;
            var slot = container.SlotStartingAt(top);
            container.ClearInlineFrame(_flexBox, slot);

            // Against the frame the container was laid out with - which is what its live geometry still is on
            // a resumed pass - rather than a second measurement of the first page: inside a multi-column
            // container the measure is the column's, which is not a function of the page alone.
            var slotFrameWidth = await CssLayoutEngine.GetBoxWidth(g, _flexBox, top) + _flexBox.ActualBoxSizeIncludedWidth;

            if (Math.Abs(slotFrameWidth - _flexBox.Bounds.Width) > 0.01)
                container.RecordInlineFrame(_flexBox, slot, _flexBox.Bounds.X, slotFrameWidth);
        }

        /// <summary>
        /// A fresh pass lays out every line, including the ones
        /// <see cref="RelocateLinesAcrossFragmentainers"/> pushed onto later fragmentainers - which never
        /// resume through a token, because no item straddled - so the fragmentainers the container spans
        /// beyond its first are stated here, once its extent is known.
        /// </summary>
        private async ValueTask StateSpannedFrames(Canvas g)
        {
            if (_flexBox.HtmlContainer is not { UseVariableInlineMeasure: true } container) return;
            if (_flexBox.DerivedStyle.ActualDisplay != Keywords.Flex) return;

            var startSlot = container.SlotStartingAt(_flexBox.Location.Y);
            var endSlot = container.SlotEndingAt(_flexBox.ActualBottom);
            if (endSlot <= startSlot) return;

            var startWidth = await CssLayoutEngine.GetBoxWidth(g, _flexBox);
            for (var slot = startSlot + 1; slot <= endSlot; slot++)
            {
                var top = container.PageTopOf(slot) + HtmlContainerInt.PageBoundaryEpsilon;
                var delta = await CssLayoutEngine.GetBoxWidth(g, _flexBox, top) - startWidth;

                if (Math.Abs(delta) > 0.01)
                    container.RecordInlineFrame(_flexBox, slot, _flexBox.Bounds.X, _flexBox.Bounds.Width + delta);
            }
        }

        private async ValueTask Layout(Canvas g, BreakToken? resume)
        {
            // A resumed pass never runs LayoutCore's own parsing, and this instance is new: what the
            // container's direction and wrap say is needed to re-fit lines to the page being resumed on.
            if (resume is not null)
            {
                ParseFlexDirection();
                ParseFlexWrap();
                ComputeAxisMapping();
            }

            await StateContainerFrame(g, resume is not null);
            await LayoutCore(g, resume);

            if (resume is null) await StateSpannedFrames(g);
        }

        private async ValueTask LayoutCore(Canvas g, BreakToken? resume)
        {
            // A resumed pass re-enters only the items that did not finish their own content last time -
            // every earlier phase (measurement, sizing, line/main/cross positioning) already ran and its
            // results are still sitting on the live box tree, untouched, because nothing here re-derives
            // them. Re-running any of that would re-measure a container whose free space has already been
            // distributed and whose items have already been translated into place.
            //
            // How the items are placed is read again: which of them stretch, and in what order they stand, matters to what follows the ones that go on.
            ParseFlexDirection();
            ParseFlexWrap();
            ComputeAxisMapping();

            if (resume is FlexBreakToken flexResume)
            {
                await ResumeCommitPass(g, flexResume);
                return;
            }

            if (resume is FlexColumnBreakToken columnResume)
            {
                await ResumeColumnCommitPass(g, columnResume);
                return;
            }

            // Compute container main-axis size
            // An inline-flex container of no width of its own is as wide as its content before the items are sized: what they share, and what their percentages are of,
            // is that and not the room on the line.
            var shrinksToItsContent = _flexBox.DerivedStyle.ActualDisplay == Keywords.InlineFlex && !_flexBox.WritingMode.Value.IsVertical()
                && !CssValueParser.IsValidLength(_flexBox.Width);
            var containerWidth = shrinksToItsContent
                ? await CssLayoutEngine.ResolveAtomicInlineBlockWidth(g, _flexBox, _flexBox.Location.Y) - _flexBox.ActualBoxSizeIncludedWidth
                : await CssLayoutEngine.GetBoxWidth(g, _flexBox);

            // Under a vertical writing mode the width is the container's block size, which a preferred aspect-ratio makes
            // definite from the definite height (its inline size) - the width-side counterpart of the height fallback
            // below, and so also what makes a column's main size definite, since its main axis is physical X there. An
            // explicit width wins; so does nothing for a horizontal container, whose stretch-fit width beats the ratio.
            var hasRatioWidth = CssLayoutEngine.TryGetVerticalAspectRatioWidth(_flexBox, out var ratioWidth);
            if (hasRatioWidth) containerWidth = ratioWidth;

            // The width of a container in vertical text is its block size: an auto one is that of its content, as an auto height is in horizontal text.
            var widthIsThatOfContent = _flexBox.WritingMode.Value.IsVertical() && !hasRatioWidth && !CssValueParser.IsValidLength(_flexBox.Width)
                && !(_flexBox.Position.Value is PositionMode.Absolute or PositionMode.Fixed && _flexBox.Left.Value.IsValue && _flexBox.Right.Value.IsValue);

            _flexBox.ActualRight = _flexBox.Location.X + containerWidth + _flexBox.ActualBoxSizeIncludedWidth;
            _flexBox.ActualBottom = _flexBox.Location.Y;

            // Pre-apply a definite height when one exists, so ClientBottom is correct for cross-axis sizing.
            // A definite height comes either from an explicit `height` length or — when the height is auto —
            // from a preferred `aspect-ratio` against the (now-known) definite width (CSS Box Sizing 4 §5).
            // Both make the container's cross size (main axis physical X) / main size (main axis physical Y)
            // definite, which stretch and percentage-height children resolve against — the Charts.css
            // `tbody { aspect-ratio: … }` case. This is unconditionally about the physical Y dimension
            // (Height/ActualBottom) regardless of which role (main or cross) it plays for this container -
            // see ComputeAxisMapping's own remarks for why row/column's roles swap under a vertical writing
            // mode but Width/Height's own physical meaning never does. The width side is settled above: a
            // vertical container's ratio-derived width (its block size) is what a main axis on physical X
            // (a vertical-writing-mode column) is sized from, while a horizontal container's stretch-fit
            // width (a main axis on physical X for a row) is not subject to the ratio at all.
            // "Definite" has to mean the height actually resolved, not merely that one was declared:
            // GetBoxHeight returns null for a *percentage* height whose containing block is not itself
            // height-calculated, which CSS Box Sizing 4 §5 says behaves as automatic. Treating that as
            // definite-with-a-0-fallback gave the container a main size of 0, and a column container then
            // stacked every item at its content origin - all of them drawn on top of each other.
            bool hasExplicitHeight = CssValueParser.IsValidLength(_flexBox.Height);
            double? resolvedHeight =
                hasExplicitHeight || CssLayoutEngine.TryGetAspectRatioHeight(_flexBox, out _)
                    ? CssLayoutEngine.GetBoxHeight(_flexBox)
                    : _flexBox.InlineExtentGivenByItsContainer;
            bool hasDefiniteHeight = resolvedHeight is not null;
            if (hasDefiniteHeight)
            {
                _flexBox.ActualBottom = _flexBox.Location.Y + resolvedHeight!.Value;
            }

            double mainSize = _mainAxisIsPhysicalX
                ? _flexBox.ClientRight - _flexBox.ClientLeft
                : (_flexBox.ClientBottom - _flexBox.ClientTop);

            // Container cross-axis size (0 when auto/unknown until content lays out)
            double containerCrossSize = _mainAxisIsPhysicalX
                ? (hasDefiniteHeight ? _flexBox.ClientBottom - _flexBox.ClientTop : 0)
                : widthIsThatOfContent ? 0 : _flexBox.ClientRight - _flexBox.ClientLeft;

            _crossSizeOfStretchedItems = _isWrap || containerCrossSize <= 0 ? null : containerCrossSize;

            // Whether the main axis has indefinite size (auto height, with main landing on physical Y = no
            // grow/shrink). A main axis on physical X never is: GetBoxWidth above always resolves Width
            // definitely (explicit, or fill-available), for both horizontal-tb row and a vertical-writing-
            // mode column.
            bool mainSizeIndefinite = !_mainAxisIsPhysicalX && !hasDefiniteHeight;

            // A position: running() child (css-gcpm-3) never becomes a flex item - it is excluded from
            // this container's own algorithm the same way it is excluded from plain block flow
            // (CssBox.LayoutBlockChildren), registered here instead since flex items never reach that
            // loop at all.
            foreach (var runningChild in _flexBox.Boxes.Where(b => b.IsRunningPositioned))
            {
                runningChild.RegisterAsRunningElement(_flexBox);
            }

            // Phase 1: collect and order flex items (which children become items:
            // DomUtils.GeneratesFlexOrGridItem).
            var rawItems = _flexBox.Boxes
                .Where(DomUtils.GeneratesFlexOrGridItem)
                .OrderBy(ParseOrder)
                .ThenBy(b => _flexBox.Boxes.IndexOf(b))
                .ToList();

            if (rawItems.Count == 0)
            {
                if (!hasDefiniteHeight)
                    _flexBox.ActualBottom = _flexBox.Location.Y + _flexBox.ActualBoxSizeIncludedHeight;
                return;
            }

            var container = _flexBox.HtmlContainer;

            // An item pinned by an earlier generation's commit pass must be measured from what the author
            // wrote, not from that pin - see ItemContentCommit.UnpinIfPinned.
            // The size an earlier generation resolved for an item is no more known than the pin: a percentage height inside it would otherwise resolve against it.
            foreach (var rawItem in rawItems)
            {
                ItemContentCommit.UnpinIfPinned(rawItem);
                rawItem.AlgorithmicDefiniteHeight = null;
                StateTheRoomForLines(rawItem, hasDefiniteHeight);
            }

            // A wrapping row can only know which page a line lands on once it has been laid out, and the
            // page a line lands on decides the measure it should have been laid out against - so the
            // placement below is attempted again, seeded with where each line actually landed, until the
            // two agree. Bounded, like every other measure-then-place loop here: a container that does not
            // settle within it keeps the last attempt.
            var perPage = container is { UseVariableInlineMeasure: true, HasRealPageGrid: true, IsFragmenting: true }
                && _flexBox.DerivedStyle.ActualDisplay == Keywords.Flex
                && _mainAxisIsPhysicalX && _isWrap && !hasDefiniteHeight
                && rawItems.Count > 1;
            List<double>? hints = null;
            var initialBottom = _flexBox.ActualBottom;
            List<FlexLine> lines;
            var mainSizeIsSettled = false;

            for (var attempt = 0; ; attempt++)
            {
                // A line that opened with a box asking for a blank page in one attempt may not in the next.
                if (attempt > 0 && container is not null)
                {
                    foreach (var rawItem in rawItems)
                        container.SetBlankSlotReservation(rawItem, null);
                }

                // Phase 2: measure each item; derive hypothetical main size from CSS (not from layout result)
                var items = new List<FlexItem>(rawItems.Count);
                foreach (var box in rawItems)
                    items.Add(await MeasureFlexItem(g, box, mainSize, mainSizeIndefinite));

                if (mainSizeIndefinite && _flexBox.WritingMode.Value.IsVertical())
                {
                    // The lines of a container in vertical text run along its height, which fits its content into the room there is, as the width of one in horizontal text does
                    // (css-flexbox-1 section 9.9.1): what the items share is that size, whatever their `flex-basis` says.
                    var content = Math.Max(0, items.Count - 1) * ParseMainGap(0);
                    foreach (var item in items) content += await MaxContentContributionAlongTheLines(g, item) + item.MarginBefore + item.MarginAfter;

                    mainSize = _flexBox.FitInlineExtent(content);
                    mainSizeIsSettled = true;

                    for (var i = 0; i < items.Count; i++) items[i] = await MeasureFlexItem(g, items[i].Box, mainSize, mainSizeIndefinite: false);
                }

                // For column with indefinite main size, mainSize = sum of hypothetical sizes (no grow/shrink) + gaps
                else if (mainSizeIndefinite)
                {
                    // Nothing in it is stretched or shrunk, and the smallest height an item may have still counts: `flex: 1` starts from nothing.
                    await ResolveColumnAutoMinimums(g, new FlexLine(items), 0, itemsFlex: false, overflows: false);

                    double mainGapCol = ParseMainGap(0);
                    int nc = items.Count;
                    mainSize = items.Sum(i => Math.Max(ClampMainAxis(i.Box, i.FlexBaseSize, null), i.AutoMinMainSize) + i.MarginBefore + i.MarginAfter)
                        + (nc > 1 ? mainGapCol * (nc - 1) : 0);

                    // An auto-height column is as tall as its items - unless its `min-height` is taller (CSS Flexbox 1 section 9.2 step 3 clamps
                    // the container's main size by its min and max). The items then have free space to grow into, so a `flex: 1` item pushes the
                    // footer after it to the bottom of a `min-height: 100dvh` body. A percentage minimum has nothing to resolve against here.
                    mainSizeIsSettled = false;
                    if (!_mainAxisIsPhysicalX && CssValueParser.IsValidLength(_flexBox.MinHeight) && !CssValueParser.DependsOnPercentage(_flexBox.MinHeight))
                    {
                        var minContent = CssValueParser.ParseLength(_flexBox.MinHeight, 0, _flexBox) + _flexBox.ActualBoxSizeIncludedHeight
                            - _flexBox.ActualPaddingTop - _flexBox.ActualPaddingBottom
                            - _flexBox.ActualBorderTopWidth - _flexBox.ActualBorderBottomWidth;
                        if (minContent > mainSize + 0.01)
                        {
                            mainSize = minContent;
                            mainSizeIsSettled = true;
                        }
                    }
                }

                // Phase 3: collect into flex lines
                //
                // A wrapping row whose lines land on pages of different widths collects, sizes and measures
                // each line against the measure of the page it lands on (css-break-3 5.1) - see
                // BuildLinesPerPage. Every other container keeps the one measure it always had.
                lines = perPage ? await BuildLinesPerPage(g, items, mainSize, hints) : await CollectLines(g, items, mainSize);

                // Phase 4: resolve flex-grow / flex-shrink
                if (perPage)
                {
                    // Already resolved line by line: each line's own measure is what it resolves against.
                }
                else if (!mainSizeIndefinite || mainSizeIsSettled)
                {
                    foreach (var line in lines)
                        await ResolveFlexibleLengths(g, line, mainSize);
                }
                else
                {
                    foreach (var line in lines)
                        foreach (var item in line.Items)
                        {
                            double final = Math.Max(ClampMainAxis(item.Box, item.FlexBaseSize, null), item.AutoMinMainSize);
                            item.FinalMainSize = final;

                            // Same reasoning as the ResolveFlexibleLengths branch below: a column-direction
                            // item's resolved main size (height) is definite once this algorithm has run,
                            // even when the container's own main size was indefinite going in (auto-height
                            // column flex container). Without this, a percentage-height descendant of this
                            // item incorrectly sees an indefinite height and stays auto (issue #1167 covers
                            // the ResolveFlexibleLengths path; this mirrors it for the mainSizeIndefinite one).
                            if (!_mainAxisIsPhysicalX) item.Box.AlgorithmicDefiniteHeight = final;

                            if (Math.Abs(final - item.CurrentMainSize) > 0.5)
                                await ResizeItem(g, item, final);
                        }
                }

                // Phase 4b: shrink non-stretch column items to their fit-content cross (width) size.
                // A column item's cross axis is width, and a blockified auto-width block fills the whole
                // container during layout, so without this every item reports ActualBoxSizingWidth == container
                // width — making align-items/align-self center/flex-end/flex-start have nothing to offset against
                // and stretch a no-op (issue #133). Row items get correct fit-content cross sizing for free
                // because their cross axis is height, which block layout already shrink-wraps. Only non-stretch,
                // auto-width items are shrunk, so the default (stretch) behavior is unchanged.
                if (!_mainAxisIsPhysicalX)
                {
                    foreach (var line in lines)
                        foreach (var item in line.Items)
                            await ShrinkColumnItemToContentWidth(g, item, containerCrossSize, mainSize);
                }

                // Phase 5: line cross sizes; a container with exactly one line stretches it to the
                // container's own cross size regardless of why it has only one (an explicit `nowrap`, or a
                // `wrap`/`wrap-reverse` container whose content just happens to fit on one line) — CSS
                // Flexbox 1 §9.4 step 8.
                foreach (var line in lines)
                {
                    double natural = ComputeLineCrossSize(line);

                    // A single line is clamped to the container's own min and max cross size (CSS Flexbox 1 section 9.4 step 8): an auto-height row with a max-height is as tall
                    // as that, and its stretched items with it, not as tall as the tallest of them.
                    if (lines.Count == 1 && containerCrossSize <= 0)
                        natural = ClampToContainerCrossBounds(natural);

                    line.CrossSize = (lines.Count == 1 && containerCrossSize > 0)
                        // A single-line (nowrap) container is as tall as the line: its inner cross size, whatever the items need (CSS Flexbox 1 section
                        // 9.4 step 8), so an item taller than the container overflows it and is centred on the container, not on a line as tall as it
                        // is (a site header's 40-pixel bar with a 65-pixel logo in it). A wrap container with one line keeps the larger of the two: its
                        // free space is the lines' to share (align-content), and a line that needs more than the container has overflows it.
                        ? (_isWrap ? Math.Max(natural, containerCrossSize) : containerCrossSize)
                        : natural;
                }

                // Phase 6: align-content (multi-line cross-axis distribution)
                double crossGap = ParseCrossGap(mainSize);
                double totalCrossGap = lines.Count > 1 ? crossGap * (lines.Count - 1) : 0;
                double totalCross = lines.Sum(l => l.CrossSize);
                // A main-axis-physical-Y container's cross axis is physical X, which is resolved before any of this.
                var crossSizeIsDefinite = _mainAxisIsPhysicalX ? hasDefiniteHeight : !widthIsThatOfContent;
                double crossFree = containerCrossSize - totalCross - totalCrossGap;
                DistributeCrossSpace(lines, crossSizeIsDefinite && _isWrap ? crossFree : Math.Max(0, crossFree), crossGap, containerCrossSize, crossSizeIsDefinite);

                // Phase 7: justify-content — main-axis positions
                foreach (var line in lines)
                    ComputeMainOffsets(line, line.MainSize ?? mainSize, mainSizeIndefinite && !mainSizeIsSettled);

                // Phase 8: align-items / align-self — cross-axis positions
                foreach (var line in lines)
                    await ComputeCrossOffsets(g, line);

                // For an indefinite (auto) main axis landing on physical Y: set ActualBottom now so that
                // containerMainEnd is correct for -reverse positioning in AssignLocations.
                if (!_mainAxisIsPhysicalX && mainSizeIndefinite)
                {
                    _flexBox.ActualBottom = _flexBox.ClientTop + mainSize
                        + _flexBox.ActualPaddingBottom + _flexBox.ActualBorderBottomWidth;
                }

                // Phase 9: assign final locations
                AssignLocations(lines);
                _flexBox.BaselineItem = BaselineItemOf(lines);

                // Phase 10: update container size if auto.
                // Use Max across all lines because wrap-reverse can make the last line have the smallest offset.
                double maxCrossEnd = lines.Count > 0
                    ? lines.Max(l => l.CrossOffset + l.CrossSize)
                    : 0;

                if (!hasDefiniteHeight)
                {
                    if (_mainAxisIsPhysicalX)
                        _flexBox.ActualBottom = _flexBox.ClientTop + maxCrossEnd
                            + _flexBox.ActualPaddingBottom + _flexBox.ActualBorderBottomWidth;
                    // A main-axis-physical-Y container's cross axis is physical X, and `hasDefiniteHeight` says
                    // nothing about it: a container with a `width` has been sized already, and sizing it again
                    // from where its lines happen to end would *discard* that width wherever the lines do not
                    // reach the far edge — which is anywhere align-content has free space to distribute.
                    else if (!widthIsThatOfContent && !CssValueParser.IsValidLength(_flexBox.Width))
                        _flexBox.ActualRight = _flexBox.ClientLeft + maxCrossEnd
                            + _flexBox.ActualPaddingRight + _flexBox.ActualBorderRightWidth;
                }

                if (widthIsThatOfContent)
                {
                    var blockSize = _mainAxisIsPhysicalX
                        ? lines.Max(static line => line.Items.Max(static item => item.MainOffset + item.FinalMainSize + item.MarginAfter))
                        : maxCrossEnd;
                    CssLayoutEngine.ShrinkAutoWidthTo(_flexBox, WritingModeFrame.For(_flexBox), blockSize);
                }

                // Phase 9b: the break points between lines are real ones now that the items sit where they
                // will finally sit - see RelocateLinesAcrossFragmentainers. Run *after* the container has
                // been sized from its lines, because that sizing reads the line offsets rather than the
                // boxes and so would overwrite the displacement this adds: an auto-height container whose
                // lines were pushed onto the next fragmentainer reported a height a whole displacement short
                // of the content it holds.
                RelocateLinesAcrossFragmentainers(lines);

                if (!perPage || attempt >= MaxPerPageAttempts) break;

                hints = await LandingMeasures(g, lines);
                if (hints is null) break;

                _flexBox.ActualBottom = initialBottom;
            }

            if (_flexBox.GoesToTheNextPageWithItsItems([.. lines.SelectMany(line => line.Items.Select(item => item.Box))])) return;

            // Phase 9c: fragment each item's own content for real, now that every item sits at the
            // position it will finally hold. A main-axis-physical-X container's lines are parallel flows
            // (their items share one physical-Y band, exactly like a table row's cells - the page always
            // fragments along physical Y, regardless of writing-mode), committed by CommitLineContent;
            // a main-axis-physical-Y container's lines are sequential (their items are stacked along
            // physical Y themselves), committed by CommitColumnContent instead - see each method's own
            // remarks. This is the physical axis, not the row/column keyword: a vertical-writing-mode
            // *column* container's lines sit side by side along physical X exactly like a horizontal-tb
            // *row* container's do, and need the same parallel-flows fragmentation model.
            if (_mainAxisIsPhysicalX)
            {
                var lineOrder = BuildLineOrder(lines);
                if (lineOrder.Count > 0)
                {
                    await CommitLineContent(g, lineOrder, startLineIndex: 0, seedUnfinished: null,
                        seedFinished: null, placementOrigin: _flexBox.Location,
                        lineMeasures: container is { UseVariableInlineMeasure: true }
                            && _flexBox.DerivedStyle.ActualDisplay == Keywords.Flex
                            ? BuildLineMeasures(lines, mainSize)
                            : null,
                        bottoms: container is { UseVariableInlineMeasure: true }
                            && _flexBox.DerivedStyle.ActualDisplay == Keywords.Flex
                            ? lineOrder.Select(boxes => boxes.Max(box => box.ActualBottom)).ToList()
                            : null);
                }
            }
            else
            {
                var columnLines = BuildColumnLines(lines);
                if (columnLines.Count > 0)
                {
                    await CommitColumnContent(g, columnLines, seedCursors: null, seedFinishedLines: null,
                        placementOrigin: _flexBox.Location);
                }
            }

            await StateSpannedLineFrames(g, lines, mainSize);

            // Phase 10b: inline-flex in vertical text shrinks to content in the main axis (like inline-block); in horizontal text it has done so before its items were sized.
            // For a main-axis-physical-X container with auto width, update ActualRight to the actual
            // content extent. A main-axis-physical-Y container needs no equivalent branch here: its
            // indefinite-main-size case (mainSizeIndefinite above) already sets ActualBottom from the
            // items' own hypothetical sizes regardless of inline-flex-ness, before this point ever runs -
            // the asymmetry is inherent to Width always pre-resolving via GetBoxWidth (needing this later
            // correction) versus Height computing directly from content when indefinite (needing none),
            // and holds for either physical axis, not just for the row/column keyword.
            bool hasExplicitWidth = CssValueParser.IsValidLength(_flexBox.Width);
            if (_flexBox.DerivedStyle.ActualDisplay == Keywords.InlineFlex && _flexBox.WritingMode.Value.IsVertical() && _mainAxisIsPhysicalX && !hasExplicitWidth && lines.Count > 0)
            {
                double contentMainEnd = lines.Max(l =>
                    l.Items.Count > 0
                        ? l.Items.Last().MainOffset + l.Items.Last().FinalMainSize + l.Items.Last().MarginAfter
                        : 0.0);
                var roomRight = _flexBox.ActualRight;
                _flexBox.ActualRight = _flexBox.ClientLeft + contentMainEnd
                    + _flexBox.ActualPaddingRight + _flexBox.ActualBorderRightWidth;

                // Items that start from the right (`direction: rtl`, `row-reverse`) were placed against the right end of all the room there was: they come along with it.
                if (_effectiveMainStartIsAtMax)
                {
                    foreach (var item in lines.SelectMany(static line => line.Items))
                        CssLayoutEngine.MoveAlongTheLine(item.Box, _flexBox.ActualRight - roomRight);
                }
            }
        }

        // ─── Phase 2: measurement ────────────────────────────────────────────────

        /// <summary>
        /// Measures <paramref name="box"/> as a flex item against <paramref name="mainSize"/> and resolves
        /// its main-axis margins.
        /// </summary>
        private async ValueTask<FlexItem> MeasureFlexItem(Canvas g, CssBox box, double mainSize, bool mainSizeIndefinite)
        {
            FlexItem item;
            using (StateTheStretchedSizeOf(box))
                item = await MeasureItem(g, box, mainSize, mainSizeIndefinite);

            // Resolve main-axis margins up front: 0 for "auto" until Phase 7 distributes
            // free space into it, otherwise the item's actual parsed margin.
            item.MarginBeforeAuto = IsMainMarginBeforeAuto(box);
            item.MarginAfterAuto  = IsMainMarginAfterAuto(box);
            item.MarginBefore = item.MarginBeforeAuto ? 0 : MainMarginBefore(box);
            item.MarginAfter  = item.MarginAfterAuto  ? 0 : MainMarginAfter(box);
            item.MeasuredMainSize = mainSize;

            return item;
        }

        /// <summary>
        /// States the width (the height in a row) a picture is stretched to for as long as the result is not disposed of: what its aspect ratio makes of that size is
        /// how tall (wide) it is, not its natural size (CSS Flexbox 1 sections 9.8.1 and 9.2.3 B). It does so for an item of a row that states an <c>aspect-ratio</c> too, and
        /// nothing for any other.
        /// </summary>
        private StatedCrossSize StateTheStretchedSizeOf(CssBox box)
        {
            if (_crossSizeOfStretchedItems is not { } crossSize || !StretchesToItsLine(box)) return default;
            if (!box.IsLaidOutAsItsOwnWord && !(_mainAxisIsPhysicalX && box.Width == Keywords.Auto && CssLayoutEngine.PreferredRatioOf(box) is not null)) return default;

            var stated = new StatedCrossSize(box, _mainAxisIsPhysicalX);
            var size = FormatLayoutUnits(Math.Max(0, crossSize - CrossMarginBefore(box) - CrossMarginAfter(box) - CrossBoxSizeIncluded(box)), box);
            if (_mainAxisIsPhysicalX) box.Height = size;
            else box.Width = size;

            return stated;
        }

        /// <summary>Gives an item back the cross size its author wrote.</summary>
        private readonly struct StatedCrossSize(CssBox box, bool isHeight) : IDisposable
        {
            private readonly CssBox? _box = box;
            private readonly string? _authored = isHeight ? box.Height : box.Width;

            public void Dispose()
            {
                if (_box is null) return;

                if (isHeight) _box.Height = _authored!;
                else _box.Width = _authored!;
            }
        }

        private const int MaxPerPageAttempts = 3;

        /// <summary>What an item sized to its content is wider than that, so that its text does not wrap for a rounding error.</summary>
        private const double RoomForRounding = 0.01;

        /// <summary>The room for the lines of a vertical item that is measured at the length of its content: more than any text needs.</summary>
        internal const double UnlimitedLineRoom = 1e6;

        /// <summary>
        /// The measure - the content width a container starting at <paramref name="top"/> would have -
        /// of the fragmentainer that top falls in.
        /// </summary>
        private ValueTask<double> MeasureAt(Canvas g, double top) =>
            CssLayoutEngine.GetBoxWidth(g, _flexBox, top + HtmlContainerInt.PageBoundaryEpsilon);

        /// <summary>
        /// Phases 3 to 5 for a wrapping row, one line at a time, each against the measure of the page it
        /// is expected to land on.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/css-break-3/#varying-size-boxes">css-break-3 5.1</see>, and the
        /// sample algorithm of
        /// <see href="https://www.w3.org/TR/css-flexbox-1/#pagination-algo">css-flexbox-1 10.1</see>: layout
        /// continues on the next page with that page's size. A line is the unit that does not straddle in
        /// the common case, so it is sized in full against its own page's measure - which decides how many
        /// of the remaining items fit on it, how flex-grow and flex-shrink distribute, and how tall it
        /// therefore is. Where the line would land is estimated from the lines above it and corrected by
        /// <see cref="LandingMeasures"/> once relocation has moved them.
        /// </remarks>
        private async ValueTask<List<FlexLine>> BuildLinesPerPage(
            Canvas g, List<FlexItem> items, double mainSize, IReadOnlyList<double>? hints)
        {
            var lines = new List<FlexLine>();
            var crossGap = ParseCrossGap(mainSize);
            var top = _flexBox.ClientTop;
            var next = 0;

            while (next < items.Count)
            {
                // A wrap-reverse container puts its first line last, so where a line lands cannot be
                // estimated from the lines before it in flow order - only from where the previous attempt
                // left it (LandingMeasures); until there is one, every line has the container's own measure.
                var measure = hints is not null && lines.Count < hints.Count
                    ? hints[lines.Count]
                    : _isWrapReverse ? mainSize : await MeasureAt(g, top);

                // Everything not yet placed was measured against the measure of the line before it.
                for (var index = next; index < items.Count; index++)
                {
                    if (Math.Abs(items[index].MeasuredMainSize - measure) > 0.01)
                        items[index] = await MeasureFlexItem(g, items[index].Box, measure, mainSizeIndefinite: false);
                }

                var mainGap = ParseMainGap(measure);
                var current = new List<FlexItem>();
                double used = 0;

                while (next < items.Count)
                {
                    var item = items[next];
                    var itemMain = await LineBreakingSize(g, item) + item.MarginBefore + item.MarginAfter;

                    if (current.Count > 0 && used + mainGap + itemMain > measure + FitSlack(current.Count)) break;

                    if (current.Count > 0) used += mainGap;
                    current.Add(item);
                    used += itemMain;
                    next++;
                }

                var line = new FlexLine(current) { MainSize = measure };
                await ResolveFlexibleLengths(g, line, measure);
                line.CrossSize = ComputeLineCrossSize(line);
                lines.Add(line);

                top += line.CrossSize + crossGap;
            }

            return lines;
        }

        /// <summary>
        /// The measure of the page each of <paramref name="lines"/> actually landed on, or null when every
        /// line already has the measure it was sized against.
        /// </summary>
        private async ValueTask<List<double>?> LandingMeasures(Canvas g, List<FlexLine> lines)
        {
            var container = _flexBox.HtmlContainer!;
            var landing = new List<double>(lines.Count);
            var settled = true;

            foreach (var line in lines)
            {
                var top = line.Items.Min(item => item.Box.Location.Y);
                var slot = container.SlotStartingAt(top);
                var measure = await MeasureAt(g, container.PageTopOf(slot));

                landing.Add(measure);
                if (Math.Abs(measure - (line.MainSize ?? measure)) > 0.01) settled = false;
            }

            return settled ? null : landing;
        }

        private async ValueTask<FlexItem> MeasureItem(Canvas g, CssBox box, double mainSize, bool mainSizeIndefinite)
        {
            box.ResolveStretchSizes();

            // Derive hypothetical main size from CSS properties (don't rely on PerformLayout result,
            // since auto-width block boxes fill the entire containing block instead of their intrinsic size).
            // A percentage flex-basis against an indefinite main axis resolves to nothing per spec
            // (§4.5), so it must fall through to auto/content-based sizing rather than resolving to 0.
            var flexBasis = box.FlexBasis.Value;
            var isIndefinitePercentageBasis = mainSizeIndefinite &&
                flexBasis.Value is { IsCalc: false, Length: { Type: Length.Unit.Percent } };
            double hypothetical;
            if (flexBasis.Keyword is FlexBasisKeyword.Stretch && !mainSizeIndefinite)
            {
                // flex-basis: stretch fills the container's main size (CSS Sizing 3 stretch-fit): the margin box
                // fits exactly, auto margins counting as zero, so the border box is what remains of the container.
                hypothetical = Math.Max(0, mainSize
                    - (IsMainMarginBeforeAuto(box) ? 0 : MainMarginBefore(box))
                    - (IsMainMarginAfterAuto(box) ? 0 : MainMarginAfter(box)));
            }
            else if (flexBasis.IsValue && !isIndefinitePercentageBasis)
            {
                // flex-basis's <length>/<percentage> resolves the same way width/height would
                // (https://www.w3.org/TR/css-flexbox-1/#flex-basis-property), so it respects box-sizing
                // like they do: hypothetical = outer size = parsed value + MainBoxSizeIncluded(box) -
                // content + padding + border for content-box, the parsed value alone (already the outer
                // size) for border-box, where MainBoxSizeIncluded is 0.
                hypothetical = CssValueParser.ParseLength(flexBasis.Value!.Value, mainSize, box) + MainBoxSizeIncluded(box);
            }
            else if (flexBasis.Keyword is not FlexBasisKeyword.Content && !isIndefinitePercentageBasis && _mainAxisIsPhysicalX && CssValueParser.IsValidLength(box.Width))
            {
                hypothetical = CssValueParser.ParseLength(box.Width, mainSize, box) + MainBoxSizeIncluded(box);
            }
            else if (flexBasis.Keyword is not FlexBasisKeyword.Content && !isIndefinitePercentageBasis && !_mainAxisIsPhysicalX && CssValueParser.IsValidLength(box.Height)
                && !(mainSizeIndefinite && CssValueParser.DependsOnPercentage(box.Height)))
            {
                hypothetical = CssValueParser.ParseLength(box.Height, mainSize, box) + MainBoxSizeIncluded(box);
            }
            else
            {
                // Auto width/basis: run PerformLayout to get cross-axis size and word positions.
                box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
                box.ActualBottom = box.Location.Y;
                // A first-ever layout of box has nothing to reset, but this item can be measured more
                // than once within one document-layout generation - most directly, a nested flex/grid
                // container re-enters its own Phase 1 (and so this method) every time an ancestor's own
                // commit pass (CommitItemContent) re-lays its content out. box's own prologue only runs
                // once per generation, so nothing else clears its per-line rectangles between those
                // calls; without this, FlowBox measures new word positions on top of the previous call's
                // un-cleared line boxes, corrupting the wrap this item's own hypothetical size depends on.
                box.RectanglesReset();

                // A column item that is not stretched is as wide as its content, and its ratio makes its height of that width.
                var ownWidth = box.Width;
                if (!_mainAxisIsPhysicalX && ownWidth == Keywords.Auto && !box.IsLaidOutAsItsOwnWord && !StretchesToItsLine(box) && CssLayoutEngine.PreferredRatioOf(box) is not null)
                {
                    var room = _flexBox.AvailableWidth - CrossMarginBefore(box) - CrossMarginAfter(box);
                    var fit = Math.Max(await CssLayoutEngine.GetFitContentWidth(g, box, room), await CssLayoutEngine.GetMinContentWidth(g, box));
                    box.Width = FormatLayoutUnits(Math.Max(0, CssLayoutEngine.WithinTheHeightLimits(box, fit - box.ActualBoxSizeIncludedWidth)), box);
                }

                await PerformLayoutBlockified(g, box);
                box.Width = ownWidth;

                // naturalMain = layout result; for a physical-X main axis this is the block-fill width
                // (container width).
                double naturalMain = _mainAxisIsPhysicalX ? box.ActualBoxSizingWidth : box.ActualBoxSizingHeight;

                // An item that grows starts from its content size too (css-flexbox-1 §9.2: an `auto` flex-basis is the
                // item's content size), and the free space is shared on top of it. `flex: 1` is `1 1 0%`, a
                // basis of its own, so it never gets here.
                if (_mainAxisIsPhysicalX)
                {
                    // Main axis physical X. A block item fills the container on layout, so naturalMain is the container's width.
                    double maxContent;
                    if ((box.Boxes.Count == 0 && box.LineBoxes.Count == 0)
                             || (box.DerivedStyle.ActualDisplay is Keywords.Grid or Keywords.InlineGrid
                                 && !CssLayoutEngineGrid.TryMeasureIntrinsicWidth(g, box, out _, out _)))
                    {
                        // Two cases the intrinsic measurement below cannot answer, both falling back
                        // to the laid-out width as this always did.
                        //
                        // A leaf with no line boxes has no content to measure -- a replaced element,
                        // where the laid-out width IS the intrinsic width.
                        //
                        // A nested GRID container whose column axis needs layout to resolve (a subgrid,
                        // an auto-fill/auto-fit repeat, named areas, column auto-flow) is not something
                        // the intrinsic walk can sum, see CssLayoutEngineGrid.TryMeasureIntrinsicWidth.
                        // Every other grid is measured from its tracks below. A nested flex row is
                        // handled: CssBox.IsFlexRowItem
                        // stops its items each starting a new line, so their widths add up the way
                        // the row lays them out.
                        maxContent = naturalMain;
                    }
                    else
                    {
                        // The content of an auto-width item is measured, not read off its layout: laid out it fills the container, and text longer than the
                        // container has wrapped there. The flex base size is the width of the unwrapped content even where that is more than the container
                        // has (css-flexbox-1 section 9.2.3 E), because what the items give up is shared in proportion to their base sizes.
                        //
                        // The sub-pixel epsilon is for the layout at this very width: the measure adds the widths of the words in another order than the line
                        // does, and a shortfall of a few ULPs wrapped text that fits (#1154).
                        maxContent = await CssLayoutEngine.GetMaxContentWidth(g, box) + RoomForRounding;
                    }

                    // The ratio of the item makes its width of a height that is known, and the limits of its height are limits of its width.
                    var included = MainBoxSizeIncluded(box);
                    maxContent = (await CssLayoutEngine.WidthFromHeightAsync(g, box) ?? CssLayoutEngine.WithinTheHeightLimits(box, maxContent - included)) + included;
                    hypothetical = maxContent;
                }
                else
                {
                    // Main axis physical Y: ActualBoxSizingHeight is the natural content height (not container-fill).
                    hypothetical = naturalMain;
                }

                return new FlexItem(box, naturalMain, hypothetical);
            }

            // The content of a box is not smaller than nothing: what `box-sizing: border-box` leaves of a small basis are its borders and padding.
            hypothetical = Math.Max(hypothetical, MainEdges(box));

            // Layout at hypothetical size so we get an accurate cross-axis dimension. hypothetical is
            // always an outer size (see each branch above); box.Width/Height must hold whatever
            // MainBoxSizeIncluded's own box-sizing contract expects - content size (outer - padding -
            // border) for content-box, the outer size directly for border-box.
            string? savedDim = null;
            if (hypothetical > 0)
            {
                double cssContentSize = Math.Max(0, hypothetical - MainBoxSizeIncluded(box));
                if (_mainAxisIsPhysicalX) { savedDim = box.Width;  box.Width  = FormatLayoutUnits(cssContentSize, box); }
                else                      { savedDim = box.Height; box.Height = FormatLayoutUnits(cssContentSize, box); }
            }

            box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
            box.ActualBottom = box.Location.Y;
            // See the identical reset above: this item can be measured more than once per generation.
            box.RectanglesReset();
            await PerformLayoutBlockified(g, box);

            if (savedDim != null)
            {
                if (_mainAxisIsPhysicalX) box.Width  = savedDim;
                else                      box.Height = savedDim;
            }

            // NaturalMainSize = what PerformLayout actually produced (used to detect resize need)
            double naturalMain2 = _mainAxisIsPhysicalX ? box.ActualBoxSizingWidth : box.ActualBoxSizingHeight;

            return new FlexItem(box, naturalMain2, hypothetical);
        }

        // ─── Phase 3: line collection ─────────────────────────────────────────────

        /// <summary>
        /// The room an item may overrun a line by and still count as fitting. An item's hypothetical size carries a sub-pixel epsilon of its own
        /// (see <see cref="MeasureItem"/>), so a row that is itself an item of another flex container, sized from the sum of its items, is
        /// short of them by one epsilon per item and wrapped its last item for nothing - the page's footer, `© ... Reserved.` over `Privacy Policy`.
        /// </summary>
        private static double FitSlack(int itemsOnLine) => 0.01 * (itemsOnLine + 1);

        private async ValueTask<List<FlexLine>> CollectLines(Canvas g, List<FlexItem> items, double mainSize)
        {
            if (!_isWrap)
                return [new FlexLine(items)];

            double mainGap = ParseMainGap(mainSize);
            var lines = new List<FlexLine>();
            var current = new List<FlexItem>();
            double used = 0;

            foreach (var item in items)
            {
                double itemMain = await LineBreakingSize(g, item)
                    + item.MarginBefore + item.MarginAfter;
                if (current.Count > 0 && used + mainGap + itemMain > mainSize + FitSlack(current.Count))
                {
                    lines.Add(new FlexLine(current));
                    current = [];
                    used = 0;
                }
                if (current.Count > 0) used += mainGap;
                current.Add(item);
                used += itemMain;
            }

            if (current.Count > 0)
                lines.Add(new FlexLine(current));

            return lines;
        }

        /// <summary>
        /// The size an item counts for when a wrapping container decides where its lines break: its hypothetical main size,
        /// which CSS Flexbox 1 §9.3 step 5 defines as the flex base size clamped by the item's minimum and maximum. For a row
        /// the minimum is the automatic one (§4.5), so an item with a basis of 0 still takes the room of its longest word and
        /// a line it would not fit on breaks before it; sizing the line afterwards cannot undo a break that was never made.
        /// A column container keeps the hypothetical size (its automatic minimum needs a layout of its own to learn).
        /// </summary>
        private async ValueTask<double> LineBreakingSize(Canvas g, FlexItem item)
        {
            var minimum = _mainAxisIsPhysicalX ? await AutomaticMinimumWidth(g, item.Box, item.MeasuredMainSize) : null;
            return Math.Max(ClampMainAxis(item.Box, item.FlexBaseSize, item.MeasuredMainSize), minimum ?? 0);
        }

        // ─── Phase 4: flexible length resolution ──────────────────────────────────

        private async ValueTask ResolveFlexibleLengths(Canvas g, FlexLine line, double mainSize)
        {
            await ResolveAutoMinimums(g, line, mainSize);
            DistributeFlex(line, mainSize);

            foreach (var item in line.Items)
            {
                // Re-layout only when the final size differs from what was used during measurement
                if (Math.Abs(item.FinalMainSize - item.CurrentMainSize) > 0.5)
                    await ResizeItem(g, item, item.FinalMainSize);
            }
        }

        /// <summary>
        /// Resolves the final main size of each of <paramref name="line"/>'s items from its flex base size - CSS Flexbox 1 §9.7, with nothing laid out - so a line that
        /// is only being re-fitted, because its content is already partly on an earlier page, can answer without touching a box.
        /// </summary>
        /// <remarks>
        /// The line grows or shrinks according to the sizes its items have once each is held between its minimum and its maximum. An item whose share would take it past one
        /// of them is held there, and what it cannot take or give is shared again by the others.
        /// </remarks>
        private void DistributeFlex(FlexLine line, double mainSize)
        {
            var items = line.Items;
            var available = mainSize - (items.Count > 1 ? ParseMainGap(mainSize) * (items.Count - 1) : 0);
            var minimums = new double[items.Count];
            var maximums = new double[items.Count];
            var sizes = new double[items.Count];
            var used = 0d;

            for (var i = 0; i < items.Count; i++)
            {
                // No box is smaller than its borders and padding, and where the two limits conflict the minimum wins.
                minimums[i] = Math.Max(Math.Max(MainEdges(items[i].Box), items[i].AutoMinMainSize), ClampMainAxis(items[i].Box, 0, mainSize));
                maximums[i] = Math.Max(minimums[i], ClampMainAxis(items[i].Box, double.MaxValue, mainSize));
                sizes[i] = Math.Clamp(items[i].FlexBaseSize, minimums[i], maximums[i]);
                used += sizes[i] + items[i].MarginBefore + items[i].MarginAfter;
            }

            // A container sized to its content measured these items without the room for rounding they were given: they fill it exactly, and give up nothing.
            if (_mainAxisIsPhysicalX && used > available && used - available <= RoomForRounding * (items.Count + 1)) available = used;

            var grows = used < available;
            var factors = new double[items.Count];
            var weights = new double[items.Count];
            var frozen = new bool[items.Count];
            for (var i = 0; i < items.Count; i++)
            {
                var box = items[i].Box;
                var baseSize = items[i].FlexBaseSize;
                factors[i] = ParseFloat(grows ? box.FlexGrow : box.FlexShrink);
                weights[i] = grows ? factors[i] : factors[i] * Math.Max(0, baseSize - MainEdges(box));
                frozen[i] = weights[i] <= 0 || (grows ? baseSize > sizes[i] : baseSize < sizes[i]);
            }

            // Each pass holds at least one item more at its size, so there are as many as there are items at most.
            double? initialFreeSpace = null;
            for (var pass = 0; pass < items.Count && Array.IndexOf(frozen, false) >= 0; pass++)
            {
                double freeSpace = available, factorSum = 0, weightSum = 0;
                for (var i = 0; i < items.Count; i++)
                {
                    freeSpace -= (frozen[i] ? sizes[i] : items[i].FlexBaseSize) + items[i].MarginBefore + items[i].MarginAfter;
                    if (frozen[i]) continue;

                    factorSum += factors[i];
                    weightSum += weights[i];
                }

                // Factors that add up to less than one share out only that part of the room the line had to begin with (step 4 b).
                initialFreeSpace ??= freeSpace;
                if (factorSum < 1 && Math.Abs(initialFreeSpace.Value * factorSum) < Math.Abs(freeSpace)) freeSpace = initialFreeSpace.Value * factorSum;
                freeSpace = grows ? Math.Max(0, freeSpace) : Math.Min(0, freeSpace);

                var violation = 0d;
                var shares = new double[items.Count];
                for (var i = 0; i < items.Count; i++)
                {
                    if (frozen[i]) continue;

                    shares[i] = items[i].FlexBaseSize + freeSpace * (weights[i] / weightSum);
                    sizes[i] = Math.Clamp(shares[i], minimums[i], maximums[i]);
                    violation += sizes[i] - shares[i];
                }

                for (var i = 0; i < items.Count; i++)
                {
                    if (!frozen[i]) frozen[i] = violation == 0 || (violation > 0 ? sizes[i] > shares[i] : sizes[i] < shares[i]);
                }
            }

            for (var i = 0; i < items.Count; i++)
            {
                items[i].FinalMainSize = sizes[i];

                // For a column-direction container the main axis is height, and a flex item's used main
                // size is always definite once resolved (CSS Flexbox 1 SS9.7) - there is no "auto main
                // size" once this algorithm has run. Durably record it so a percentage-height descendant
                // can resolve against it (CssLayoutEngine.IsHeightDefinite/ResolveDefiniteHeightValue,
                // issue #1167) - Height's own CSS string only ever reflects this transiently, inside
                // ResizeItem's own temporary set/relayout/revert below.
                if (!_mainAxisIsPhysicalX)
                {
                    items[i].Box.AlgorithmicDefiniteHeight = sizes[i];
                    items[i].Box.ShrunkByFlexBelowContent = sizes[i] < items[i].NaturalMainSize - 0.5;
                }
            }
        }

        private double MainEdges(CssBox box) => _mainAxisIsPhysicalX
            ? box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth
            : box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderTopWidth + box.ActualBorderBottomWidth;

        /// <summary>
        /// Gives each item of an overflowing row its automatic minimum size (CSS Flexbox 1 §4.5), the size
        /// <c>min-width: auto</c> stops it shrinking below.
        /// </summary>
        /// <remarks>
        /// Only a row whose main axis is physical X is covered, and only when the line overflows or has a growing item
        /// (an exactly full line included, where a minimum can still push it past its container), since nothing else
        /// resizes an item. A scroll container's is zero, as is that of any item whose
        /// <c>min-width</c> is not <c>auto</c>. Otherwise it is the smaller of the specified size (when
        /// <c>width</c> is a definite length) and the content size suggestion (the min-content width), less
        /// than the definite <c>max-width</c>; a replaced element with a percentage width is compressible and
        /// has none. The size is an outer size, like <see cref="FlexItem.FlexBaseSize"/>.
        /// </remarks>
        private async ValueTask ResolveAutoMinimums(Canvas g, FlexLine line, double mainSize)
        {
            var container = line.MainSize ?? mainSize;
            var used = line.Items.Count > 1 ? ParseMainGap(container) * (line.Items.Count - 1) : 0;
            foreach (var item in line.Items)
                used += item.FlexBaseSize + item.MarginBefore + item.MarginAfter;
            var overflows = used > container;

            // A line with room to spare grows its items, and one whose growing items would end under their minimum is
            // resolved like an overflowing one (so is a line that exactly fills its container, once a minimum raises an item).
            var grows = !overflows && line.Items.Any(i => ParseFloat(i.Box.FlexGrow) > 0);

            // A row whose items fit and none of which grows is floored too: §4.5 clamps each item's hypothetical size by its automatic
            // minimum, and §9.7 compares the sum of those with the container, so an item shrunk to nothing beside a wide one is raised
            // to its minimum and the line then gives that room back. In a fitting column only an item with a basis of its own can be under its minimum.
            if (!_mainAxisIsPhysicalX)
            {
                await ResolveColumnAutoMinimums(g, line, container, itemsFlex: overflows || grows, overflows);
                return;
            }

            foreach (var item in line.Items)
            {
                using var stretched = StateTheStretchedSizeOf(item.Box);

                // A non-shrinking item is raised to its automatic minimum too (§4.5 clamps the hypothetical size, which §9.7 freezes it at): skipped,
                // `flex: 0 0 80px` beside a growing sibling with a long word was left at 80 and its word ran into the sibling's.
                if (await AutomaticMinimumWidth(g, item.Box, container) is { } minimum)
                    RecordAutoMinimum(item, minimum);
            }
        }

        /// <summary>
        /// The automatic minimum width (CSS Flexbox 1 §4.5) of a row item as an outer size, or null when it has none: its
        /// <c>min-width</c> is not <c>auto</c>, or it is a scroll container. The smaller of the specified size (a definite <c>width</c>; a percentage one resolves
        /// against <paramref name="container"/>, the line's main size) and the content size suggestion (the min-content
        /// width), less than the definite <c>max-width</c>.
        /// </summary>
        private async ValueTask<double?> AutomaticMinimumWidth(Canvas g, CssBox box, double container)
        {
            if (!string.Equals(box.MinWidth, Keywords.Auto, StringComparison.OrdinalIgnoreCase)
                || box.Overflow.Value != Css.Overflow.Visible)
                return null;

            // The content of a picture is as wide as the picture is by itself: the width it is stated to have is one of the sizes below (§4.5's specified size suggestion).
            var stated = box.Width;
            if (box.IsLaidOutAsItsOwnWord) box.Width = Keywords.Auto;
            var minimum = await CssLayoutEngine.GetMinContentWidth(g, box);
            if (!box.IsLaidOutAsItsOwnWord)
            {
                box.Width = Keywords.Auto;
                if (await CssLayoutEngine.WidthFromHeightAsync(g, box) is { } throughRatio) minimum = Math.Max(minimum, throughRatio + MainBoxSizeIncluded(box));
            }

            box.Width = stated;
            if (box.ContributionOfAPercentageSizedElement is { } contribution)
                minimum += contribution.MaxContent - contribution.MinContent;

            // A picture is drawn as large as it was last measured, which was without the width it states.
            if (box.IsLaidOutAsItsOwnWord && stated != Keywords.Auto) await box.MeasureWordsSize(g);

            if (CssValueParser.IsValidLength(box.Width))
                minimum = Math.Min(minimum, CssValueParser.ParseLength(box.Width, container, box) + MainBoxSizeIncluded(box));
            if (CssValueParser.IsValidLength(box.MaxWidth))
                minimum = Math.Min(minimum, CssValueParser.ParseLength(box.MaxWidth, container, box) + MainBoxSizeIncluded(box));
            return minimum;
        }

        /// <summary>
        /// <see cref="ResolveAutoMinimums"/> for a column container: <c>min-height: auto</c> stops an item of an overflowing
        /// line shrinking below its content height (CSS Flexbox 1 §4.5), or below its definite <c>height</c> when that is
        /// smaller. Scroll containers and items with a <c>min-height</c> of their own have none.
        /// </summary>
        /// <remarks>
        /// The content height is the height the item lays out to with <c>height: auto</c> at its cross size. An item whose
        /// hypothetical size came from <c>height</c> or <c>flex-basis</c> is laid out that way once more to learn it, and
        /// then laid out again at its hypothetical size, so the box is left as <see cref="MeasureItem"/> left it.
        /// </remarks>
        /// <param name="g">The canvas the content is measured with.</param>
        /// <param name="line">The line.</param>
        /// <param name="container">The container's height.</param>
        /// <param name="itemsFlex">Whether the line shares free space among its items, or takes from them what it lacks; where it does neither, an item is under its minimum only
        /// because its <c>flex-basis</c> says so.</param>
        /// <param name="overflows">Whether the line lacks room.</param>
        private async ValueTask ResolveColumnAutoMinimums(Canvas g, FlexLine line, double container, bool itemsFlex, bool overflows)
        {
            foreach (var item in line.Items)
            {
                var box = item.Box;
                if (!string.Equals(box.MinHeight, Keywords.Auto, StringComparison.OrdinalIgnoreCase)
                    || box.Overflow.Value != Css.Overflow.Visible)
                    continue;
                if (!box.FlexBasis.Value.IsValue && (!itemsFlex || (overflows && ParseFloat(box.FlexShrink) <= 0)))
                    continue;
                var content = item.NaturalMainSize;
                var heightIsDefinite = CssValueParser.IsValidLength(box.Height);
                // NaturalMainSize is the content height when nothing but auto layout sized the item: no height, and a
                // basis that is auto/content (or zero, where MeasureItem lays the item out at its own height).
                var hypotheticalFromAuto = !heightIsDefinite
                    && ((!box.FlexBasis.Value.IsValue && box.FlexBasis.Value.Keyword is not FlexBasisKeyword.Stretch)
                        || item.FlexBaseSize == 0);

                if (box.IsLaidOutAsItsOwnWord)
                {
                    using var stretched = StateTheStretchedSizeOf(box);
                    if (await ReplacedContentSuggestionAsync(g, item) is not { } suggestion) continue;
                    content = suggestion;
                }
                else if (box.WritingMode.Value.IsVertical())
                {
                    // The height of vertical text is the length of its lines: what it cannot be less than is its longest word, as with the width of horizontal text.
                    if (!hypotheticalFromAuto) await ResizeItemToItsContent(g, item);
                    content = box.ActualBoxSizingHeight;

                    if (box.WhiteSpacePermitsWrapping)
                    {
                        await ResizeItem(g, item, 0);
                        content = Math.Min(content, box.MinContentExtentAfterLayoutWithoutRoom());
                    }

                    await ResizeItem(g, item, item.FlexBaseSize);
                }
                else if (!hypotheticalFromAuto)
                {
                    await ResizeItemToItsContent(g, item);
                    content = box.ActualBoxSizingHeight;

                    await ResizeItem(g, item, item.FlexBaseSize);
                }

                var minimum = content;
                // A percentage height is a specified size only when its basis, the container's height, is definite (css-sizing-3: it
                // behaves as auto otherwise, and an auto-height column has no height before its items are laid out), and then it is
                // resolved against the container's main size like a length is (§4.5; Chromium ResolveMainBlockLength, Gecko IsAutoBSize).
                if (heightIsDefinite && (!box.Height.EndsWith('%') || CssLayoutEngine.IsHeightDefinite(_flexBox)))
                    minimum = Math.Min(minimum, CssValueParser.ParseLength(box.Height, container, box) + MainBoxSizeIncluded(box));
                if (CssValueParser.IsValidLength(box.MaxHeight))
                    minimum = Math.Min(minimum, CssValueParser.ParseLength(box.MaxHeight, container, box) + MainBoxSizeIncluded(box));

                RecordAutoMinimum(item, minimum);
            }
        }

        /// <summary>
        /// The size a replaced column item's <c>min-height: auto</c> starts from (CSS Flexbox 1 §4.5): the height its aspect ratio gives its width where that is
        /// definite (stated by the author, or the one it is stretched to), else the natural height of the picture. Null when it has neither, where nothing floors it.
        /// </summary>
        private async ValueTask<double?> ReplacedContentSuggestionAsync(Canvas g, FlexItem item)
        {
            var box = item.Box;
            if (await CssLayoutEngineGrid.GetReplacedNaturalSizeAsync(g, box) is not { } natural) return null;

            var verticalExtras = box.ActualPaddingTop + box.ActualPaddingBottom + box.ActualBorderTopWidth + box.ActualBorderBottomWidth;
            double? suggestion = natural.HeightUnits is { } naturalHeight ? naturalHeight + verticalExtras : null;

            if (natural.Ratio is not (> 0 and var ratio)) return suggestion;

            // The least and the greatest width there may be count through the ratio too, for a picture whose width follows from its height as well.
            var room = _flexBox.ClientRight - _flexBox.ClientLeft;
            var horizontalExtras = box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualBorderRightWidth;
            var width = WidthOf(box.Width) ?? natural.HeightUnits * ratio;
            if (WidthOf(box.MaxWidth) is { } most) width = Math.Min(width ?? most, most);
            if (WidthOf(box.MinWidth) is { } least) width = Math.Max(width ?? least, least);
            if (width is not null) suggestion = width / ratio + verticalExtras;

            return suggestion;

            double? WidthOf(string value) => CssValueParser.IsValidLength(value)
                ? Math.Max(0, CssValueParser.ParseLength(value, room, box) + CrossBoxSizeIncluded(box) - horizontalExtras)
                : null;
        }

        /// <summary>
        /// Stores <paramref name="minimum"/> as the item's automatic minimum. One above the item's flex base size raises it
        /// (§9.7 step 3 freezes such an item at its minimum), on an overflowing line as on one with room to spare: a basis of 0
        /// next to content that already fills the line still leaves the item its content (see <see cref="DistributeFlex"/>).
        /// </summary>
        private static void RecordAutoMinimum(FlexItem item, double minimum) => item.AutoMinMainSize = minimum;

        /// <summary>
        /// States how long the lines of <paramref name="item"/>, one in vertical text, may be while nothing gives it a height: as long as they are where they run along the main axis, which
        /// shares the room out afterwards, and as long as the container is high where they run across it.
        /// </summary>
        private void StateTheRoomForLines(CssBox item, bool hasDefiniteHeight)
        {
            if (!item.WritingMode.Value.IsVertical()) return;

            item.StripInlineExtent = null;

            if (!_mainAxisIsPhysicalX)
            {
                item.VerticalInlineRoom = UnlimitedLineRoom;
                return;
            }

            var room = hasDefiniteHeight ? _flexBox.ClientBottom - _flexBox.ClientTop : _flexBox.WritingMode.Value.IsVertical() ? _flexBox.VerticalLineRoom() : (double?)null;
            item.VerticalInlineRoom = room is { } known
                ? Math.Max(1, known - item.ActualMarginTop - item.ActualMarginBottom - item.ActualPaddingTop - item.ActualPaddingBottom - item.ActualBorderTopWidth - item.ActualBorderBottomWidth)
                : null;
        }

        /// <summary>The border-box height an item has in a container as high as its content: its <c>height</c>, or the length of its lines, within its <c>min-height</c> and <c>max-height</c>.</summary>
        private async ValueTask<double> MaxContentContributionAlongTheLines(Canvas g, FlexItem item)
        {
            var box = item.Box;
            double size;

            if (CssValueParser.IsValidLength(box.Height) && !CssValueParser.DependsOnPercentage(box.Height))
            {
                size = CssValueParser.ParseLength(box.Height, 0, box) + MainBoxSizeIncluded(box);
            }
            else
            {
                await ResizeItemToItsContent(g, item);
                size = box.ActualBoxSizingHeight;
            }

            if (CssValueParser.IsValidLength(box.MaxHeight) && !CssValueParser.DependsOnPercentage(box.MaxHeight))
                size = Math.Min(size, CssValueParser.ParseLength(box.MaxHeight, 0, box) + MainBoxSizeIncluded(box));
            if (CssValueParser.IsValidLength(box.MinHeight) && !CssValueParser.DependsOnPercentage(box.MinHeight))
                size = Math.Max(size, CssValueParser.ParseLength(box.MinHeight, 0, box) + MainBoxSizeIncluded(box));

            return size;
        }

        /// <summary>Lays an item of a container whose main axis is the height out at the height of its content.</summary>
        private async ValueTask ResizeItemToItsContent(Canvas g, FlexItem item)
        {
            var box = item.Box;
            var saved = box.Height;
            box.Height = Keywords.Auto;
            box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
            box.ActualBottom = box.Location.Y;
            box.RectanglesReset();
            await PerformLayoutBlockified(g, box);
            box.Height = saved;
        }

        private async ValueTask ResizeItem(Canvas g, FlexItem item, double finalSize)
        {
            // finalSize is the outer size (content + padding + border); the CSS property takes a
            // content-box value for content-box items but the full outer size for border-box items
            // (MainBoxSizeIncluded resolves which, per axis).
            string saved;
            double cssContentSize = Math.Max(0, finalSize - MainBoxSizeIncluded(item.Box));
            if (_mainAxisIsPhysicalX)
            {
                saved = item.Box.Width;
                item.Box.Width = FormatLayoutUnits(cssContentSize, item.Box);
            }
            else
            {
                saved = item.Box.Height;
                item.Box.Height = FormatLayoutUnits(cssContentSize, item.Box);
            }

            item.Box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
            item.Box.ActualBottom = item.Box.Location.Y;
            item.Box.RectanglesReset();
            await PerformLayoutBlockified(g, item.Box);

            if (_mainAxisIsPhysicalX) item.Box.Width  = saved;
            else                      item.Box.Height = saved;

            item.LaidOutMainSize = finalSize;
        }

        // ─── Phase 4b: column cross-axis (width) shrink-to-fit ────────────────────

        /// <summary>
        /// For a column-direction flex item whose resolved alignment is not <c>stretch</c> and whose width is
        /// auto, re-lays the item out at its fit-content (max-content, capped at the container cross size)
        /// width, so <c>ActualBoxSizingWidth</c> reflects the content width instead of the
        /// container-fill width a blockified auto-width block produces. This is what lets the existing
        /// cross-axis positioning (<see cref="ComputeCrossOffsets"/>/<see cref="AssignLocations"/>) actually
        /// center / end-align / start-align the item (CSS Flexbox 1 §7.5 hypothetical cross size, §8.3). A
        /// stretch item (or the default, since <c>align-items</c> defaults to <c>normal</c> ≡ stretch) is left
        /// full-width, and a definite-width item is left at its width.
        /// </summary>
        private async ValueTask ShrinkColumnItemToContentWidth(Canvas g, FlexItem item, double containerCrossSize, double mainSize)
        {
            var box = item.Box;

            // Resolve the item's effective cross-axis alignment (same idiom as ComputeCrossOffsets).
            var align = box.AlignSelf.Value == AlignItem.Auto ? _flexBox.AlignItems.Value : box.AlignSelf.Value;

            // An item with an auto cross margin is never stretched (§8.3: stretch needs "neither of the
            // cross-axis margins" to be auto), so it takes its fit-content width whatever its alignment says -
            // that is what leaves the free space its auto margin will absorb.
            if (align is AlignItem.Stretch or AlignItem.Normal && !HasAutoCrossMargin(box)) return;

            // Only auto-width items shrink; a definite width is already the item's cross size.
            if (CssValueParser.IsValidLength(box.Width)) return;

            // A box of vertical text is as wide as its lines are, and it has as many as its height makes.
            if (box.WritingMode.Value.IsVertical() && !box.IsLaidOutAsItsOwnWord) return;

            // Available cross size: the container's inner width minus the item's own cross margins (0 when
            // the container cross size is unknown → no cap). Subtracting the margins keeps an overflowing item
            // (content wider than the container) at the container-minus-margins width block layout already
            // gave it, rather than re-expanding it to the full container width and pushing the margins into
            // overflow. An auto margin counts as 0 here - it is what will absorb whatever is left.
            double crossMargins = CrossMarginBefore(box) + CrossMarginAfter(box);
            double available = containerCrossSize > 0 ? Math.Max(0, containerCrossSize - crossMargins) : double.MaxValue;

            // A picture is as wide as its aspect ratio makes its height, which is the one the line gave it, and does not give way to a narrower container.
            var ownHeight = box.Height;
            if (box.IsLaidOutAsItsOwnWord)
            {
                box.Height = FormatLayoutUnits(Math.Max(0, item.FinalMainSize - MainBoxSizeIncluded(box)), box);
                available = double.MaxValue;
            }

            // No narrower than its content can be: a longer word sticks out on the side the alignment leaves.
            double fitOuter = Math.Max(await CssLayoutEngine.GetFitContentWidth(g, box, available), await CssLayoutEngine.GetMinContentWidth(g, box));
            if (!box.IsLaidOutAsItsOwnWord && CssLayoutEngine.PreferredRatioOf(box) is not null)
            {
                // The line has settled the height, and the ratio makes the width of it.
                box.Height = FormatLayoutUnits(Math.Max(0, item.FinalMainSize - MainBoxSizeIncluded(box)), box);
                if (await CssLayoutEngine.WidthFromHeightAsync(g, box) is { } throughRatio) fitOuter = throughRatio + box.ActualBoxSizeIncludedWidth;
            }

            box.Height = ownHeight;

            // Clamp by the cross-axis min/max-width (outer sizes), min winning over max per CSS 2.1 §10.4.
            if (CssValueParser.IsValidLength(box.MaxWidth))
                fitOuter = Math.Min(fitOuter, CssValueParser.ParseLength(box.MaxWidth, containerCrossSize, box) + box.ActualBoxSizeIncludedWidth);
            if (box.MinWidth != "0" && CssValueParser.IsValidLength(box.MinWidth))
                fitOuter = Math.Max(fitOuter, CssValueParser.ParseLength(box.MinWidth, containerCrossSize, box) + box.ActualBoxSizeIncludedWidth);

            // Nothing to do if it already matches (e.g. content wider than the container → full width).
            if (Math.Abs(fitOuter - box.ActualBoxSizingWidth) <= 0.5) return;

            // Re-lay out at the fit-content width, locking the main-axis height to its resolved size —
            // mirroring the column stretch re-layout branch in ComputeCrossOffsets. fitOuter and
            // item.FinalMainSize are both outer sizes; box.Width/Height must hold whatever
            // ActualBoxSizeIncludedWidth/Height's own box-sizing contract expects (content-space for
            // content-box, the full outer size for border-box) — not the item's raw padding/border,
            // which a border-box item's own Width/Height must not have subtracted at all.
            var savedWidth = box.Width;
            var savedHeight = box.Height;
            box.Width = FormatLayoutUnits(Math.Max(0, fitOuter - box.ActualBoxSizeIncludedWidth), box);
            box.Height = FormatLayoutUnits(Math.Max(0, item.FinalMainSize - MainBoxSizeIncluded(box)), box);
            box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
            box.ActualBottom = box.Location.Y;
            box.RectanglesReset();
            await PerformLayoutBlockified(g, box);
            box.Width = savedWidth;
            box.Height = savedHeight;
        }

        // ─── Phase 5: cross sizes ─────────────────────────────────────────────────

        /// <summary>
        /// <paramref name="size"/> held between the container's <c>min</c> and <c>max</c> cross size (height for a row, width for a column), as an inner size. A percentage has nothing to
        /// resolve against while the container's own cross size is not known, so it is not applied.
        /// </summary>
        private double ClampToContainerCrossBounds(double size)
        {
            var max = _mainAxisIsPhysicalX ? _flexBox.MaxHeight : _flexBox.MaxWidth;
            var min = _mainAxisIsPhysicalX ? _flexBox.MinHeight : _flexBox.MinWidth;
            var edges = _mainAxisIsPhysicalX
                ? _flexBox.ActualPaddingTop + _flexBox.ActualPaddingBottom + _flexBox.ActualBorderTopWidth + _flexBox.ActualBorderBottomWidth
                : _flexBox.ActualPaddingLeft + _flexBox.ActualPaddingRight + _flexBox.ActualBorderLeftWidth + _flexBox.ActualBorderRightWidth;
            var includedByBoxSizing = _mainAxisIsPhysicalX ? _flexBox.ActualBoxSizeIncludedHeight : _flexBox.ActualBoxSizeIncludedWidth;

            double Inner(string value) => CssValueParser.ParseLength(value, 0, _flexBox) + includedByBoxSizing - edges;

            if (CssValueParser.IsValidLength(max) && !CssValueParser.DependsOnPercentage(max))
                size = Math.Min(size, Inner(max));
            if (CssValueParser.IsValidLength(min) && !CssValueParser.DependsOnPercentage(min))
                size = Math.Max(size, Inner(min));

            return Math.Max(0, size);
        }

        private double ComputeLineCrossSize(FlexLine line)
        {
            if (line.Items.Count == 0) return 0;
            // The item's outer cross size, with an auto cross margin counted as 0 (§9.4 step 8 - the free
            // space it later absorbs is measured against exactly this line size).
            var tallest = line.Items.Max(i =>
                (_mainAxisIsPhysicalX ? i.Box.ActualBoxSizingHeight : i.Box.ActualBoxSizingWidth)
                    + CrossMarginBefore(i.Box) + CrossMarginAfter(i.Box));

            // The items on one baseline reach further together than any of them does alone.
            return MeasureBaselineGroup(line) is { } group ? Math.Max(tallest, group.Above + group.Below) : tallest;
        }

        /// <summary>
        /// The items of <paramref name="line"/> that share a baseline (css-flexbox-1 section 8.3): how far each one's is below the top of its border box, and the furthest that any
        /// of their margin edges is above and below it. Null where none is aligned that way.
        /// </summary>
        private (Dictionary<FlexItem, double> Offsets, double Above, double Below)? MeasureBaselineGroup(FlexLine line)
        {
            // Lines of text have a baseline only across a horizontal main axis; in a column the alignment falls back to the start.
            if (!_mainAxisIsPhysicalX) return null;

            Dictionary<FlexItem, double>? offsets = null;
            double above = 0, below = 0;

            foreach (var item in line.Items)
            {
                var box = item.Box;
                var align = box.AlignSelf.Value == AlignItem.Auto ? _flexBox.AlignItems.Value : box.AlignSelf.Value;

                // An item placed by its auto cross margins is not aligned by its baseline at all (the
                // margins override align-self), so it must not pull the shared baseline group around.
                if (align != AlignItem.Baseline || HasAutoCrossMargin(box)) continue;

                // One without a line of text stands on the baseline by the bottom of its border box (css-flexbox-1 section 8.5).
                var offset = BaselineAlignment.GetItemBaselineOffset(box) ?? box.ActualBoxSizingHeight;

                (offsets ??= [])[item] = offset;
                above = Math.Max(above, CrossMarginBefore(box) + offset);
                below = Math.Max(below, box.ActualBoxSizingHeight - offset + CrossMarginAfter(box));
            }

            return offsets is null ? null : (offsets, above, below);
        }

        /// <summary>
        /// The item the container takes its first baseline from (css-flexbox-1 section 8.5): in the line nearest to the start, one that is aligned by its baseline, or the one nearest
        /// to the start. A reversed container begins with the last of them.
        /// </summary>
        private CssBox? BaselineItemOf(List<FlexLine> lines)
        {
            if (lines.Count == 0 || lines[_isWrapReverse ? ^1 : 0] is not { Items: { Count: > 0 } items } line) return null;

            return (MeasureBaselineGroup(line) is { } group ? items.Find(group.Offsets.ContainsKey) : items[FlowIsReversed ? ^1 : 0])?.Box;
        }

        // ─── Phase 6: align-content ───────────────────────────────────────────────

        /// <summary>
        /// Places every line on the cross axis: <c>align-content</c> against the container's free cross
        /// space, then <c>flex-wrap: wrap-reverse</c>'s reversal of the stacking direction.
        /// </summary>
        /// <param name="lines">the container's lines, in flow order</param>
        /// <param name="remaining">free cross space left over once every line has its cross size</param>
        /// <param name="crossGap">the used cross-axis gap between two adjacent lines</param>
        /// <param name="containerCrossSize">the container's inner cross size</param>
        /// <param name="crossSizeIsDefinite">
        /// whether <paramref name="containerCrossSize"/> is the container's own definite size, rather
        /// than a placeholder for one the lines themselves decide. Always true in a column direction,
        /// where the cross axis is the (already resolved) inline one
        /// </param>
        private void DistributeCrossSpace(List<FlexLine> lines, double remaining, double crossGap,
            double containerCrossSize, bool crossSizeIsDefinite)
        {
            if (lines.Count == 0) return;

            var (offset, spacing) = ContentDistribution(_flexBox.AlignContent.ToString(), remaining, lines.Count, _isWrapReverse);
            var stretch = IsStretchedContent(_flexBox.AlignContent.Value) ? Math.Max(0, remaining) / lines.Count : 0;

            foreach (var line in lines)
            {
                line.CrossSize += stretch;
                line.CrossOffset = offset;
                offset += line.CrossSize + crossGap + spacing;
            }

            if (!_isWrapReverse) return;

            // `wrap-reverse` swaps the cross-start and cross-end directions
            // (https://www.w3.org/TR/css-flexbox-1/#flex-wrap-property), so the lines are stacked the
            // other way round — each still occupying its own cross size, in sequence, with whatever
            // align-content put between them. Reflecting each line's placed strip about the middle of
            // the container's cross axis is exactly that stack: it reverses the order while every line
            // keeps its own size and every gap keeps its own width, read in the new direction.
            //
            // Permuting the *offsets* instead — giving line[i] the offset computed for line[n-1-i] —
            // is only the same thing when every line has the same cross size. Where they differ, a line
            // lands at an offset computed for a line of another size and the two overlap, and the
            // container is sized from the wrong end of the stack (issue #458).
            //
            // The reflection is about the container's own cross size, so lines that do not fit overflow
            // the cross-end edge, which wrap-reverse has put at the top (row) / left (column). Only an
            // *indefinite* cross size reflects about the lines' own extent instead — there it is the
            // lines that decide the container's size, so nothing can overflow it. A definite size of
            // zero is a real size and belongs to the first case, not the second.
            double crossExtent = crossSizeIsDefinite
                ? Math.Max(0, containerCrossSize)
                : lines.Max(l => l.CrossOffset + l.CrossSize);

            foreach (var l in lines)
                l.CrossOffset = crossExtent - (l.CrossOffset + l.CrossSize);
        }

        private static bool IsStretchedContent(AlignContent value) => value is AlignContent.Stretch or AlignContent.Normal;

        private bool FlowIsReversed => _flexBox.FlexDirection.Value is FlexDirection.RowReverse or FlexDirection.ColumnReverse;

        /// <summary>
        /// Where the first of <paramref name="count"/> items or lines begins, from the edge the flow starts at, and what is put between them
        /// (CSS Box Alignment 3 sections 4.3 to 5.3). Where they need more room than there is, <paramref name="free"/> is negative: they stick out on the side away
        /// from the edge they are aligned to, on both where they are centered, and only past the end edge of the writing mode where the alignment is
        /// <c>safe</c> or falls back to a safe one, as <c>space-around</c> and <c>space-evenly</c> do. <c>space-between</c> falls back to <c>flex-start</c>.
        /// </summary>
        /// <param name="alignment">the value of <c>justify-content</c> or <c>align-content</c></param>
        /// <param name="free">the room the items or lines leave, negative where they have too little</param>
        /// <param name="count">how many items or lines there are</param>
        /// <param name="isReversed">whether the flow starts at the end edge of the writing mode, as <c>row-reverse</c> and <c>wrap-reverse</c> make it</param>
        /// <param name="startsAtTheRight">for an axis that runs across the page, whether the flow starts at the right</param>
        internal static (double Start, double Between) ContentDistribution(string alignment, double free, int count, bool isReversed, bool? startsAtTheRight = null)
        {
            var start = isReversed ? free : 0;
            var words = alignment.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return (0, 0);

            if (free < 0 && words[0].Isi(Keywords.Safe)) return (start, 0);

            return words[^1].ToLowerInvariant() switch
            {
                Keywords.Center => (free / 2, 0),
                Keywords.FlexEnd => (free, 0),
                Keywords.Start => (start, 0),
                Keywords.End => (free - start, 0),
                Keywords.Left => (startsAtTheRight is { } atTheRight ? atTheRight ? free : 0 : start, 0),
                Keywords.Right => (startsAtTheRight is { } atTheRight ? atTheRight ? 0 : free : start, 0),
                Keywords.SpaceBetween => (0, count > 1 ? Math.Max(0, free) / (count - 1) : 0),
                Keywords.SpaceAround => free < 0 ? (start, 0) : (free / count / 2, free / count),
                Keywords.SpaceEvenly => free < 0 ? (start, 0) : (free / (count + 1), free / (count + 1)),
                _ => (0, 0)
            };
        }

        // ─── Phase 7: justify-content ─────────────────────────────────────────────

        private void ComputeMainOffsets(FlexLine line, double mainSize, bool indefiniteMainSize)
        {
            double mainGap = ParseMainGap(mainSize);
            double totalGapSpace = line.Items.Count > 1 ? mainGap * (line.Items.Count - 1) : 0;

            double usedSpace = line.Items.Sum(i =>
                i.FinalMainSize + i.MarginBefore + i.MarginAfter);
            double freeSpace = indefiniteMainSize ? 0 : mainSize - usedSpace - totalGapSpace;
            int n = line.Items.Count;

            // Auto margins on the main axis absorb free space before justify-content runs
            // (spec §8.1). A negative freeSpace (overflow) leaves auto margins at zero.
            int autoMarginCount = line.Items.Sum(i => (i.MarginBeforeAuto ? 1 : 0) + (i.MarginAfterAuto ? 1 : 0));
            if (autoMarginCount > 0 && freeSpace > 0)
            {
                double share = freeSpace / autoMarginCount;
                foreach (var i in line.Items)
                {
                    if (i.MarginBeforeAuto) i.MarginBefore = share;
                    if (i.MarginAfterAuto)  i.MarginAfter  = share;
                }
                freeSpace = 0;
            }

            // `left` and `right` are physical keywords (CSS Box Alignment 3 section 8.3): the flow starts at one of them or at the other, and they fall back to
            // `start` where the main axis is not parallel to the physical left/right axis (flex-direction: column under horizontal-tb, or row under a vertical
            // writing mode, #645).
            var (startOffset, spacing) = ContentDistribution(_flexBox.JustifyContent.ToString(), freeSpace, n, FlowIsReversed,
                _mainAxisIsPhysicalX ? _effectiveMainStartIsAtMax : null);

            double cursor = startOffset;
            foreach (var item in line.Items)
            {
                item.MainOffset = cursor + item.MarginBefore;
                cursor += item.FinalMainSize + item.MarginBefore + item.MarginAfter + mainGap + spacing;
            }
        }

        // ─── Phase 8: align-items / align-self ───────────────────────────────────

        private async ValueTask ComputeCrossOffsets(Canvas g, FlexLine line)
        {
            // The baselines the items share are flushed as a group against the line's cross-start edge (§8.3), which `wrap-reverse` has moved to the far side: the item that lands
            // flush there is the one furthest from the baseline in that direction, not the one with the largest ascent.
            var baselineGroup = MeasureBaselineGroup(line);

            foreach (var item in line.Items)
            {
                var align = item.Box.AlignSelf.Value == AlignItem.Auto ? _flexBox.AlignItems.Value : item.Box.AlignSelf.Value;

                // Reset every pass, before deciding whether this item's cross axis (row-direction only;
                // height is the main axis under column-direction, recorded separately by
                // ResolveFlexibleLengths) actually stretches this time - a stale value from an earlier
                // pass, or from an alignment that no longer resolves to stretch, must not leak through.
                // The Stretch/Normal case below re-sets this when it does apply.
                if (_mainAxisIsPhysicalX) item.Box.AlgorithmicDefiniteHeight = null;

                // Cross-start's own physical side, from writing-mode alone (CrossBefore/CrossAfter,
                // sharing MainBefore/MainAfter's underlying PhysicalBefore rule), deliberately ignoring
                // _isWrapReverse here too: that swap is handled separately by flushCrossStart/flushCrossEnd
                // below, exactly mirroring how _isReverse never touched the original (pre-writing-mode)
                // Left/Top-only version of this pair either.
                // An auto cross margin reads as 0 here (CrossMarginBefore/After) - see the auto-margin arm just
                // below, which is the one place that shares the line's free space into it.
                double crossMarginBefore = CrossMarginBefore(item.Box);
                double crossMarginAfter = CrossMarginAfter(item.Box);
                double itemCrossSize = _mainAxisIsPhysicalX ? item.Box.ActualBoxSizingHeight : item.Box.ActualBoxSizingWidth;

                // CSS Flexbox 1 §9.4 step 11 (§8.1): an item with an auto margin in the cross axis has it
                // absorb the line's free cross space, and that overrides align-self entirely - the item is
                // not stretched, not centred, not flushed to an edge. Positive free space is shared equally
                // among the auto margins; an item that overflows its line ignores its auto margins and sits
                // at the block-start edge (its start margin - auto or not - is that edge's margin).
                //
                // Deliberately independent of _isWrapReverse: an auto margin names a physical side
                // (CrossBefore/CrossAfter, writing-mode only), so `margin-top: auto` puts a row item at the
                // bottom of its line whichever way the container's lines are stacked. The wrap-reverse swap
                // belongs to the flex-start/flex-end arms below, which this branch bypasses on purpose.
                bool crossBeforeAuto = IsCrossMarginBeforeAuto(item.Box);
                bool crossAfterAuto = IsCrossMarginAfterAuto(item.Box);
                if (crossBeforeAuto || crossAfterAuto)
                {
                    double freeCross = line.CrossSize - itemCrossSize - crossMarginBefore - crossMarginAfter;
                    item.CrossOffset = freeCross <= 0 ? crossMarginBefore
                        : crossBeforeAuto && crossAfterAuto ? freeCross / 2
                        : crossBeforeAuto ? freeCross + crossMarginBefore
                        : crossMarginBefore;
                    continue;
                }

                // `flex-wrap: wrap-reverse` swaps the cross-start and cross-end directions
                // (https://www.w3.org/TR/css-flexbox-1/#flex-wrap-property), and that swap applies inside a
                // line as much as it does to the stack of lines: "flush with the line's cross-start edge"
                // (§8.3) names the *bottom* of a row line under wrap-reverse, and cross-end names its top.
                // So the two flush arms exchange places, while everything else here is unaffected — center
                // is symmetric even with unequal cross margins (the margin box is centred either way), and
                // an item that really stretches fills the line and is on both edges at once.
                //
                // This is a different reversal from the one DistributeCrossSpace applies, which stacks the
                // *lines* the other way round. They compose; applying either one twice cancels it.
                double flushCrossStart = _isWrapReverse
                    ? line.CrossSize - itemCrossSize - crossMarginAfter
                    : crossMarginBefore;
                double flushCrossEnd = _isWrapReverse
                    ? crossMarginBefore
                    : line.CrossSize - itemCrossSize - crossMarginAfter;

                switch (align)
                {
                    case AlignItem.FlexEnd:
                    case AlignItem.End:
                    case AlignItem.SelfEnd:
                        item.CrossOffset = flushCrossEnd;
                        break;
                    case AlignItem.Center:
                        item.CrossOffset = (line.CrossSize - itemCrossSize - crossMarginBefore - crossMarginAfter) / 2
                                         + crossMarginBefore;
                        break;
                    case AlignItem.Stretch:
                    case AlignItem.Normal:
                    {
                        bool canStretch = _mainAxisIsPhysicalX
                            ? !CssValueParser.IsValidLength(item.Box.Height)
                            : !CssValueParser.IsValidLength(item.Box.Width);

                        if (canStretch)
                        {
                            double targetCross = line.CrossSize - crossMarginBefore - crossMarginAfter;
                            double currentCross = _mainAxisIsPhysicalX ? item.Box.ActualBoxSizingHeight : item.Box.ActualBoxSizingWidth;

                            // CSS Flexbox 1 SS9.4 step 7 (stretch): a definite value by construction, for
                            // both single-line and multi-line containers - line.CrossSize is already
                            // resolved by this point regardless. Durably recorded here (rather than only
                            // reflected transiently in item.Box.Height's own string below) so a
                            // percentage-height descendant can resolve against it (issue #1167).
                            if (_mainAxisIsPhysicalX) item.Box.AlgorithmicDefiniteHeight = targetCross;
                            if (Math.Abs(targetCross - currentCross) > 0.5)
                            {
                                if (_mainAxisIsPhysicalX)
                                {
                                    var savedHeight = item.Box.Height;
                                    var savedWidth  = item.Box.Width;
                                    // Cross-axis stretch: set explicit Height for the re-layout but also
                                    // lock the main-axis Width (already-final, box-sizing-aware, from
                                    // ResizeItem) so GetBoxWidth can't fall back to container fill - both
                                    // locked axes hold outer size for border-box, content size for
                                    // content-box, per each axis's own BoxSizeIncluded helper.
                                    double crossContent = Math.Max(0, targetCross - CrossBoxSizeIncluded(item.Box));
                                    item.Box.Height = FormatLayoutUnits(crossContent, item.Box);
                                    item.Box.Width  = FormatLayoutUnits(Math.Max(0, item.FinalMainSize - MainBoxSizeIncluded(item.Box)), item.Box);
                                    item.Box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
                                    item.Box.ActualBottom = item.Box.Location.Y;
                                    item.Box.RectanglesReset();
                                    await PerformLayoutBlockified(g, item.Box);
                                    item.Box.Height = savedHeight;
                                    item.Box.Width  = savedWidth;
                                }
                                else
                                {
                                    var savedWidth  = item.Box.Width;
                                    var savedHeight = item.Box.Height;
                                    // Main axis physical Y: lock cross Width for the re-layout and lock the
                                    // main-axis Height (already-final, box-sizing-aware, from ResizeItem) so
                                    // GetBoxHeight can't fall back to shrink-to-content - both locked axes
                                    // hold outer size for border-box, content size for content-box, per each
                                    // axis's own BoxSizeIncluded helper.
                                    double crossContent = Math.Max(0, targetCross - CrossBoxSizeIncluded(item.Box));
                                    item.Box.Width  = FormatLayoutUnits(crossContent, item.Box);
                                    item.Box.Height = FormatLayoutUnits(Math.Max(0, item.FinalMainSize - MainBoxSizeIncluded(item.Box)), item.Box);
                                    item.Box.Location = new PaintPoint(_flexBox.ClientLeft, _flexBox.ClientTop);
                                    item.Box.ActualBottom = item.Box.Location.Y;
                                    item.Box.RectanglesReset();
                                    await PerformLayoutBlockified(g, item.Box);
                                    item.Box.Width  = savedWidth;
                                    item.Box.Height = savedHeight;
                                }
                            }
                        }
                        // An item that could not stretch (it has a definite cross size) falls back to
                        // flex-start, so it takes the swapped edge with it — that fallback, not an explicit
                        // `align-items: flex-start`, is the common way a wrap-reverse container reaches here.
                        // The cross size is re-read rather than reused from above: the branch that just ran
                        // may have re-laid the item out at the line's cross size, and the swapped edge is
                        // measured against the size the item actually ended up with.
                        //
                        // An item that does fill its line is on both edges at once, and its re-laid-out size
                        // goes through a string round-trip on the way (FormatLayoutUnits), so subtracting it
                        // back off the line's own cross size does not land exactly on the margin it started
                        // from. Below the same 0.5 tolerance the re-layout itself uses, take the margin —
                        // otherwise a stretched item moves by ~1e-4 and redraws its whole border.
                        double stretchedCross = _mainAxisIsPhysicalX ? item.Box.ActualBoxSizingHeight : item.Box.ActualBoxSizingWidth;
                        double stretchedCrossStart = line.CrossSize - stretchedCross - crossMarginAfter;
                        item.CrossOffset = _isWrapReverse && stretchedCrossStart - crossMarginBefore > 0.5
                            ? stretchedCrossStart
                            : crossMarginBefore;
                        break;
                    }
                    case AlignItem.Baseline when baselineGroup is not null && baselineGroup.Value.Offsets.TryGetValue(item, out var itemBaseline):
                        // The group's baselines align with each other either way; what the swap changes is
                        // which end of the line the group is flushed against.
                        item.CrossOffset = _isWrapReverse
                            ? line.CrossSize - baselineGroup.Value.Below - itemBaseline
                            : baselineGroup.Value.Above - itemBaseline;
                        break;
                    default: // flex-start / start / self-start / baseline fallback (column-direction)
                        item.CrossOffset = flushCrossStart;
                        break;
                }
            }
        }

        // ─── Phase 9: final locations ─────────────────────────────────────────────

        private void AssignLocations(List<FlexLine> lines)
        {
            // Each axis's own physical-min/-max coordinates, independent of which end main-start/
            // cross-start actually is - that is resolved separately below (_mainStartIsAtMax/
            // _crossStartIsAtMax), the same split ComputeMainOffsets' justify-content: left/right handling
            // already uses, rather than trying to fold "which coordinate is start" and "which physical
            // side that is" into one pair of variables the way this method did before it had to know
            // about more than horizontal-tb's own ltr Left/Top-is-always-start assumption.
            double mainPhysicalMin = _mainAxisIsPhysicalX ? _flexBox.ClientLeft : _flexBox.ClientTop;
            double mainPhysicalMax = _mainAxisIsPhysicalX ? _flexBox.ClientRight : _flexBox.ClientBottom;
            double crossPhysicalMin = _mainAxisIsPhysicalX ? _flexBox.ClientTop : _flexBox.ClientLeft;
            double crossPhysicalMax = _mainAxisIsPhysicalX ? _flexBox.ClientBottom : _flexBox.ClientRight;

            foreach (var line in lines)
            {
                // A line sized against its own page's measure ends at that measure's edge.
                var lineMainPhysicalMax = _mainAxisIsPhysicalX && line.MainSize is { } lineMainSize
                    ? _flexBox.ClientLeft + lineMainSize
                    : mainPhysicalMax;

                foreach (var item in line.Items)
                {
                    // _effectiveMainStartIsAtMax (ComputeAxisMapping): true when the item nearest
                    // flow-start (MainOffset 0) sits at the axis's physical-max end - the same field
                    // ComputeMainOffsets' justify-content: left/right handling uses - so its position must
                    // be measured backward from mainPhysicalMax instead of forward from mainPhysicalMin.
                    double mainPos = _effectiveMainStartIsAtMax
                        ? lineMainPhysicalMax - item.MainOffset - item.FinalMainSize
                        : mainPhysicalMin + item.MainOffset;

                    // line.CrossOffset/item.CrossOffset are already logical distances from cross-start to
                    // the item's own near (cross-start-side) edge (DistributeCrossSpace's own wrap-reverse
                    // reflection happens in that logical scale). Location.X/Y always names the item's
                    // physical-min-corner edge, so when cross-start is at the axis's physical-max end
                    // (_crossStartIsAtMax), that near edge is the item's physical-*far* edge - subtracting
                    // the item's own cross size, the same way mainPos above subtracts FinalMainSize, is
                    // what recovers the min-corner coordinate Location.X/Y actually needs.
                    double itemCrossSize = _mainAxisIsPhysicalX ? item.Box.ActualBoxSizingHeight : item.Box.ActualBoxSizingWidth;
                    double crossPos = _crossStartIsAtMax
                        ? crossPhysicalMax - line.CrossOffset - item.CrossOffset - itemCrossSize
                        : crossPhysicalMin + line.CrossOffset + item.CrossOffset;

                    double targetX = _mainAxisIsPhysicalX ? mainPos : crossPos;
                    double targetY = _mainAxisIsPhysicalX ? crossPos : mainPos;

                    double dx = targetX - item.Box.Location.X;
                    double dy = targetY - item.Box.Location.Y;

                    if (Math.Abs(dx) > 0.01) item.Box.OffsetLeft(dx);
                    if (Math.Abs(dy) > 0.01) item.Box.OffsetTop(dy);
                }
            }
        }

        // ─── Phase 9b: fragmentation ──────────────────────────────────────────────

        /// <summary>
        /// Moves a flex line onto the next fragmentainer where it would otherwise be cut by the boundary,
        /// and honours the break values declared on its items.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>This is the pass this engine did not have.</b> Every earlier phase lays an item out at the
        /// container's content origin purely to <i>measure</i> it, and
        /// <see cref="AssignLocations"/> translates it into place afterwards — so a break decision taken
        /// during any of them names a position the item is about to be moved away from, which is why they
        /// run with breaking suppressed. Only here are the items where they will finally be, and only
        /// here can the question "does this fit in the fragmentainer?" be asked of the right coordinates.
        /// </para>
        /// <para>
        /// For <b>row/row-reverse</b>, a <b>flex line</b> is what moves, not an item. The line is the row
        /// of items laid out together; moving one of them alone would break the alignment the cross-axis
        /// phases just established, and <see href="https://www.w3.org/TR/css-break-3/#break-between">§3.1</see>'s
        /// break points there are between lines rather than between the items sharing one. In a
        /// single-line container that is every item at once, which is the right answer there too: they
        /// are aligned against each other.
        /// </para>
        /// <para>
        /// For <b>column/column-reverse</b>, the items <i>within</i> one line are the ones stacked in the
        /// block axis — real class-A break points genuinely exist between them (css-flexbox-1 §11) — while
        /// two side-by-side lines share no block-axis relationship at all. So each line is relocated by
        /// its own independent call to <see cref="LineRelocation.Relocate"/>, via
        /// <see cref="BuildColumnItemGroups"/>, rather than one call spanning the whole container: moving
        /// an item in one line must not displace another line beside it (issue #455). The container's own
        /// height grows by whichever line ended up displaced furthest, the same "max across lines" shape
        /// <see cref="DistributeCrossSpace"/>'s cross-axis sizing already uses, since the lines run in
        /// parallel rather than accumulating onto one another the way row-direction lines do.
        /// </para>
        /// <para>
        /// The line (or item) is <i>translated</i> rather than laid out again, which is the choice
        /// <see href="https://github.com/jhaygood86/PeachPDF/issues/332">#332</see> made the other way for
        /// block flow. It has to be: an item's position is not derived from its own layout but assigned by
        /// the engine, so re-flowing it at a new position would change the measurement the container's own
        /// size was computed from. The cost is the one #332 documents — an item whose text had already
        /// crossed the boundary carries the gap with it — and it is why an item that does not fit in a
        /// fragmentainer at all is left alone rather than moved forever.
        /// </para>
        /// </remarks>
        private void RelocateLinesAcrossFragmentainers(List<FlexLine> lines)
        {
            var container = _flexBox.HtmlContainer;

            // Only where breaking is actually live. Inside a table cell, or during another engine's
            // measurement, this container's own coordinates are provisional and belong to that engine's
            // grid - shifting a line against the *page* grid from here moves it out from under the row
            // that is placing it, which is the defect the monolithic mover had to be gated for too.
            // An inline-flex is excluded on the same grounds: it is an atomic inline, and where it sits
            // is the line it is on to decide.
            if (container is null || !container.HasRealPageGrid || lines.Count == 0
                || !container.IsFragmenting
                || _flexBox.DerivedStyle.ActualDisplay == Keywords.InlineFlex)
            {
                return;
            }

            var flowLines = new List<IReadOnlyList<CssBox>>(lines.Count);

            foreach (var line in lines)
            {
                if (line.Items.Count == 0) continue;

                flowLines.Add([.. line.Items.Select(item => item.Box)]);
            }

            if (flowLines.Count == 0) return;

            double shift;

            if (_mainAxisIsPhysicalX)
            {
                shift = LineRelocation.Relocate(container, BuildLineGroups(flowLines));
            }
            else
            {
                shift = double.MinValue;

                for (var lineIndex = 0; lineIndex < flowLines.Count; lineIndex++)
                {
                    var lineShift = LineRelocation.Relocate(
                        container, BuildColumnItemGroups(flowLines[lineIndex], isFirstLine: lineIndex == 0));

                    shift = Math.Max(shift, lineShift);
                }
            }

            // Less than before where the rest of a gap was dropped at the foot of a page: a height that is stated stays.
            if (shift > 0 || shift < 0 && LineRelocation.EndsWithItsLines(_flexBox))
            {
                _flexBox.ActualBottom += shift;
            }
        }

        /// <summary>
        /// Lays each line's items' content out for real, at the position it now finally holds, with
        /// breaking genuinely live — rather than translating an already-measured subtree the way every
        /// earlier phase does. Walks the container's lines forward from <paramref name="startLineIndex"/>,
        /// committing as many whole lines as fit the current fragmentainer before publishing this
        /// container's own <see cref="FlexBreakToken"/> naming the line (and that line's items) which
        /// stopped it.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Why this is safe only now.</b> Every phase before <see cref="RelocateLinesAcrossFragmentainers"/>
        /// measures an item at the container's content origin and is about to move it — a break decision
        /// taken there names a position the item is about to leave, which is why <see cref="PerformLayoutBlockified"/>
        /// runs those with the fragmentainer detached. By the time this runs, <see cref="AssignLocations"/>
        /// and the line relocation above have already put every item exactly where it will stay, so asking
        /// "does this content fit here?" finally asks the right coordinates — the same thing an ordinary
        /// page pass, or a table cell's own resumed content pass, already does.
        /// </para>
        /// <para>
        /// <b>Row-direction only.</b> A row line's items sit side by side sharing one block-axis range,
        /// which is exactly css-break-3 §2.1's "parallel flows" — the spec's own example of the concept is
        /// "the contents of each flex item in a flex layout row" — so this is the direct analogue of a
        /// table row's cells (<c>TableRowCursor</c>/<see cref="TableBreakToken"/>), and
        /// <see cref="FlexBreakToken"/> mirrors that shape for the same reason. A column-direction line's
        /// items are sequential rather than parallel — a different unit of work, committed instead by
        /// <c>FlexColumnBreakToken</c>'s own mechanism.
        /// </para>
        /// <para>
        /// <b>Why one pass can commit several lines.</b> A pass fills as much of the current fragmentainer
        /// as fits, not just one line — a line that fully finishes falls through to the next iteration of
        /// this same loop, exactly like the grid engine's own row loop
        /// (<c>CssLayoutEngineGrid.CommitItemContent</c>) and <c>TableRowCursor</c>'s per-row loop.
        /// </para>
        /// <para>
        /// <b>Why every item of a line commits regardless of an earlier item's own outcome.</b> A line's
        /// items are parallel flows (above), so each commits independently; one item stopping does not
        /// stop its line-mates from continuing (or finishing) on their own.
        /// </para>
        /// </remarks>
        /// <remarks>
        /// <b>Does not itself check <see cref="_isRow"/>.</b> A resumed pass never calls
        /// <see cref="ParseFlexDirection"/> (see <see cref="Layout"/>'s short-circuit remarks), so that
        /// field is never initialized on the fresh <see cref="CssLayoutEngineFlex"/> instance a resumed
        /// call runs on — reading it here would always evaluate false and silently no-op every resumed
        /// pass. The fresh call site gates on it instead (only a row/row-reverse container ever publishes
        /// a <see cref="FlexBreakToken"/> to resume in the first place), which is enough: by the time this
        /// runs, either the caller already confirmed row-direction, or it is resuming a token that could
        /// only have been published by that same confirmed path.
        /// </remarks>
        private async ValueTask CommitLineContent(
            Canvas g,
            IReadOnlyList<IReadOnlyList<CssBox>> lines,
            int startLineIndex,
            IReadOnlyList<UnfinishedFlexItem>? seedUnfinished,
            IReadOnlyList<CssBox>? seedFinished,
            PaintPoint placementOrigin,
            IReadOnlyList<double>? lineMeasures = null,
            List<double>? bottoms = null,
            bool refitLine = false)
        {
            var measures = lineMeasures?.ToList();

            var container = _flexBox.HtmlContainer;

            // The same liveness gate RelocateLinesAcrossFragmentainers uses, for the same reason: outside
            // it this container's own coordinates are provisional, belonging to whatever is measuring it.
            if (container is null || !container.HasRealPageGrid || !container.IsFragmenting
                || _flexBox.DerivedStyle.ActualDisplay == Keywords.InlineFlex)
            {
                return;
            }

            var inColumns = RowsOverColumns.In(_flexBox, lines);
            if (seedUnfinished is null) inColumns?.Measure();

            for (var lineIndex = startLineIndex; lineIndex < lines.Count; lineIndex++)
            {
                var isResumedLine = lineIndex == startLineIndex && seedUnfinished is { Count: > 0 };

                if (!isResumedLine && inColumns is not null && !(seedUnfinished is not null && lineIndex == startLineIndex) && inColumns.WaitsForTheNextColumn(lineIndex))
                {
                    inColumns.EndWithTheColumn([]);
                    _flexBox.SetPendingBreakToken(new FlexBreakToken(_flexBox, inColumns.SlotOfTheNextColumn, lineIndex, lines, [], [], placementOrigin, measures, bottoms?.ToList()));
                    return;
                }

                if (!isResumedLine && LineRelocation.PageOfItsOwn(container, lines[lineIndex]) is { } page)
                {
                    _flexBox.SetPendingBreakToken(new FlexBreakToken(_flexBox, page, lineIndex, lines, [], [], placementOrigin, measures, bottoms?.ToList()));
                    return;
                }

                // A line that has not started is still free to be sized for the page it now lands on: an
                // earlier line that grew, or a definite-height container that spread its lines, can have put
                // it on a page of another measure than the one it was sized against.
                if (!isResumedLine && measures is not null && bottoms is not null)
                    await ReflowLineForItsPage(g, lines, lineIndex, measures, bottoms);

                var pending = isResumedLine
                    ? seedUnfinished!.Select(u => (Box: u.Item, Resume: (BreakToken?)u.Token)).ToList()
                    : [.. lines[lineIndex].Select(box => (Box: box, Resume: (BreakToken?)null))];

                var finished = isResumedLine && seedFinished is not null
                    ? new List<CssBox>(seedFinished)
                    : [];
                var unfinished = new List<UnfinishedFlexItem>();

                var filling = container.CurrentFragmentainer!;
                var from = isResumedLine ? filling.SlotIndex : LineRelocation.StepToTheLine(container, lines[lineIndex]);
                var reached = from;

                foreach (var (box, itemResume) in pending)
                {
                    filling.StepBackTo(from);
                    await ItemContentCommit.CommitLayout(g, box, itemResume);

                    reached = Math.Max(reached, filling.SlotIndex);
                    if (box.PendingBreakToken is { } token)
                        unfinished.Add(new UnfinishedFlexItem(box, token));
                    else
                        finished.Add(box);
                }

                filling.StepOverTo(reached);

                var lineRefit = isResumedLine && refitLine;

                if (unfinished.Count > 0)
                {
                    if (isResumedLine) inColumns?.GoOn(lineIndex, seedFinished ?? [], StretchesToItsLine);
                    inColumns?.EndWithTheColumn(finished);

                    var resumeSlot = unfinished.Max(u => u.Token.ResumeSlotIndex);
                    _flexBox.SetPendingBreakToken(new FlexBreakToken(
                        _flexBox, resumeSlot, lineIndex, lines, unfinished, finished, placementOrigin,
                        measures, bottoms?.ToList(), lineRefit));
                    return;
                }

                // A line whose items were re-fitted to another page's measure has finished, and how tall it
                // turned out to be depends on the measures its content flowed through - which the height
                // every earlier phase gave it could not know.
                if (inColumns is not null)
                {
                    if (seedUnfinished is not null) inColumns.End(lineIndex, isResumedLine ? seedFinished ?? [] : [], StretchesToItsLine);
                }
                else if (lineRefit && bottoms is not null)
                    GrowRefitLine(lines, lineIndex, bottoms);
                else if (isResumedLine || lines[lineIndex].Any(ItemContentCommit.GrewOverAPage))
                    GrowCutLine(lines, lineIndex, bottoms ??= [.. lines.Select(boxes => boxes.Max(ItemContentCommit.BottomInItsContainer))]);
            }

            if (seedUnfinished is not null && inColumns?.Bottom() is { } bottom) _flexBox.ActualBottom = bottom;
        }

        /// <summary>
        /// Makes a finished line that was cut by a page boundary as tall as its content came to be with the room the boundary left unused
        /// (<see cref="ItemContentCommit.BottomWithBreaks"/>), and moves what is below it down by as much.
        /// </summary>
        private void GrowCutLine(IReadOnlyList<IReadOnlyList<CssBox>> lines, int lineIndex, List<double> bottoms)
        {
            var boxes = lines[lineIndex];
            var delta = boxes.Max(box => ItemContentCommit.BottomWithBreaks(box) + box.ActualMarginBottom)
                - boxes.Max(box => ItemContentCommit.BottomInItsContainer(box) + box.ActualMarginBottom);

            foreach (var box in boxes)
            {
                var grown = ItemContentCommit.BottomWithBreaks(box);
                ItemContentCommit.EndAt(box, StretchesToItsLine(box) ? Math.Max(grown, ItemContentCommit.BottomInItsContainer(box) + delta) : grown);
            }

            if (delta <= 0.01) return;

            bottoms[lineIndex] += delta;
            ShiftLinesBelow(lines, lineIndex, bottoms, delta);
        }

        /// <summary>
        /// Re-derives a finished, re-fitted line's bottom edge from what its items actually came to, and
        /// moves everything below it - the lines still to come, and the container's own bottom - by
        /// however far that differs from the height the line was given before its items were re-fitted.
        /// </summary>
        /// <remarks>
        /// Every item that stretches to its line's cross size follows the line, since the line's cross size
        /// is the tallest of its items' (CSS Flexbox 1 §9.4 step 7); an item that does not stretch keeps
        /// the height its own content or <c>height</c> gave it, and still counts towards the line's.
        /// </remarks>
        private void GrowRefitLine(IReadOnlyList<IReadOnlyList<CssBox>> lines, int lineIndex, List<double> bottoms)
        {
            var boxes = lines[lineIndex];
            var oldBottom = bottoms[lineIndex];
            var newBottom = boxes.Max(NaturalBottomOf);
            var delta = newBottom - oldBottom;

            if (Math.Abs(delta) <= 0.01) return;

            foreach (var box in boxes)
            {
                if (StretchesToItsLine(box)) box.ActualBottom = newBottom;
            }

            bottoms[lineIndex] = newBottom;

            ShiftLinesBelow(lines, lineIndex, bottoms, delta);
        }

        /// <summary>
        /// Moves every line below <paramref name="lineIndex"/> by <paramref name="delta"/> and lets the
        /// container's own bottom follow, then puts the lines below back through the fragmentation
        /// relocation the shift may have made a line need.
        /// </summary>
        /// <remarks>
        /// A container with a definite <c>height</c> keeps it: its lines were spread over that height by
        /// <c>align-content</c> and a line that grew does not grow the container.
        /// </remarks>
        private void ShiftLinesBelow(IReadOnlyList<IReadOnlyList<CssBox>> lines, int lineIndex, List<double> bottoms, double delta)
        {
            if (_flexBox.HtmlContainer is not { } container) return;

            // `lines` is in block-axis order; the groups' break-point sides are given in flow order.
            var flowLines = lines.ToList();
            if (_isWrapReverse) flowLines.Reverse();

            var moved = LineRelocation.MoveBelow(container, BuildLineGroups(flowLines), lineIndex, delta);

            for (var below = lineIndex + 1; below < lines.Count; below++)
                bottoms[below] = lines[below].Max(box => box.ActualBottom);

            if (!CssValueParser.IsValidLength(_flexBox.Height)) _flexBox.ActualBottom += moved;
        }

        /// <summary>
        /// Sizes the line at <paramref name="lineIndex"/> - which no pass has started - against the measure
        /// of the page it now lands on, when that is not the measure it was sized for.
        /// </summary>
        /// <remarks>
        /// <see href="https://www.w3.org/TR/css-flexbox-1/#pagination-algo">css-flexbox-1 §10.1</see> reruns
        /// flex layout with the next page's size for what has not been laid out yet. Nothing here is frozen,
        /// so its items may be measured for real; membership of the line is kept (re-collecting it would
        /// change the lines after it, which were sized already). The line stays where its top is, and what
        /// its new height moves - the lines below and the container's bottom - moves with it, through
        /// <see cref="ShiftLinesBelow"/>.
        /// </remarks>
        private async ValueTask ReflowLineForItsPage(
            Canvas g, IReadOnlyList<IReadOnlyList<CssBox>> lines, int lineIndex, List<double> measures, List<double> bottoms)
        {
            if (_flexBox.HtmlContainer is not { UseVariableInlineMeasure: true } container
                || _flexBox.DerivedStyle.ActualDisplay != Keywords.Flex
                || !_mainAxisIsPhysicalX
                || lineIndex >= measures.Count)
            {
                return;
            }

            var boxes = lines[lineIndex];
            var top = boxes.Min(box => box.Location.Y);
            var measure = await MeasureAt(g, container.PageTopOf(container.SlotStartingAt(top)));

            if (Math.Abs(measure - measures[lineIndex]) <= 0.01) return;

            var items = new List<FlexItem>(boxes.Count);
            foreach (var box in boxes)
                items.Add(await MeasureFlexItem(g, box, measure, mainSizeIndefinite: false));

            var line = new FlexLine(items) { MainSize = measure };
            await ResolveFlexibleLengths(g, line, measure);
            line.CrossSize = ComputeLineCrossSize(line);
            ComputeMainOffsets(line, measure, indefiniteMainSize: false);
            await ComputeCrossOffsets(g, line);

            foreach (var item in items)
            {
                var x = _effectiveMainStartIsAtMax
                    ? _flexBox.ClientLeft + measure - item.MainOffset - item.FinalMainSize
                    : _flexBox.ClientLeft + item.MainOffset;
                var crossSize = item.Box.ActualBoxSizingHeight;
                var y = _crossStartIsAtMax
                    ? top + line.CrossSize - item.CrossOffset - crossSize
                    : top + item.CrossOffset;

                var dx = x - item.Box.Location.X;
                var dy = y - item.Box.Location.Y;

                if (Math.Abs(dx) > 0.01) item.Box.OffsetLeft(dx);
                if (Math.Abs(dy) > 0.01) item.Box.OffsetTop(dy);
            }

            measures[lineIndex] = measure;

            var newBottom = top + line.CrossSize;
            var delta = newBottom - bottoms[lineIndex];
            bottoms[lineIndex] = newBottom;

            if (Math.Abs(delta) > 0.01) ShiftLinesBelow(lines, lineIndex, bottoms, delta);
        }

        /// <summary>
        /// Whether <paramref name="box"/> is stretched to its flex line's cross size: <c>stretch</c>
        /// alignment, an auto cross size, and no auto cross margin (CSS Flexbox 1 §9.4 step 11).
        /// </summary>
        private bool StretchesToItsLine(CssBox box)
        {
            var align = box.AlignSelf.Value == AlignItem.Auto ? _flexBox.AlignItems.Value : box.AlignSelf.Value;

            return align is AlignItem.Stretch or AlignItem.Normal
                && !HasAutoCrossMargin(box)
                && !CssValueParser.IsValidLength((_mainAxisIsPhysicalX
                    ? (box.ItemContentSizeEverPinned ? box.HeightBeforeItemPin : box.Height)
                    : box.Width) ?? string.Empty);
        }

        /// <summary>
        /// Where <paramref name="box"/>'s bottom edge would sit if nothing stretched it: an explicit
        /// <c>height</c> where the author gave one, otherwise the bottom of its own content.
        /// </summary>
        private static double NaturalBottomOf(CssBox box)
        {
            var authoredHeight = box.ItemContentSizeEverPinned ? box.HeightBeforeItemPin : box.Height;
            if (authoredHeight is not null && CssValueParser.IsValidLength(authoredHeight))
                return box.Location.Y + box.ActualBoxSizingHeight;

            var bottom = box.Location.Y + box.ActualBorderTopWidth + box.ActualPaddingTop;
            bottom = Math.Max(bottom, ContentBottomOf(box));

            return bottom + box.ActualPaddingBottom + box.ActualBorderBottomWidth;
        }

        private static double ContentBottomOf(CssBox box)
        {
            var bottom = double.MinValue;

            foreach (var word in box.Words)
                bottom = Math.Max(bottom, word.Rectangle.Bottom);

            // A line reaches further down than its letters where its height is larger than theirs.
            foreach (var line in box.LineBoxes)
                bottom = Math.Max(bottom, Math.Max(line.LineBottom, line.LineTop + (line.BaselineExtent?.Height ?? 0)));

            foreach (var child in box.Boxes)
            {
                if (child.IsOutOfFlow) continue;

                var childContent = ContentBottomOf(child);
                if (childContent == double.MinValue)
                {
                    // A childless box (an image, an empty block) is all frame.
                    if (child.Boxes.Count == 0 && child.Words.Count == 0)
                        childContent = child.ActualBottom;
                    else
                        continue;
                }
                else
                {
                    childContent += child.ActualPaddingBottom + child.ActualBorderBottomWidth;
                }

                bottom = Math.Max(bottom, childContent + child.ActualMarginBottom);
            }

            return bottom;
        }

        private List<double> BuildLineMeasures(List<FlexLine> lines, double mainSize)
        {
            var measures = lines
                .Where(line => line.Items.Count > 0)
                .Select(line => line.MainSize ?? mainSize)
                .ToList();

            if (_isWrapReverse) measures.Reverse();

            return measures;
        }

        /// <summary>
        /// The container's lines as an <see cref="ItemContentCommit"/> commit loop walks them: every
        /// non-empty line's item boxes, in <b>block-axis</b> (down-the-page) order.
        /// </summary>
        /// <remarks>
        /// Reuses the exact <c>_isWrapReverse ? flowLines.Count - 1 - index : index</c> transform
        /// <see cref="BuildLineGroups"/> already established, rather than re-deriving block-axis order —
        /// a second independent implementation of "compute block-axis order" is exactly the kind of drift
        /// issue #448 eliminated by splitting <see cref="LineGroup"/>'s flow/block-axis halves apart.
        /// </remarks>
        private List<IReadOnlyList<CssBox>> BuildLineOrder(List<FlexLine> lines)
        {
            var flowLines = lines
                .Where(line => line.Items.Count > 0)
                .Select(line => (IReadOnlyList<CssBox>)[.. line.Items.Select(item => item.Box)])
                .ToList();

            var ordered = new List<IReadOnlyList<CssBox>>(flowLines.Count);
            for (var index = 0; index < flowLines.Count; index++)
            {
                var flowIndex = _isWrapReverse ? flowLines.Count - 1 - index : index;
                ordered.Add(flowLines[flowIndex]);
            }

            return ordered;
        }

        /// <summary>
        /// Re-enters exactly the line an earlier pass's <see cref="FlexBreakToken"/> named as unfinished,
        /// at the position it already holds, and continues from where its items stopped — then, if that
        /// line now finishes on this pass, keeps walking forward through however many further lines fit
        /// the same fragmentainer, exactly like a fresh pass's own loop.
        /// </summary>
        /// <remarks>
        /// Nothing else about the container is touched: every phase that decides sizing, line membership
        /// and position already ran on an earlier pass and its results are sitting on the live box tree
        /// untouched (nothing between passes resets an item's <see cref="CssBox.Location"/> or
        /// its pinned content-box <c>Width</c>/<c>Height</c> — see <see cref="ItemContentCommit.CommitLayout"/>),
        /// which is what a resumed pass is allowed to rely on and a fresh one is not — except for the
        /// container's own position, which <see cref="CssBox.ResumeInTheNextFragmentainer"/> moves when a
        /// resumed pass lands in a new fragmentainer (a multicolumn column boundary, most concretely)
        /// without moving any item to match. <see cref="ItemContentCommit.RepositionForResume"/> reads how
        /// far the container moved since <see cref="FlexBreakToken.PlacementOrigin"/> was recorded and
        /// applies that same correction to every not-yet-committed item — see
        /// <c>CssLayoutEngineGrid.ResumeCommitPass</c>'s identical remarks for the full reasoning.
        /// </remarks>
        private async ValueTask ResumeCommitPass(Canvas g, FlexBreakToken resume)
        {
            var delta = ItemContentCommit.ResumeDelta(resume, resume.PlacementOrigin, _flexBox.Location);

            ItemContentCommit.RepositionForResume(resume.UnfinishedItems.Select(u => u.Item), delta);
            for (var lineIndex = resume.ResumeLineIndex + (resume.UnfinishedItems.Count > 0 ? 1 : 0); lineIndex < resume.Lines.Count; lineIndex++)
                ItemContentCommit.RepositionForResume(resume.Lines[lineIndex], delta);

            RowsOverColumns.In(_flexBox, resume.Lines)?.BeginWith(resume.ResumeLineIndex, [.. resume.UnfinishedItems.Select(u => u.Item)]);

            var lineMeasures = resume.LineMeasures;
            var refitLine = resume.RefitLine;

            if (lineMeasures is not null && resume.UnfinishedItems.Count > 0 && await RefitStartedLine(g, resume, lineMeasures) is { } measure)
            {
                var updated = lineMeasures.ToList();
                updated[resume.ResumeLineIndex] = measure;
                lineMeasures = updated;
                refitLine = true;
            }

            await CommitLineContent(
                g, resume.Lines, resume.ResumeLineIndex, resume.UnfinishedItems, resume.FinishedItems,
                _flexBox.Location, lineMeasures, LineBottomsNow(resume), refitLine);
        }

        /// <summary>
        /// Where the lines a token names end now. A pass that is laid out again from the same token, for the last lines of a paragraph, finds them, what is below them and the
        /// container already moved by the run before it.
        /// </summary>
        private static List<double>? LineBottomsNow(FlexBreakToken token) =>
            token.LineBottoms is null ? null : BottomsByToken.GetValue(token, static key => [.. ((FlexBreakToken)key).LineBottoms!]);

        private static readonly ConditionalWeakTable<BreakToken, List<double>> BottomsByToken = [];

        /// <summary>
        /// Re-fits the line a resumed pass is about to continue to the measure of the fragmentainer it
        /// continues in, when that differs from the measure the line was last sized against.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see href="https://www.w3.org/TR/css-break-3/#varying-size-boxes">css-break-3 §5.1</see>: each
        /// fragment "recalculates sizes and positions using its own fragmentainer's size", and
        /// <see href="https://www.w3.org/TR/css-flexbox-1/#pagination-algo">css-flexbox-1 §10.1</see>'s
        /// sample algorithm reruns flex layout "with the next page's size and all the contents (including
        /// those already laid out)". What is already laid out here is frozen in earlier fragmentainers, and
        /// no item may be measured again - <see cref="MeasureItem"/> would discard the rectangles those
        /// fragments were cut from - so the line's sizes are re-derived from CSS alone
        /// (<see cref="RederiveItem"/>, <see cref="DistributeFlex"/>, <see cref="ComputeMainOffsets"/>) and
        /// stated per fragmentainer instead: the frame each item had in every earlier slot is fixed before
        /// its live geometry moves (<see cref="HtmlContainerInt.RecordInlineFrame"/>), and the live
        /// geometry then becomes the frame it has here, which is what its remaining content wraps against.
        /// </para>
        /// <para>
        /// Items that have not finished have their height released again (the pin from
        /// <see cref="ItemContentCommit.CommitLayout"/> was the height the line had at its earlier measure);
        /// <see cref="GrowRefitLine"/> settles the line's height once it is finished.
        /// </para>
        /// </remarks>
        private async ValueTask<double?> RefitStartedLine(Canvas g, FlexBreakToken resume, IReadOnlyList<double> lineMeasures)
        {
            if (_flexBox.HtmlContainer is not { UseVariableInlineMeasure: true, HasRealPageGrid: true, IsFragmenting: true } container
                || _flexBox.DerivedStyle.ActualDisplay != Keywords.Flex
                || !_mainAxisIsPhysicalX
                || container.CurrentFragmentainer is not { } filling
                || resume.ResumeLineIndex >= lineMeasures.Count)
            {
                return null;
            }

            var top = filling.ResumeContentTop;
            var slot = container.SlotStartingAt(top);
            var measure = await MeasureAt(g, top);

            if (Math.Abs(measure - lineMeasures[resume.ResumeLineIndex]) <= 0.01) return null;

            var boxes = resume.Lines[resume.ResumeLineIndex];
            var unfinished = resume.UnfinishedItems.ToDictionary(u => u.Item, u => u.Token);

            foreach (var (box, x, width) in await RefitFrames(g, boxes, measure))
            {
                MoveFrame(container, box, slot, x, box.Location.Y, x + width);

                if (unfinished.TryGetValue(box, out var token))
                {
                    box.Width = FormatLayoutUnits(Math.Max(0, width - box.ActualBoxSizeIncludedWidth), box);
                    box.Height = box.HeightBeforeItemPin ?? Keywords.Auto;

                    await RefitContinuingDescendants(g, container, token, slot);
                }
            }

            return measure;
        }

        /// <summary>
        /// Where each item of a line would sit, along the main axis, if the line were sized against
        /// <paramref name="measure"/>: its border box's left edge and width, derived from CSS alone.
        /// </summary>
        private async ValueTask<List<(CssBox Box, double X, double Width)>> RefitFrames(
            Canvas g, IReadOnlyList<CssBox> boxes, double measure)
        {
            var items = new List<FlexItem>(boxes.Count);
            foreach (var box in boxes)
                items.Add(await RederiveItem(g, box, measure));

            var line = new FlexLine(items) { MainSize = measure };
            await ResolveAutoMinimums(g, line, measure);
            DistributeFlex(line, measure);
            ComputeMainOffsets(line, measure, indefiniteMainSize: false);

            return [.. items
                .Select(item => (
                    item.Box,
                    X: _effectiveMainStartIsAtMax
                        ? _flexBox.ClientLeft + measure - item.MainOffset - item.FinalMainSize
                        : _flexBox.ClientLeft + item.MainOffset,
                    Width: item.FinalMainSize))];
        }

        /// <summary>
        /// States the frame every item of a line has in each fragmentainer the line spans, when the
        /// fragmentainers do not all share one measure.
        /// </summary>
        /// <remarks>
        /// An item whose content has line boxes to break at is resumed by a pass of its own on every page
        /// it continues onto, and is re-fitted there (<see cref="RefitStartedLine"/>). An item that has none
        /// - a box of a fixed height, an image, an empty block - is drawn once from one position and merely
        /// cut by each fragmentainer's edge, so no pass ever visits it on the later pages; its frame there
        /// is stated from what the line would be, sized against that page's measure. Every spanned page is
        /// stated when any of them differs, because a page that happens to share the start measure would
        /// otherwise be read from live geometry that a re-fit on another page may have moved.
        /// </remarks>
        private async ValueTask StateSpannedLineFrames(Canvas g, List<FlexLine> lines, double mainSize)
        {
            if (_flexBox.HtmlContainer is not { UseVariableInlineMeasure: true, HasRealPageGrid: true, IsFragmenting: true } container
                || _flexBox.DerivedStyle.ActualDisplay != Keywords.Flex
                || !_mainAxisIsPhysicalX)
            {
                return;
            }

            foreach (var line in lines)
            {
                if (line.Items.Count == 0) continue;

                var boxes = line.Items.Select(item => item.Box).ToList();
                var startSlot = container.SlotStartingAt(boxes.Min(box => box.Location.Y));
                var endSlot = container.SlotEndingAt(boxes.Max(box => box.ActualBottom));
                if (endSlot <= startSlot) continue;

                var measures = new List<double>(endSlot - startSlot);
                for (var slot = startSlot + 1; slot <= endSlot; slot++)
                    measures.Add(await MeasureAt(g, container.PageTopOf(slot)));

                var lineMeasure = line.MainSize ?? mainSize;
                if (measures.All(measure => Math.Abs(measure - lineMeasure) <= 0.01)) continue;

                for (var slot = startSlot + 1; slot <= endSlot; slot++)
                {
                    var measure = measures[slot - startSlot - 1];

                    if (Math.Abs(measure - lineMeasure) <= 0.01)
                    {
                        foreach (var box in boxes)
                            container.RecordInlineFrame(box, slot, box.Bounds.X, box.Bounds.Width);

                        continue;
                    }

                    foreach (var (box, x, width) in await RefitFrames(g, boxes, measure))
                        container.RecordInlineFrame(box, slot, x, width);
                }
            }
        }

        /// <summary>
        /// Moves <paramref name="box"/>'s live frame to <paramref name="x"/>..<paramref name="right"/> for
        /// the fragmentainer <paramref name="slot"/> and the ones after it, keeping the frame it had in every
        /// earlier fragmentainer it was laid out in.
        /// </summary>
        private static void MoveFrame(HtmlContainerInt container, CssBox box, int slot, double x, double y, double right)
        {
            StateEarlierFrames(container, box, slot);

            box.Location = new PaintPoint(x, y);
            box.ActualRight = right;
        }

        /// <summary>
        /// States the frame <paramref name="box"/> has now for every earlier fragmentainer it was laid out
        /// in, ahead of its live geometry moving to describe <paramref name="slot"/> instead.
        /// </summary>
        /// <remarks>
        /// The fragment tree reads a box's live geometry wherever nothing was stated, so the frame the box
        /// had is stated for each earlier slot (<see cref="HtmlContainerInt.RecordInlineFrame"/>) before the
        /// live geometry that described it moves. Whatever an earlier pass had already stated for
        /// <paramref name="slot"/> is discarded, because this pass decides it again; frames stated for
        /// later slots stay - they were derived from the same CSS and hold for pages no pass will visit.
        /// </remarks>
        private static void StateEarlierFrames(HtmlContainerInt container, CssBox box, int slot)
        {
            var old = box.Bounds;

            for (var earlier = container.SlotStartingAt(box.Location.Y); earlier < slot; earlier++)
            {
                if (container.InlineFrameIn(box, earlier) is null)
                    container.RecordInlineFrame(box, earlier, old.X, old.Width);
            }

            container.ClearInlineFrame(box, slot);
        }

        /// <summary>
        /// Re-fits the boxes an item's unfinished content resumes into - the chain of blocks between the
        /// item and the content being continued - to the frame their containing block now has.
        /// </summary>
        /// <remarks>
        /// A continuing block is not sized again on the pass that resumes it (its line boxes re-wrap
        /// against its containing block's live edge, which is why moving the item is enough for the text),
        /// so its own <see cref="CssBox.ActualRight"/> would keep describing the earlier page's width and
        /// its background and border would be drawn there. Each is resolved again the way placement
        /// resolved it (<see cref="CssBox.RefitInlineFrame"/>), so an explicit, percentage or
        /// <c>max-width</c>-clamped width and an <c>rtl</c> block follow the page too. A nested flex
        /// container is re-fitted the same way and its own resumed pass re-fits its items; a table or grid
        /// decides its own width and is left to its engine.
        /// </remarks>
        private static async ValueTask RefitContinuingDescendants(
            Canvas g, HtmlContainerInt container, BreakToken itemToken, int slot)
        {
            var link = itemToken is BlockBreakToken block ? block.ChildToken : null;

            for (; link is not null; link = (link as BlockBreakToken)?.ChildToken)
            {
                var box = link.Box;

                if (box.IsOutOfFlow || box.IsInline || !ReferenceEquals(box.ParentBox, box.ContainingBlock))
                    continue;

                if (box.DerivedStyle.ActualDisplay is Keywords.Table or Keywords.TableCell
                    or Keywords.Grid or Keywords.InlineGrid or Keywords.InlineFlex)
                {
                    return;
                }

                StateEarlierFrames(container, box, slot);
                await box.RefitInlineFrame(g);

                // A nested flex container's items are its own to re-fit, on its own resumed pass.
                if (box.DerivedStyle.ActualDisplay == Keywords.Flex) return;
            }
        }

        /// <summary>
        /// A started item's sizes for a new measure, derived from CSS alone: its flex basis, and the
        /// margins its main axis resolves.
        /// </summary>
        /// <remarks>
        /// The counterpart of <see cref="MeasureItem"/>'s hypothetical main size that reads no layout
        /// result, because the item has already been laid out and must not be again. Its intrinsic
        /// widths come from <see cref="CssLayoutEngine.GetMinContentWidth"/>/<c>GetMaxContentWidth</c>, the
        /// same measurements <see cref="MeasureItem"/> takes for a block with block children, so an item
        /// sizes the same way on the page it started on and on a later one.
        /// </remarks>
        private async ValueTask<FlexItem> RederiveItem(Canvas g, CssBox box, double mainSize)
        {
            box.ResolveStretchSizes();
            var authoredWidth = box.ItemContentSizeEverPinned ? box.WidthBeforeItemPin : box.Width;
            var flexBasis = box.FlexBasis.Value;
            double hypothetical;

            if (flexBasis.Keyword is FlexBasisKeyword.Stretch)
            {
                hypothetical = Math.Max(0, mainSize
                    - (IsMainMarginBeforeAuto(box) ? 0 : MainMarginBefore(box))
                    - (IsMainMarginAfterAuto(box) ? 0 : MainMarginAfter(box)));
            }
            else if (flexBasis.IsValue)
            {
                hypothetical = CssValueParser.ParseLength(flexBasis.Value!.Value, mainSize, box) + MainBoxSizeIncluded(box);
            }
            else if (flexBasis.Keyword is not FlexBasisKeyword.Content && authoredWidth is not null && CssValueParser.IsValidLength(authoredWidth))
            {
                hypothetical = CssValueParser.ParseLength(authoredWidth!, mainSize, box) + MainBoxSizeIncluded(box);
            }
            else
            {
                hypothetical = await CssLayoutEngine.GetMaxContentWidth(g, box) + 0.01;
            }

            hypothetical = Math.Max(hypothetical, MainEdges(box));
            var item = new FlexItem(box, hypothetical, hypothetical)
            {
                MarginBeforeAuto = IsMainMarginBeforeAuto(box),
                MarginAfterAuto = IsMainMarginAfterAuto(box),
                MeasuredMainSize = mainSize
            };
            item.MarginBefore = item.MarginBeforeAuto ? 0 : MainMarginBefore(box);
            item.MarginAfter = item.MarginAfterAuto ? 0 : MainMarginAfter(box);

            return item;
        }

        // ─── Phase 9c (column-direction): sequential item commit ──────────────────

        /// <summary>
        /// The container's column-direction lines, each already in <b>block-axis</b> (top-to-bottom)
        /// order — reversed from source order for <c>column-reverse</c>.
        /// </summary>
        /// <remarks>
        /// Item <i>collection</i> (Phase 1) never reorders a line's items for <c>column-reverse</c> — only
        /// <see cref="AssignLocations"/>'s main-axis math reads <see cref="_isReverse"/>, the same way
        /// <see cref="BuildLineOrder"/>'s twin has to correct for <c>wrap-reverse</c> not reordering
        /// <paramref name="lines"/> itself. Reversing here, once, is what lets the sequential walk below
        /// (and its resumption) treat "next index" as "next down the page" unconditionally.
        /// </remarks>
        private List<IReadOnlyList<CssBox>> BuildColumnLines(List<FlexLine> lines) =>
            [.. lines
                .Where(line => line.Items.Count > 0)
                .Select(line =>
                {
                    var boxes = line.Items.Select(item => item.Box);
                    return (IReadOnlyList<CssBox>)(_isReverse ? boxes.Reverse().ToList() : [.. boxes]);
                })];

        /// <summary>
        /// Lays each column-direction line's items' content out for real, in block-axis order, with
        /// breaking genuinely live. Publishes this container's own <see cref="FlexColumnBreakToken"/> when
        /// one or more lines stopped mid-sequence.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Sequential, not parallel.</b> A column-direction line's items are a sequential flow along the
        /// block axis (each is its own potential break point, like ordinary block siblings), not
        /// row/row-reverse's "parallel flows" shape — see <see cref="FlexColumnBreakToken"/>'s own remarks.
        /// So unlike <see cref="CommitLineContent"/>, which commits every item of a line regardless of an
        /// earlier item's own outcome, this stops a line's own walk at the first item that does not finish
        /// — later items in that line have not been reached yet, exactly like <c>LayoutBlockChildren</c>'s
        /// child loop stops at the child that stopped it.
        /// </para>
        /// <para>
        /// <b>Every line commits in the same pass, in parallel with the others.</b> A <c>flex-wrap</c>
        /// column container's lines run side by side, sharing no block-axis range, so one line stalling
        /// does not stop a different line's own sequence from continuing or finishing — mirroring how one
        /// row-direction item stalling does not stop a line-mate beside it.
        /// </para>
        /// <para>
        /// <b>Content fragmentation only.</b> A forced <c>break-before</c>/<c>break-after</c>/
        /// <c>break-inside: avoid</c> between two items in a line (issue #455) is decided earlier, by
        /// <see cref="RelocateLinesAcrossFragmentainers"/>'s column branch — one item is attempted
        /// unconditionally here only because it already sits on the page its own break value put it on by
        /// the time this runs; a line's walk stops only where an item's own content genuinely does not
        /// fit. See <see cref="FlexColumnBreakToken"/>'s own remarks.
        /// </para>
        /// </remarks>
        private async ValueTask CommitColumnContent(
            Canvas g,
            IReadOnlyList<IReadOnlyList<CssBox>> lines,
            IReadOnlyList<ColumnLineCursor>? seedCursors,
            IReadOnlyList<int>? seedFinishedLines,
            PaintPoint placementOrigin)
        {
            var container = _flexBox.HtmlContainer;

            // The same liveness gate RelocateLinesAcrossFragmentainers uses, for the same reason: outside
            // it this container's own coordinates are provisional, belonging to whatever is measuring it.
            if (container is null || !container.HasRealPageGrid || !container.IsFragmenting
                || _flexBox.DerivedStyle.ActualDisplay == Keywords.InlineFlex)
            {
                return;
            }

            var finishedLines = seedFinishedLines is not null ? new List<int>(seedFinishedLines) : [];
            var unfinishedLines = new List<ColumnLineCursor>();

            // The lines stand beside each other: each begins on the page that is being filled, and the pass has got as far as the furthest of them.
            var filling = container.CurrentFragmentainer!;
            var from = filling.SlotIndex;
            var reached = from;

            for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                if (finishedLines.Contains(lineIndex)) continue;

                filling.StepBackTo(from);

                var items = lines[lineIndex];
                var seed = seedCursors?.FirstOrDefault(c => c.LineIndex == lineIndex);
                var startItemIndex = seed?.ResumeItemIndex ?? 0;

                ColumnLineCursor? stillUnfinished = null;
                var inColumns = RowsOverColumns.In(_flexBox, [.. items.Select(item => new[] { item })], lineIndex);
                if (seedCursors is null) inColumns?.Measure();

                for (var itemIndex = startItemIndex; itemIndex < items.Count; itemIndex++)
                {
                    var box = items[itemIndex];
                    var itemResume = itemIndex == startItemIndex ? seed?.ItemToken : null;

                    if (itemResume is null && LineRelocation.PageOfItsOwn(container, [box]) is { } page)
                    {
                        stillUnfinished = new ColumnLineCursor(lineIndex, itemIndex, null, page);
                        break;
                    }

                    if (inColumns is not null && (seed is null || itemIndex > startItemIndex) && inColumns.WaitsForTheNextColumn(itemIndex))
                    {
                        stillUnfinished = new ColumnLineCursor(lineIndex, itemIndex, null, inColumns.SlotOfTheNextColumn);
                        break;
                    }

                    // One that begins on a later page is laid out from there: from the page before, its first content broke to that page and lost its margin.
                    if (itemResume is null && inColumns is null) LineRelocation.StepToTheLine(container, [box]);

                    await ItemContentCommit.CommitLayout(g, box, itemResume);
                    reached = Math.Max(reached, filling.SlotIndex);

                    if (box.PendingBreakToken is { } token)
                    {
                        stillUnfinished = new ColumnLineCursor(lineIndex, itemIndex, token);
                        break;
                    }

                    if (inColumns is not null)
                    {
                        if (seed is not null) inColumns.End(itemIndex, [], static _ => false);
                    }
                    else if (itemResume is not null || ItemContentCommit.GrewOverAPage(box)) GrowCutItem(lines, lineIndex, itemIndex);
                }

                if (stillUnfinished is null && seed is not null && inColumns?.Bottom() is { } bottom) _flexBox.ActualBottom = Math.Max(_flexBox.ActualBottom, bottom);

                if (stillUnfinished is not null) inColumns?.EndWithTheColumn([]);

                if (stillUnfinished is not null)
                    unfinishedLines.Add(stillUnfinished);
                else
                    finishedLines.Add(lineIndex);
            }

            filling.StepOverTo(reached);

            if (unfinishedLines.Count > 0)
            {
                var resumeSlot = unfinishedLines.Max(c => c.ResumeSlotIndex);
                _flexBox.SetPendingBreakToken(new FlexColumnBreakToken(
                    _flexBox, resumeSlot, lines, unfinishedLines, finishedLines, placementOrigin));
            }
        }

        /// <summary>
        /// The column's counterpart of <see cref="GrowCutLine"/>: a finished item that was cut by a page boundary takes the room the boundary left unused,
        /// and the items below it in its line move down by as much. The container ends below the longest line.
        /// </summary>
        private void GrowCutItem(IReadOnlyList<IReadOnlyList<CssBox>> lines, int lineIndex, int itemIndex)
        {
            var items = lines[lineIndex];
            var item = items[itemIndex];
            var bottom = ItemContentCommit.BottomInItsContainer(item);
            var delta = ItemContentCommit.BottomWithBreaks(item) - bottom;
            if (delta <= 0.01) return;

            var end = LowestEdgeOf(lines);
            ItemContentCommit.EndAt(item, bottom + delta);

            // The items of a line are listed in block-axis order; the groups' break-point sides are given in flow order.
            IReadOnlyList<CssBox> flowItems = _isReverse ? [.. items.Reverse()] : items;
            LineRelocation.MoveBelow(_flexBox.HtmlContainer!, BuildColumnItemGroups(flowItems, isFirstLine: false), itemIndex, delta);

            if (!CssValueParser.IsValidLength(_flexBox.Height)) _flexBox.ActualBottom += LowestEdgeOf(lines) - end;
        }

        private static double LowestEdgeOf(IReadOnlyList<IReadOnlyList<CssBox>> lines) =>
            lines.SelectMany(line => line).Max(box => ItemContentCommit.BottomInItsContainer(box) + box.ActualMarginBottom);

        /// <summary>
        /// Re-enters exactly the lines an earlier pass's <see cref="FlexColumnBreakToken"/> named as
        /// unfinished, each at the item it stopped at, and continues every one of them (in parallel, like
        /// a fresh pass) through however many further items — and, once a line finishes, however many
        /// further lines — fit the same fragmentainer.
        /// </summary>
        /// <remarks>
        /// See <see cref="ResumeCommitPass"/>'s identical remarks for why every not-yet-committed item
        /// needs repositioning by the same delta the container itself moved by since
        /// <see cref="FlexColumnBreakToken.PlacementOrigin"/> was recorded: here that is the stopping item
        /// of each unfinished line, plus every item after it in that same line — the ones the sequential
        /// walk has not reached yet either.
        /// </remarks>
        private async ValueTask ResumeColumnCommitPass(Canvas g, FlexColumnBreakToken resume)
        {
            var delta = ItemContentCommit.ResumeDelta(resume, resume.PlacementOrigin, _flexBox.Location);

            foreach (var cursor in resume.UnfinishedLines)
            {
                var items = resume.Lines[cursor.LineIndex];
                ItemContentCommit.RepositionForResume(items.Skip(cursor.ResumeItemIndex), delta);
                RowsOverColumns.In(_flexBox, [.. items.Select(item => new[] { item })], cursor.LineIndex)?
                    .BeginWith(cursor.ResumeItemIndex, cursor.ItemToken is null ? [] : [items[cursor.ResumeItemIndex]]);
            }

            await CommitColumnContent(
                g, resume.Lines, resume.UnfinishedLines, resume.FinishedLineIndexes, _flexBox.Location);
        }

        /// <summary>
        /// A <c>row</c>/<c>row-reverse</c> container's lines as <see cref="LineGroup"/>s in
        /// <b>block-axis</b> order, each carrying the two sides of the break point immediately above it in
        /// <b>flow</b> order.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Neither order is the order <paramref name="flowLines"/> is in. Flex lines are laid out in flow
        /// order, but where they sit is decided by the cross axis, and two ordinary declarations put that
        /// somewhere other than "one below the next".
        /// </para>
        /// <para>
        /// <b><c>flex-wrap: wrap-reverse</c></b> stacks the lines in the opposite cross-axis direction
        /// (<see cref="DistributeCrossSpace"/>), so the first line in flow is the <i>last</i> one down the
        /// page. The walk needs it the other way round — a displacement accumulates onto the lines
        /// <i>below</i> the one that moved, and a fragmentainer boundary leaves a particular line above
        /// it. The break point's two sides stay in flow order regardless, because that is how
        /// <see href="https://www.w3.org/TR/css-break-3/#break-between">§3.1</see> identifies one: the
        /// earlier sibling's <c>break-after</c> and the later one's <c>break-before</c> name the same
        /// point, which here is the boundary <i>above the earlier line</i>, so it is the earlier line
        /// that begins the new fragmentainer.
        /// </para>
        /// <para>
        /// A column direction is not handled here at all — its lines sit side by side sharing one
        /// block-axis range, so there is no line-to-line break point for this shape to build; see
        /// <see cref="BuildColumnItemGroups"/> for the break points a column-direction container actually
        /// has, between the items <i>within</i> one line.
        /// </para>
        /// </remarks>
        /// <param name="flowLines">the container's non-empty lines, in flow order</param>
        private List<LineGroup> BuildLineGroups(List<IReadOnlyList<CssBox>> flowLines)
        {
            var groups = new List<LineGroup>(flowLines.Count);

            // `index` is the position down the page; `flowIndex` is the position in the source. They are
            // the same list read in opposite directions under wrap-reverse, and the same list otherwise.
            for (var index = 0; index < flowLines.Count; index++)
            {
                var flowIndex = _isWrapReverse ? flowLines.Count - 1 - index : index;
                var boxes = flowLines[flowIndex];

                IReadOnlyList<CssBox>? earlier;
                IReadOnlyList<CssBox>? later;

                if (index == 0)
                {
                    // Nothing sits above the first line down the page but the container's own top edge,
                    // and the break point there is §3.1's before the container's first in-flow child —
                    // which is the break point before the *container*. So the first line **in flow**
                    // speaks for it however the lines are stacked: forcing it moves this line, and the
                    // accumulation carries the rest with it, which is the container starting a new page.
                    // Reading this group's own break-before instead would drop the declaration entirely
                    // under wrap-reverse, where the first line in flow is the last one down the page.
                    earlier = null;
                    later = flowLines[0];
                }
                else if (_isWrapReverse)
                {
                    earlier = boxes;
                    later = flowLines[flowIndex + 1];
                }
                else
                {
                    earlier = flowLines[flowIndex - 1];
                    later = boxes;
                }

                groups.Add(new LineGroup(boxes, earlier, later));
            }

            return groups;
        }

        /// <summary>
        /// One column-direction line's items as single-item <see cref="LineGroup"/>s in <b>block-axis</b>
        /// order, each carrying the two sides of the break point immediately above it in <b>flow</b>
        /// order — the item-to-item break points a column-direction line actually has (issue #455).
        /// </summary>
        /// <remarks>
        /// <para>
        /// A column-direction line's items are stacked along the block axis exactly the way
        /// <see cref="BuildLineGroups"/>'s lines are, so this is that method's shape one level down: each
        /// item is its own group, so a break value or <c>break-inside: avoid</c>/monolithic content on one
        /// item is scoped to that item (and whatever follows it in the same line's block-axis order)
        /// rather than the line's other items or any other line. <c>column-reverse</c> gets the exact
        /// <c>_isReverse</c> flow-vs-block-axis transform <see cref="BuildColumnLines"/> already
        /// established for the same reason <see cref="BuildLineGroups"/> reads <c>_isWrapReverse</c> for
        /// rows: block-axis order and flow order disagree, and only the latter identifies a break point.
        /// </para>
        /// <para>
        /// <b>Only <paramref name="isFirstLine"/>'s own first item speaks for the point above the whole
        /// container.</b> That boundary is §3.1's break point before the container's first in-flow child,
        /// and every other line starts at that same block-axis position with nothing genuinely before it
        /// in flow order — the same reasoning that already makes the break point *between* two side-by-side
        /// lines inert. So every other line's own leading item gets <c>Earlier = null, Later = null</c>:
        /// no break point at all, not "no forced value here".
        /// </para>
        /// <para>
        /// Each line is relocated by its own call to <see cref="LineRelocation.Relocate"/> rather than one
        /// call spanning the whole container — two side-by-side lines share no block-axis relationship, so
        /// moving an item in one must not displace the other. See
        /// <see cref="RelocateLinesAcrossFragmentainers"/>'s column branch.
        /// </para>
        /// </remarks>
        /// <param name="flowItems">the line's items, in flow (source) order</param>
        /// <param name="isFirstLine">
        /// whether this is the container's flow-first line — the one holding the item whose break-before
        /// governs the boundary above the container itself
        /// </param>
        private List<LineGroup> BuildColumnItemGroups(IReadOnlyList<CssBox> flowItems, bool isFirstLine)
        {
            var groups = new List<LineGroup>(flowItems.Count);

            for (var index = 0; index < flowItems.Count; index++)
            {
                var flowIndex = _isReverse ? flowItems.Count - 1 - index : index;
                var box = flowItems[flowIndex];

                IReadOnlyList<CssBox>? earlier;
                IReadOnlyList<CssBox>? later;

                if (index == 0)
                {
                    earlier = null;
                    later = isFirstLine ? [flowItems[0]] : null;
                }
                else if (_isReverse)
                {
                    earlier = [box];
                    later = [flowItems[flowIndex + 1]];
                }
                else
                {
                    earlier = [flowItems[flowIndex - 1]];
                    later = [box];
                }

                groups.Add(new LineGroup([box], earlier, later));
            }

            return groups;
        }

        // ─── Direction / wrap parsing ─────────────────────────────────────────────

        private void ParseFlexDirection()
        {
            switch (_flexBox.FlexDirection.Value)
            {
                case FlexDirection.RowReverse:
                    _isRow = true;  _isReverse = true;  break;
                case FlexDirection.Column:
                    _isRow = false; _isReverse = false; break;
                case FlexDirection.ColumnReverse:
                    _isRow = false; _isReverse = true;  break;
                default: // row
                    _isRow = true;  _isReverse = false; break;
            }
        }

        private void ParseFlexWrap()
        {
            switch (_flexBox.FlexWrap.Value)
            {
                case FlexWrap.Wrap:
                    _isWrap = true;  _isWrapReverse = false; break;
                case FlexWrap.WrapReverse:
                    _isWrap = true;  _isWrapReverse = true;  break;
                default: // nowrap
                    _isWrap = false; _isWrapReverse = false; break;
            }
        }

        // ─── Axis helpers ─────────────────────────────────────────────────────────

        // Picks whichever of a box's four physical Left/Right/Top/Bottom values sits at a given axis's
        // "before" side - the one shared 4-way physical-side-selection rule every before/after pair below
        // needs, parameterized over the value type so it serves both the double-valued Actual* margins and
        // the CssProperty-valued raw ones (IsMainMarginBeforeAuto's own keyword check). "After" is just the
        // same rule with the axis's own two pairs swapped, rather than a second, independently-maintained
        // copy - one bug fix here (e.g. future direction: rtl work, explicitly out of scope today) reaches
        // every caller instead of five near-identical siblings.
        private static T PhysicalBefore<T>(bool axisIsPhysicalX, bool beforeIsAtMax, T left, T right, T top, T bottom) =>
            axisIsPhysicalX
                ? (beforeIsAtMax ? right : left)
                : (beforeIsAtMax ? bottom : top);

        // "Before"/"after" here mean whichever physical side main-start/main-end from writing-mode alone
        // (_mainStartIsAtMax, NOT combined with _isReverse) actually land on - matching how this pair
        // ignored _isReverse even before this file understood writing-mode (row-reverse's "before" margin
        // was always ActualMarginLeft, never ActualMarginRight); see ComputeAxisMapping's own remarks.
        private T MainBefore<T>(T left, T right, T top, T bottom) =>
            PhysicalBefore(_mainAxisIsPhysicalX, _mainStartIsAtMax, left, right, top, bottom);

        private T MainAfter<T>(T left, T right, T top, T bottom) =>
            PhysicalBefore(_mainAxisIsPhysicalX, _mainStartIsAtMax, right, left, bottom, top);

        // Same rule, for the cross axis - which is physical X exactly when the main axis is NOT.
        private T CrossBefore<T>(T left, T right, T top, T bottom) =>
            PhysicalBefore(!_mainAxisIsPhysicalX, _crossStartIsAtMax, left, right, top, bottom);

        private T CrossAfter<T>(T left, T right, T top, T bottom) =>
            PhysicalBefore(!_mainAxisIsPhysicalX, _crossStartIsAtMax, right, left, bottom, top);

        private double MainMarginBefore(CssBox box) =>
            MainBefore(box.ActualMarginLeft, box.ActualMarginRight, box.ActualMarginTop, box.ActualMarginBottom);

        private double MainMarginAfter(CssBox box) =>
            MainAfter(box.ActualMarginLeft, box.ActualMarginRight, box.ActualMarginTop, box.ActualMarginBottom);

        private bool IsMainMarginBeforeAuto(CssBox box) =>
            MainBefore(box.MarginLeft, box.MarginRight, box.MarginTop, box.MarginBottom).Value.IsKeyword;

        private bool IsMainMarginAfterAuto(CssBox box) =>
            MainAfter(box.MarginLeft, box.MarginRight, box.MarginTop, box.MarginBottom).Value.IsKeyword;

        // ─── Cross-axis auto margins (CSS Flexbox 1 §8.1, §9.4 step 11) ──────────
        //
        // "Before"/"after" follow CrossBefore/CrossAfter: the physical side the cross axis starts on from
        // writing-mode alone, deliberately NOT swapped by wrap-reverse. An auto margin is a physical
        // (block-start/inline-start) margin, not a flex-start one, so `margin-top: auto` pushes an item to the
        // bottom of its row line under wrap-reverse exactly as it does without it.

        private bool IsCrossMarginBeforeAuto(CssBox box) =>
            CrossBefore(box.MarginLeft, box.MarginRight, box.MarginTop, box.MarginBottom).Value.IsKeyword;

        private bool IsCrossMarginAfterAuto(CssBox box) =>
            CrossAfter(box.MarginLeft, box.MarginRight, box.MarginTop, box.MarginBottom).Value.IsKeyword;

        private bool HasAutoCrossMargin(CssBox box) => IsCrossMarginBeforeAuto(box) || IsCrossMarginAfterAuto(box);

        // The cross-axis margins as the flex algorithm sees them: an auto margin is 0 until step 11 shares
        // out the line's free space (§9.4: "any auto margins are treated as zero" while sizing). This is NOT
        // what CssBox.ActualMarginLeft/Right return for an auto margin - block layout has already resolved
        // those against the containing block by now, so reading them here would size the line, and shrink the
        // item, as though the auto margin were a real, already-filled-in length.
        private double CrossMarginBefore(CssBox box) =>
            IsCrossMarginBeforeAuto(box)
                ? 0
                : CrossBefore(box.ActualMarginLeft, box.ActualMarginRight, box.ActualMarginTop, box.ActualMarginBottom);

        private double CrossMarginAfter(CssBox box) =>
            IsCrossMarginAfterAuto(box)
                ? 0
                : CrossAfter(box.ActualMarginLeft, box.ActualMarginRight, box.ActualMarginTop, box.ActualMarginBottom);

        // box.Width/Height must hold whatever CssBox.ActualBoxSizeIncludedWidth/Height's own box-sizing
        // contract expects: content-space for content-box (subtract the item's own main-axis padding/
        // border back out of the outer size), or the outer size directly for border-box
        // (ActualBoxSizeIncludedWidth/Height is already 0 there, so this is a no-op).
        private double MainBoxSizeIncluded(CssBox box) =>
            _mainAxisIsPhysicalX ? box.ActualBoxSizeIncludedWidth : box.ActualBoxSizeIncludedHeight;

        // Same contract as MainBoxSizeIncluded, but for the cross axis - which lands on the opposite
        // physical axis from whichever one _mainAxisIsPhysicalX names.
        private double CrossBoxSizeIncluded(CssBox box) =>
            _mainAxisIsPhysicalX ? box.ActualBoxSizeIncludedHeight : box.ActualBoxSizeIncludedWidth;

        // Clamps an outer main-axis size against the item's min/max constraints for the main axis
        // (min/max-width when main lands on physical X, min/max-height when it lands on physical Y). Per
        // spec, min wins over max on conflict. A percentage is no limit where the size of the container is not known (null), as it is none of the height of a block.
        private double ClampMainAxis(CssBox box, double outerSize, double? mainSize)
        {
            if (Limit(_mainAxisIsPhysicalX ? box.MaxWidth : box.MaxHeight) is { } most) outerSize = Math.Min(outerSize, most);
            if (Limit(_mainAxisIsPhysicalX ? box.MinWidth : box.MinHeight) is { } least) outerSize = Math.Max(outerSize, least);

            return outerSize;

            double? Limit(string stated) =>
                CssValueParser.IsValidLength(stated) && (mainSize is not null || !CssValueParser.DependsOnPercentage(stated))
                    ? CssValueParser.ParseLength(stated, mainSize ?? 0, box) + MainBoxSizeIncluded(box)
                    : null;
        }

        // ─── Gap helpers ──────────────────────────────────────────────────────────

        // column-gap = between items in a row direction (main axis gap for row flex)
        // row-gap    = between items in a column direction (main axis gap for column flex)
        private double ParseMainGap(double mainSize) =>
            ParseGap(_isRow ? _flexBox.FlexColumnGap : _flexBox.FlexRowGap, mainSize);

        private double ParseCrossGap(double mainSize) =>
            ParseGap(_isRow ? _flexBox.FlexRowGap : _flexBox.FlexColumnGap, mainSize);

        private double ParseGap(CssProperty<CssKeywordOrValue<NormalKeyword, LengthOrCalc>> gap, double contentBase) =>
            gap.Value is { IsValue: true, Value: { } length } ? CssValueParser.ParseLength(length, contentBase, _flexBox) : 0;

        // ─── Layout helpers ───────────────────────────────────────────────────────

        /// <summary>
        /// Runs PerformLayout on a flex item, temporarily blockifying it when its computed
        /// display is inline. CSS spec §9.2 requires flex items to be blockified, so that
        /// block-layout sizing (CreateLineBoxes, explicit width/height) works correctly.
        /// <c>DomParser.NormalizeFlexOrGridItem</c> already blockifies every element item in the
        /// cascade, so the branch below now fires only for a box the cascade never visits - an
        /// anonymous text run - and must stay for those. Every
        /// caller in this class uses this purely to measure/re-measure natural or constrained
        /// content size at a provisional position (<c>(_flexBox.ClientLeft, _flexBox.ClientTop)</c>
        /// - whatever <paramref name="box"/>'s <c>Location</c> currently holds), never as the
        /// item's real final placement (<see cref="AssignLocations"/> always translates it
        /// afterward). Suppresses the per-word page-break-avoidance check for the duration - see
        /// <see cref="HtmlContainerInt.SuppressWordPageBreaks"/> for why a page-break decision made
        /// against this provisional position must never be allowed to stick.
        /// </summary>
        private async ValueTask PerformLayoutBlockified(Canvas g, CssBox box)
        {
            CssProperty<DisplayMode>? savedDisplay = null;
            if (box.IsInline)
            {
                savedDisplay = box.Display;
                box.Display = CssProperty<DisplayMode>.FromValue(Keywords.Block, DisplayMode.Block);
            }

            var container = box.HtmlContainer;
            var previousSuppress = container?.SuppressWordPageBreaks ?? false;
            if (container is not null)
                container.SuppressWordPageBreaks = true;

            // A break token recorded here would name a position this item is about to be translated away
            // from, so this scope suppresses breaking as well as the legacy word relocation above. The two
            // used to be one flag, which meant breaking could never be enabled for a placed item without
            // also re-enabling the relocation - see FragmentainerContext.IsFragmenting.
            var measuresWithoutPages = container?.MeasuresWithoutPages ?? false;
            if (container is { HasRealPageGrid: true, IsFragmenting: true } && _flexBox.DerivedStyle.ActualDisplay != Keywords.InlineFlex) container.MeasuresWithoutPages = true;
            var fragmentainer = container?.DetachFragmentainer();

            try
            {
                await box.PerformLayout(g);
            }
            finally
            {
                container?.RestoreFragmentainer(fragmentainer);

                if (container is not null)
                {
                    container.SuppressWordPageBreaks = previousSuppress;
                    container.MeasuresWithoutPages = measuresWithoutPages;
                }
            }

            if (savedDisplay is not null)
                box.Display = savedDisplay;
        }

        // ─── Value helpers ────────────────────────────────────────────────────────

        private static int ParseOrder(CssBox box) =>
            int.TryParse(box.Order, out var o) ? o : 0;

        private static float ParseFloat(string val) =>
            float.TryParse(val, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 0f;

        // Format a resolved size back into a length string that ParseLength returns 1:1. The values
        // here are already in the box's own internal layout coordinate space, which CssValueParser's
        // absolute-length resolution now scales by PixelsPerPoint on the way back out (issue #814) -
        // so pre-divide by that same factor here before serializing as "pt" (the identity unit before
        // that scale-back-up), or a re-parsed flex size would land PixelsPerPoint times too large under
        // a non-default PixelsPerInch/ShrinkToFit/ScaleToPageSize. "pt" itself (rather than "px", which
        // resolves at the spec-correct 0.75pt) still matters for the PixelsPerPoint == 1 common case,
        // for the reason this comment always gave: it must round-trip as the identity unit.
        internal static string FormatLayoutUnits(double value, CssBox box) =>
            (value / (box.HtmlContainer?.RenderContext?.LayoutUnitsPerPoint ?? 1.0))
                .ToString("F4", System.Globalization.CultureInfo.InvariantCulture) + "pt";

        // ─── Data classes ─────────────────────────────────────────────────────────

        private sealed class FlexItem(CssBox box, double naturalMainSize, double flexBaseSize)
        {
            public CssBox  Box                 { get; } = box;
            public double  NaturalMainSize      { get; } = naturalMainSize;
            public double  FlexBaseSize { get; } = flexBaseSize;
            public double  FinalMainSize        { get; set; } = flexBaseSize;

            // The main size the box was last laid out at when something other than the measurement did it (ResizeItem), so a later
            // pass compares the size it resolves to against what the box really holds, not against what it was first measured at.
            public double? LaidOutMainSize      { get; set; }

            // The main size the box is laid out at now: where it was last resized to, else where it was measured.
            public double  CurrentMainSize      => LaidOutMainSize ?? NaturalMainSize;

            // The size min-width: auto stops the item shrinking below (CSS Flexbox 1 §4.5); 0 when it has none.
            public double  AutoMinMainSize      { get; set; }
            public double  MainOffset           { get; set; }
            public double  CrossOffset          { get; set; }

            // Resolved main-axis margins: 0 for an "auto" margin until Phase 7 distributes
            // free space into it (spec §8.1); otherwise the item's actual parsed margin.
            public bool    MarginBeforeAuto     { get; set; }
            public bool    MarginAfterAuto      { get; set; }
            public double  MarginBefore         { get; set; }
            public double  MarginAfter          { get; set; }

            // The main size this item was last measured against (its hypothetical size and cross size
            // depend on it), so a line collected against a different measure knows to measure it again.
            public double  MeasuredMainSize     { get; set; }
        }

        private sealed class FlexLine(List<FlexItem> items)
        {
            public List<FlexItem> Items       { get; } = items;
            public double         CrossSize   { get; set; }
            public double         CrossOffset { get; set; }

            // The main size this line was collected and resolved against, when that differs per line
            // (a wrapping row spanning pages of different widths); null means the container's own.
            public double?        MainSize    { get; set; }
        }
    }
}

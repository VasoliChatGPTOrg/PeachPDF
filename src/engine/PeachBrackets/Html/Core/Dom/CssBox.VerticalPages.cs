using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    internal partial class CssBox
    {
        /// <summary>
        /// Cuts a vertical flow that holds more lines than the page is wide, or a forced break, into one piece for each page.
        /// </summary>
        /// <remarks>
        /// The lines of a vertical flow run down the page and follow one another across it, so its pages are ranges of its block axis (physical X):
        /// what a column is to a vertical multi-column box (<see cref="TryLayoutVerticalColumnsAsync"/>), with the same break points
        /// (<see cref="VerticalColumnFlow"/>). The flow is laid out as one long strip and is cut here, when the box has its place and height; each piece then goes to
        /// a page of its own at the block-start edge of the box.
        /// </remarks>
        private async ValueTask ContinueVerticalFlowOnFollowingPagesAsync(Canvas g)
        {
            if (!GoesOnOverPages || HtmlContainer is not { } container) return;

            container.ClearCapturedInstances(this);

            var frame = WritingModeFrame.For(this);
            var room = IsRoot ? container.PageSize.Width : ParentBox!.ClientRight - ParentBox.ClientLeft;
            var edges = ActualRight - Location.X - (ClientRight - ClientLeft);
            var available = room - ActualMarginLeft - ActualMarginRight - edges;
            if (available <= 0) return;

            // A box with more than one page begins at the edge its block axis starts at, not where its size without the pages has it.
            var left = IsRoot ? Location.X : ParentBox!.ClientLeft + ActualMarginLeft;
            var toStart = IsRootOrBodyOfTheDocument ? 0 : frame.BlockStartIsRight ? left + available + edges - ActualRight : left - Location.X;
            if (toStart != 0) OffsetLeft(toStart);

            var (clientTop, clientLeft, clientRight) = (ClientTop, ClientLeft, ClientRight);
            var axis = new VerticalColumnFlow.BlockAxis(clientLeft, clientRight, frame.BlockStartIsRight);
            var root = ColumnsToCut is { } columns
                ? VerticalColumnFlow.BuildInColumns(this, axis, columns)
                : VerticalColumnFlow.Build(this, axis, FragmentationContext.Page);
            var (strips, _) = VerticalColumnFlow.PackAll(root, 1, available, balances: false);
            var slot = container.SlotStartingAt(Location.Y);
            var height = ClientBottom - clientTop;

            container.ForgetNotesBesideTheTextOf(this);
            VerticalFootnotePlan? notes = null;

            if (container.HasFootnotes && (strips.Count > 1 || IsRootOrBodyOfTheDocument || LeavesNoRoomBelow) && container.FootnoteCallsIn(this) is { Count: > 0 } calls)
            {
                notes = await container.PlanNotesBesideTheText(g, root, axis, calls, available, clientTop, height, slot);
                strips = notes.Strips;
            }

            if (strips.Count < 2 && notes is null && !root.HoldsRows)
            {
                if (toStart != 0) OffsetLeft(-toStart);
                return;
            }

            if (strips.Count < 2 && notes is null && !IsRootOrBodyOfTheDocument)
            {
                // All of it is on one page, where its columns stand beside each other now: it is as wide as they leave it, and stands where a box of that width does.
                if (toStart != 0) OffsetLeft(-toStart);
                CssLayoutEngine.ShrinkAutoWidthTo(this, frame, strips[0].Extent);
                (clientLeft, clientRight) = (ClientLeft, ClientRight);
                axis = new VerticalColumnFlow.BlockAxis(clientLeft, clientRight, frame.BlockStartIsRight);
                root = ColumnsToCut is { } cut ? VerticalColumnFlow.BuildInColumns(this, axis, cut) : VerticalColumnFlow.Build(this, axis, FragmentationContext.Page);
                (strips, _) = VerticalColumnFlow.PackAll(root, 1, available, balances: false);
                available = clientRight - clientLeft;
            }

            var holders = VerticalColumnFlow.HoldersOfColumns(root);
            var topsOfColumns = holders.ConvertAll(static holder => holder.Box.ClientTop);

            // Notes that go on behind the text have pages of their own.
            List<VerticalColumnFlow.Strip> pages = [.. strips];
            while (notes is not null && pages.Count < notes.Pages.Count) pages.Add(new VerticalColumnFlow.Strip(0, pages.Count, isSpan: false, 0));
            var bottom = ActualBottom;

            // On the following pages the lines begin as far below the top as the edges of the boxes around them keep them.
            var inset = Math.Min(clientTop - container.PageTopOf(slot), EdgesAbove());

            foreach (var strip in pages)
            {
                strip.Height = height;
                if (ReferenceEquals(strip, strips[0])) continue;

                slot++;

                if (strip.Opener is { } opener && !BreakValues.SlotIsOn(slot, opener.Side))
                {
                    container.SetBlankSlotReservation(opener.Box, slot);
                    slot++;
                }

                strip.Dy = container.PageTopOf(slot) + inset - clientTop;
            }

            if (ColumnsToCut is null) VerticalColumnFlow.Move(root, axis, strips);
            else VerticalColumnFlow.MoveToColumns(root.Kids[0], axis, strips);

            // The box is as wide as the page leaves it, and ends where its last piece does.
            if (frame.BlockStartIsRight)
            {
                var right = ActualRight;
                Location = Location with { X = right - available - edges };
                ActualRight = right;
            }
            else
            {
                ActualRight = Location.X + available + edges;
            }

            if (notes is not null) container.PlaceNotesBesideTheText(this, notes, axis, pages, available, clientTop);

            ActualBottom = bottom + pages[^1].Dy;

            if (ColumnsToCut is not null)
            {
                await FinishColumnsOnPages(g, root.Kids[0], [], clientTop);
                return;
            }

            var recorded = RecordStrips(root, axis, strips, clientTop);
            await LayoutOutOfFlowChildrenAgain(g);

            for (var i = 0; i < holders.Count; i++) await holders[i].Box.FinishColumnsOnPages(g, holders[i], recorded, topsOfColumns[i]);
        }

        /// <summary>
        /// Whether this box stands in a vertical flow: that one is cut into pages between its lines, along physical X, and nothing in it goes to another page for its place down the page.
        /// </summary>
        internal bool IsPartOfAVerticalFlow => ParentBox?.WritingMode.Value.IsVertical() == true;

        /// <summary>Whether this box is so nearly as tall as a page that its notes have no place at the foot of its page.</summary>
        private bool LeavesNoRoomBelow => ActualBottom - Location.Y > HtmlContainer!.PageSize.Height * 0.75;

        /// <summary>Whether this box begins a vertical flow in a horizontal page, which goes on over as many pages as it needs.</summary>
        private bool GoesOnOverPages => BeginsAFlowOfPages && (ColumnsToCut is not null || !EstablishesMultiColumnContext || HasOneColumn);

        private bool HasOneColumn => _rare?.VerticalColumnCount is 1;

        private bool BeginsAFlowOfPages =>
            WritingMode.Value.IsVertical() && !IsPartOfAVerticalFlow
            && HtmlContainer is { HasRealPageGrid: true, SuppressWordPageBreaks: false, CurrentFragmentainer: { HasOwnBand: false } }
            && IsInFlow && MonolithicContent.IsUnresumableOrthogonalFlow(this) && !MonolithicContent.IsMonolithic(this)
            && !CssValueParser.IsValidLength(Width);

        /// <summary>Whether the flow around this block goes on over pages and is cut between the lines and blocks of all the boxes from there to this one.</summary>
        private bool StandsInAFlowThatGoesOnOverPages
        {
            get
            {
                if (MonolithicContent.IsMonolithic(this)) return false;

                for (var (box, outer) = (this, ParentBox); outer is not null; (box, outer) = (outer, outer.ParentBox))
                {
                    if (!box.IsInFlow || !VerticalColumnFlow.IsBlockThatHoldsBlocks(box) || !outer.WritingMode.Value.IsVertical()) return false;
                    if (outer.EstablishesMultiColumnContext && !outer.HasOneColumn) return false;
                    if (outer.BeginsAFlowOfPages) return true;
                    if (MonolithicContent.IsMonolithic(outer)) return false;
                }

                return false;
            }
        }

        private double EdgesAbove()
        {
            var edges = 0d;
            for (var box = this; box is not null; box = box.ParentBox) edges += Math.Max(0, box.ActualMarginTop) + box.ActualBorderTopWidth + box.ActualPaddingTop;
            return edges;
        }
    }
}

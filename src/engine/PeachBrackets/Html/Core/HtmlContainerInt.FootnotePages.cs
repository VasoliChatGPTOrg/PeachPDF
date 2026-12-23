using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragmentation;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PeachBrackets.Html
{
    // The room a page keeps for its footnotes, decided page by page while the pages are being filled. A pass that has placed a call
    // is run again with room for its note, before the next page is begun. (Deciding it for the whole document at once and laying the
    // document out again does not settle: a call at the foot of a page makes room, moves to the next page, the room goes, and it
    // comes back, and each change moves everything behind it.)
    internal sealed partial class HtmlContainerInt
    {
        /// <summary>
        /// How often a page may keep room for one call's note and lose the call to the next page by it. A call that has left this many pages does not get
        /// room by moving (what it stands in is too tall beside the note, on every page), and its page keeps none for it, so that the document ends.
        /// </summary>
        private const int MaxFootnoteCallMoves = 2;

        /// <summary>
        /// How often the passes of one page may be run again for its notes. Every further run keeps more room, so that a page needs more than a few
        /// is not expected; the bound is there so that a page always ends.
        /// </summary>
        private const int MaxFootnoteReruns = 12;

        /// <summary>
        /// A call the layout in progress has placed: the page it is on and the top and bottom of its line. <see cref="LineBottom"/> is null in a column,
        /// where the lines above the call on the page are not the lines before it. <see cref="NotesInColumn"/> says that the note goes to the foot of the
        /// column and not of the page.
        /// </summary>
        private readonly record struct PlacedFootnoteCall(
            CssBoxFootnoteCall Call, int Slot, double LineTop, double? LineBottom, bool NotesInColumn = false);

        /// <summary>The height the note area of a page needs for its first call, its first two, and so on.</summary>
        private readonly record struct MeasuredFootnotes(CssBoxFootnoteCall[] Calls, int FirstNumber, double[] AreaHeights);

        /// <summary>The slots whose room this layout has decided. From then on the room of a slot only grows.</summary>
        private readonly HashSet<int> _footnoteSlotsDecided = [];

        /// <summary>The page each call was last seen on in this layout, and how often it has moved to a later one.</summary>
        private readonly Dictionary<CssBoxFootnoteCall, (int Slot, int Moves)> _footnoteCallMoves = [];

        /// <summary>How often passes were run again for each slot in this layout.</summary>
        private readonly Dictionary<int, int> _footnoteReruns = [];

        private readonly Dictionary<int, MeasuredFootnotes> _measuredFootnotes = [];

        /// <summary>The number each call and its marker show, as last applied.</summary>
        private readonly Dictionary<CssBoxFootnoteCall, int> _footnoteNumbers = [];

        /// <summary>The number of the last call of each page this layout has numbered.</summary>
        private readonly Dictionary<int, int> _lastFootnoteNumbers = [];

        /// <summary>How many calls, from the first of the document on, are on pages before <see cref="_footnotesSettledBefore"/>, so that a pass need not look at them.</summary>
        private int _footnotesSettled;

        private int _footnotesSettledBefore;

        /// <summary>How often a pass was run again to make room for footnotes, over the last layout. Diagnostic; asserted on by tests.</summary>
        internal int FootnotePassReruns { get; private set; }

        /// <summary>Forgets what the layout before decided. The room it kept stays as the first guess of this one.</summary>
        private void BeginFootnotePages()
        {
            _footnoteSlotsDecided.Clear();
            _footnoteCallMoves.Clear();
            _footnoteReruns.Clear();
            _measuredFootnotes.Clear();
            _lastFootnoteNumbers.Clear();
            _footnotesSettled = 0;
            _footnotesSettledBefore = 0;
            FootnotePassReruns = 0;
        }

        /// <summary>Lets go of everything that names a box of the document, with the document.</summary>
        private void ForgetFootnotePages()
        {
            BeginFootnotePages();
            _footnoteNumbers.Clear();
        }

        /// <summary>Drops the room an earlier layout kept on pages this layout has not decided about.</summary>
        private void EndFootnotePages()
        {
            foreach (var slot in new List<int>(FootnoteAreaHeightsBySlot.Keys))
            {
                if (!_footnoteSlotsDecided.Contains(slot)) FootnoteAreaHeightsBySlot.Remove(slot);
            }
        }

        /// <summary>
        /// Looks at the calls on the pages from <paramref name="passSlot"/> to <paramref name="lastSlot"/> that the pass which has just ended filled, and
        /// decides the room their notes need.
        /// </summary>
        /// <returns>true when a page has to keep another amount of room than the pass was run with, or a call shows another number</returns>
        /// <remarks>
        /// <para>
        /// The calls that fit are the first ones, up to the first whose line does not end above the notes of all calls up to and including it. The page then
        /// keeps so much room that this line is the first that has none, which is at least what the notes before it need.
        /// </para>
        /// <para>
        /// What the second run places is what the first placed above that line, so one further run is the rule. Where it is not (a line that takes others
        /// with it, a table row, a column), the room only grows, and a page that kept room for a note whose call has left keeps it: giving it back would bring
        /// the call back.
        /// </para>
        /// </remarks>
        private async ValueTask<bool> FootnotesNeedAnotherPass(Canvas g, int passSlot, int lastSlot)
        {
            var bySlot = CallsFrom(passSlot);

            foreach (var slot in new List<int>(_lastFootnoteNumbers.Keys))
            {
                if (slot >= passSlot) _lastFootnoteNumbers.Remove(slot);
            }

            // A page that no longer has a call gives up the room an earlier layout kept there.
            foreach (var slot in FootnoteAreaHeightsBySlot.Keys)
            {
                if (slot >= passSlot && slot <= lastSlot && !_footnoteSlotsDecided.Contains(slot)) bySlot.TryAdd(slot, []);
            }

            // The areas are laid out beside the flow: no page is being filled while they are.
            var live = DetachFragmentainer();

            try
            {
                foreach (var (slot, calls) in bySlot)
                {
                    if (!await RoomForFootnotesChanges(g, slot, calls)) continue;

                    var reruns = _footnoteReruns.GetValueOrDefault(slot) + 1;
                    _footnoteReruns[slot] = reruns;

                    if (reruns > MaxFootnoteReruns) continue;

                    FootnotePassReruns++;
                    return true;
                }
            }
            finally
            {
                RestoreFragmentainer(live);
            }

            return false;
        }

        /// <summary>The calls this layout has placed on <paramref name="passSlot"/> and after, page by page, each page's in document order.</summary>
        private SortedDictionary<int, List<PlacedFootnoteCall>> CallsFrom(int passSlot)
        {
            // An earlier page is filled again: calls that were behind it may not be any more.
            if (passSlot < _footnotesSettledBefore) _footnotesSettled = 0;
            _footnotesSettledBefore = passSlot;

            var bySlot = new SortedDictionary<int, List<PlacedFootnoteCall>>();
            var settled = true;

            for (var i = _footnotesSettled; i < FootnoteCalls.Count; i++)
            {
                var placed = PlacedCallOf(FootnoteCalls[i]);

                if (placed is { } onPage && onPage.Slot >= passSlot)
                {
                    if (!bySlot.TryGetValue(onPage.Slot, out var calls)) bySlot[onPage.Slot] = calls = [];
                    calls.Add(onPage);
                }

                settled &= placed is { } behind && behind.Slot < passSlot;
                if (settled) _footnotesSettled = i + 1;
            }

            return bySlot;
        }

        /// <summary>Decides the room for the notes of <paramref name="calls"/> on <paramref name="slot"/>, and whether that is something new.</summary>
        private async ValueTask<bool> RoomForFootnotesChanges(Canvas g, int slot, List<PlacedFootnoteCall> calls)
        {
            var inForce = FootnoteAreaHeightsBySlot.GetValueOrDefault(slot);
            var first = _footnoteSlotsDecided.Add(slot);
            var renumbered = NumberFootnotesOf(slot, calls);

            calls.RemoveAll(placed => placed.NotesInColumn);

            var needed = 0d;
            var room = 0d;

            if (calls.Count > 0)
            {
                var heights = await MeasureFootnotesOf(g, slot, calls);

                calls.RemoveAll(placed => MovesTo(slot, placed.Call) > MaxFootnoteCallMoves);

                if (calls.Count > 0)
                {
                    needed = heights[calls.Count - 1];
                    room = RoomThatKeepsCalls(slot, calls, heights);
                }
            }

            // Nothing that was placed runs into the notes, and this layout has decided this room before: what is blank above them stays blank.
            if (!first && needed <= inForce + 0.01) return renumbered;

            if (!first)
            {
                room = Math.Max(room, inForce);
                if (room <= inForce + 0.01) room = needed;
            }

            if (Math.Abs(room - inForce) <= 0.01) return renumbered;

            if (room > 0) FootnoteAreaHeightsBySlot[slot] = room;
            else FootnoteAreaHeightsBySlot.Remove(slot);

            return true;
        }

        /// <summary>The room at the foot of <paramref name="slot"/> that keeps the calls whose notes fit and moves the line of the first that does not.</summary>
        private double RoomThatKeepsCalls(int slot, List<PlacedFootnoteCall> calls, double[] heights)
        {
            var bottom = PageBottomOf(slot) - BottomFloatAreaHeightsBySlot.GetValueOrDefault(slot);

            for (var i = 0; i < calls.Count; i++)
            {
                if (calls[i].LineBottom is not { } lineBottom || lineBottom + heights[i] <= bottom + 0.01) continue;

                var before = i > 0 ? heights[i - 1] : 0;

                if (!GetsRoomByMoving(slot, calls[i], heights[i] - before)) break;

                // Past the tolerance with which a line still counts as inside the page.
                return Math.Max(before, bottom - lineBottom + 2 * PageBoundaryEpsilon);
            }

            return heights[calls.Count - 1];
        }

        /// <summary>Notes that <paramref name="call"/> is on <paramref name="slot"/> now, and returns how often it has moved to a later page.</summary>
        private int MovesTo(int slot, CssBoxFootnoteCall call)
        {
            var moves = _footnoteCallMoves.TryGetValue(call, out var before) ? before.Moves + (slot > before.Slot ? 1 : 0) : 0;
            _footnoteCallMoves[call] = (slot, moves);
            return moves;
        }

        /// <summary>
        /// Whether <paramref name="placed"/>'s line and its note, <paramref name="noteHeight"/> deep, fit on a page of their own. The first line of a page
        /// has nothing to gain from the next one.
        /// </summary>
        private bool GetsRoomByMoving(int slot, PlacedFootnoteCall placed, double noteHeight) =>
            placed.LineTop > PageTopOf(slot) + TopFloatAreaHeightsBySlot.GetValueOrDefault(slot) + 2 * PageBoundaryEpsilon
            && placed.LineBottom - placed.LineTop + noteHeight <= PageBandHeightOf(slot + 1)
            && _footnoteCallMoves.GetValueOrDefault(placed.Call).Moves < MaxFootnoteCallMoves;

        /// <summary>Numbers the calls of <paramref name="slot"/> in document order, continuing from the page before where the page resets nothing.</summary>
        /// <returns>true when a call shows another number than it was laid out with</returns>
        private bool NumberFootnotesOf(int slot, List<PlacedFootnoteCall> calls)
        {
            if (calls.Count == 0) return false;

            var number = ResolveFootnoteCounterResetForSlot(slot) ?? NumberBeforeFootnotesOf(slot);
            var step = ResolveFootnoteAreaRule(slot, FootnoteAreaWidthOf(slot)).Step;
            var renumbered = false;

            foreach (var placed in calls)
            {
                number += step;
                renumbered |= ApplyFootnoteNumber(placed.Call, number);
            }

            _lastFootnoteNumbers[slot] = number;
            return renumbered;
        }

        private int NumberBeforeFootnotesOf(int slot)
        {
            for (var before = slot - 1; before >= 0; before--)
            {
                if (_lastFootnoteNumbers.TryGetValue(before, out var last)) return last;
                if (ResolveFootnoteCounterResetForSlot(before) is { } reset) return reset;
            }

            return 0;
        }

        private double FootnoteAreaWidthOf(int slot) => PageContentRightOf(PageTopOf(slot)) - MarginLeft;

        private async ValueTask<double[]> MeasureFootnotesOf(Canvas g, int slot, List<PlacedFootnoteCall> calls)
        {
            // The calls that stay are usually the first of those measured for the run before.
            if (_measuredFootnotes.TryGetValue(slot, out var known) && known.FirstNumber == _footnoteNumbers.GetValueOrDefault(calls[0].Call)
                && StartsWith(known.Calls, calls))
            {
                return known.AreaHeights;
            }

            var width = FootnoteAreaWidthOf(slot);
            var rule = ResolveFootnoteAreaRule(slot, width);
            var area = new FootnoteAreaGroup(Column: null, MarginLeft, width, PageBottomOf(slot), PageBandHeightOf(slot));

            foreach (var placed in calls) area.Calls.Add(placed.Call);

            await StackFootnoteBodies(g, area, rule);

            var heights = new double[calls.Count];
            var content = 0d;

            for (var i = 0; i < heights.Length; i++)
            {
                content = Math.Max(content, area.Calls[i].Body.ActualBottom);
                heights[i] = rule.TotalHeight(content);
            }

            _measuredFootnotes[slot] = new MeasuredFootnotes([.. area.Calls], _footnoteNumbers.GetValueOrDefault(calls[0].Call), heights);
            return heights;

            static bool StartsWith(CssBoxFootnoteCall[] measured, List<PlacedFootnoteCall> calls)
            {
                if (calls.Count > measured.Length) return false;

                for (var i = 0; i < calls.Count; i++)
                {
                    if (!ReferenceEquals(measured[i], calls[i].Call)) return false;
                }

                return true;
            }
        }

        /// <summary>
        /// Where the layout in progress has placed <paramref name="call"/>, or null when it has not come to it yet (its place is that of the layout before,
        /// or of a run that was discarded).
        /// </summary>
        private PlacedFootnoteCall? PlacedCallOf(CssBoxFootnoteCall call)
        {
            if (call.Words.Count == 0 && call.RectangleCount == 0) return null;
            if (FootnotePolicyContainingBlockOf(call).AwaitsThisLayout) return null;

            CssLineBox? line = null;

            foreach (var word in call.Words)
            {
                if (word.AwaitsTheNextFragmentainer) return null;
                line ??= word.Line;
            }

            if (!IsInRenderedTree(call)) return null;

            var (top, left) = FootnoteAnchorOf(call);
            // A line at the very top of a page is on that page, although its top is a rounding error above it.
            var slot = SlotStartingAt(top);
            var inColumn = ColumnRecordAt(slot, top, left) is not null;

            if (line is null || inColumn)
            {
                return new PlacedFootnoteCall(
                    call, slot, top, LineBottom: null, inColumn && call.Body.FloatReference.Value == Css.FloatReference.Column);
            }

            var bottom = top;
            foreach (var word in line.Words) bottom = Math.Max(bottom, word.Bottom);

            return new PlacedFootnoteCall(call, slot, line.FlowTop ?? top, bottom);
        }

        /// <summary>
        /// The point that says which page, and which column, <paramref name="call"/> is on. A raised number stands above the line it is in, and in the first
        /// line of a page that is above the page: the line's own top counts then.
        /// </summary>
        private static (double Top, double Left) FootnoteAnchorOf(CssBoxFootnoteCall call)
        {
            var top = call.OwnGeometryTop();

            foreach (var word in call.Words)
            {
                if (word is { AwaitsTheNextFragmentainer: false, Line.FlowTop: { } flowTop }) return (Math.Max(top, flowTop), call.OwnGeometryLeft());
            }

            return (top, call.OwnGeometryLeft());
        }

        /// <summary>
        /// Where the boxes <paramref name="token"/> continues stand before the pass begins, and the few before each of them that may move with it (a heading
        /// kept with its paragraph).
        /// </summary>
        private static Dictionary<CssBox, double> TopsOfContinuedBoxes(BreakToken? token)
        {
            const int longestRunKeptTogether = 16;
            var tops = new Dictionary<CssBox, double>();

            // Not inside columns: there a box that goes on has the place of the column being filled, on every page another.
            for (var link = token as BlockBreakToken; link is { ChildToken: not null, Box.EstablishesMultiColumnContext: false }; link = link.ChildToken as BlockBreakToken)
            {
                for (var i = link.ResumeChildIndex; i >= 0 && i > link.ResumeChildIndex - longestRunKeptTogether; i--)
                {
                    tops[link.Box.Boxes[i]] = link.Box.Boxes[i].Location.Y;
                }
            }

            return tops;
        }

        /// <summary>
        /// The record to run the pass again with. A box it continued may not be on the page before any more: a paragraph that would leave a single line
        /// here is moved here whole. The pass then begins before that box, because the lines the record counts are no longer there.
        /// </summary>
        /// <param name="token">the record the pass was entered with</param>
        /// <param name="continued">the places from before the pass (<see cref="TopsOfContinuedBoxes"/>)</param>
        private static BreakToken? WithMovedBoxesFromTheirStart(BreakToken? token, Dictionary<CssBox, double> continued)
        {
            if (token is not BlockBreakToken { ChildToken: { } child } block) return token;

            var moved = -1;

            for (var i = block.ResumeChildIndex; i >= 0 && continued.TryGetValue(block.Box.Boxes[i], out var top); i--)
            {
                if (Math.Abs(block.Box.Boxes[i].Location.Y - top) <= 0.01) break;
                moved = i;
            }

            return moved < 0
                ? block with { ChildToken = WithMovedBoxesFromTheirStart(child, continued) }
                : new BlockBreakToken(
                    block.Box, block.ResumeSlotIndex, moved, ChildToken: null, IsBreakBefore: true, block.Box.Boxes[moved].Location.Y);
        }

        /// <summary>Puts everything the pass that has just ended placed back, so that it can be run again from <paramref name="token"/>.</summary>
        private void DiscardPass(int slot, ref BreakToken? token, Dictionary<CssBox, double> continued)
        {
            // A pass that resumes on the page the one before it ended on shares that page with it, and with it what is recorded there.
            var own = _passEntries.Count > 1 && _passEntries[^2].Slot >= slot ? slot + 1 : slot;

            token = WithMovedBoxesFromTheirStart(token, continued);

            _emitter?.ForgetRecordedFrom(own);
            ColumnFragmentainers.RemoveAll(record => record.Slot >= own);
            PassRewind.RollBackTo(token, Root!.Boxes, rearm: true);
            TruncatePassEntries(_passEntries.Count - 1);
        }
    }
}

using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragmentation;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;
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
        /// column and not of the page. <see cref="Line"/> is the line itself: a call that is numbered again gets new words, which are in none.
        /// </summary>
        private readonly record struct PlacedFootnoteCall(
            CssBoxFootnoteCall Call, int Slot, double LineTop, double? LineBottom, bool NotesInColumn = false, CssLineBox? Line = null);

        /// <summary>The notes of the calls of a page, as they were laid out to learn their heights.</summary>
        private readonly record struct MeasuredFootnotes(CssBoxFootnoteCall[] Calls, int FirstNumber, FootnoteStack Stack);

        /// <summary>The slots whose room this layout has decided. From then on the room of a slot only grows.</summary>
        private readonly HashSet<int> _footnoteSlotsDecided = [];

        /// <summary>The page each call was last seen on in this layout, and how often it has moved to a later one.</summary>
        private readonly Dictionary<CssBoxFootnoteCall, (int Slot, int Moves)> _footnoteCallMoves = [];

        /// <summary>How often passes were run again for each slot in this layout.</summary>
        private readonly Dictionary<int, int> _footnoteReruns = [];

        private readonly Dictionary<int, MeasuredFootnotes> _measuredFootnotes = [];

        /// <summary>The calls each decided page had when its room was decided.</summary>
        private readonly Dictionary<int, List<PlacedFootnoteCall>> _callsOfDecidedPages = [];

        /// <summary>The number each call and its marker show, as last applied.</summary>
        private readonly Dictionary<CssBoxFootnoteCall, int> _footnoteNumbers = [];

        /// <summary>The number of the last call of each page this layout has numbered.</summary>
        private readonly Dictionary<int, int> _lastFootnoteNumbers = [];

        /// <summary>The floats that go on over a page, with the pass that placed them: they are laid out whole, before the notes of their later pages are known.</summary>
        private readonly List<(CssBox Float, int Pass)> _floatsOverPages = [];

        /// <summary>Where the boxes each pass continues stood when it began, by the index of the pass (<see cref="TopsOfContinuedBoxes"/>).</summary>
        private readonly Dictionary<int, Dictionary<CssBox, double>> _topsOfContinuedBoxes = [];

        /// <summary>The first pass to run again for the notes of the page just looked at.</summary>
        private int _firstPassToRunAgain;

        /// <summary>How many calls, from the first of the document on, are on pages before <see cref="_footnotesSettledBefore"/>, so that a pass need not look at them.</summary>
        private int _footnotesSettled;

        private int _footnotesSettledBefore;

        /// <summary>How often a pass was run again to make room for footnotes, over the last layout. Diagnostic; asserted on by tests.</summary>
        internal int FootnotePassReruns { get; private set; }

        /// <summary>
        /// Forgets what the layout before decided, the room it kept included. What a page is filled with depends on the room it is filled with first, so a
        /// layout that began with the room of another ended elsewhere, and page numbers in the text never settled: each layout moved the pages again.
        /// </summary>
        private void BeginFootnotePages()
        {
            FootnoteAreaHeightsBySlot.Clear();
            _footnoteSlotsDecided.Clear();
            _footnoteCallMoves.Clear();
            _footnoteReruns.Clear();
            _measuredFootnotes.Clear();
            _callsOfDecidedPages.Clear();
            _lastFootnoteNumbers.Clear();
            _continuedFootnotes.Clear();
            _slotsLeftToFootnotes.Clear();
            _topsOfContinuedBoxes.Clear();
            _floatsOverPages.Clear();
            _verticalFootnotesBySlot.Clear();
            _flowsWithNotesBesideTheText.Clear();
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

        /// <summary>Gives the notes that are left pages behind the text, and drops the room of pages that a pass was filled again before.</summary>
        private void EndFootnotePages()
        {
            PlaceFootnotesBehindTheText();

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
        private async ValueTask<bool> FootnotesNeedAnotherPass(Canvas g, int passSlot, int lastSlot, BreakToken? next)
        {
            _boxLeftForTheNextPage = BoxBrokenBefore(next);
            _firstPassToRunAgain = CurrentPassIndex;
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

            ForgetFootnotesContinuedBehind(lastSlot + 1);

            // The areas are laid out beside the flow: no page is being filled while they are.
            var live = DetachFragmentainer();

            try
            {
                if (await PagesBeforeLostCalls(g, passSlot, bySlot))
                {
                    FootnotePassReruns++;
                    return true;
                }

                var last = Math.Max(lastSlot, bySlot.Keys.LastOrDefault(-1));

                for (var slot = passSlot; slot <= last; slot++)
                {
                    // Nothing goes on behind a page that has no notes.
                    var changes = bySlot.TryGetValue(slot, out var calls) || _continuedFootnotes.ContainsKey(slot)
                        ? await RoomForFootnotesChanges(g, slot, lastSlot, calls ?? [])
                        : ContinueFootnotesAt(slot + 1, []) && slot < lastSlot;

                    if (!changes) continue;

                    var reruns = _footnoteReruns.GetValueOrDefault(slot) + 1;
                    _footnoteReruns[slot] = reruns;

                    if (reruns > MaxFootnoteReruns) continue;

                    _firstPassToRunAgain = PassOfTheFloatsInTheNotesOf(slot);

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

        /// <summary>
        /// Settles the pages before <paramref name="passSlot"/> again that have lost a call to the pages of the pass which has just ended: the pass has
        /// taken a whole paragraph over, because too few of its lines were left for it. The note of such a call goes with it. The pages before keep their room.
        /// </summary>
        /// <returns>true when something else goes on at the foot of <paramref name="passSlot"/> than the pass was run with</returns>
        private async ValueTask<bool> PagesBeforeLostCalls(Canvas g, int passSlot, SortedDictionary<int, List<PlacedFootnoteCall>> bySlot)
        {
            var taken = bySlot.Values.SelectMany(calls => calls).Select(placed => placed.Call).ToHashSet();
            var slot = taken.Select(call => _footnoteCallMoves.TryGetValue(call, out var before) ? before.Slot : passSlot).DefaultIfEmpty(passSlot).Min();

            var changes = false;

            for (; slot < passSlot; slot++)
            {
                if (_callsOfDecidedPages.TryGetValue(slot, out var calls))
                {
                    if (calls.RemoveAll(placed => taken.Contains(placed.Call)) > 0 && calls.Count == 0) _lastFootnoteNumbers.Remove(slot);
                    NumberFootnotesOf(slot, calls);
                }

                var rule = ResolveFootnoteAreaRule(slot, FootnoteAreaWidthOf(slot));
                var continued = _continuedFootnotes.GetValueOrDefault(slot) ?? [];
                if (rule.Height is not null && continued.Count == 0) continue;

                var own = calls is { Count: > 0 } ? await MeasureFootnotesOf(g, slot, calls) : null;
                changes = ContinueFootnotesAt(slot + 1, ShareOfFootnotes(rule, continued, own, FootnoteAreaHeightsBySlot.GetValueOrDefault(slot)).Rest);
            }

            return changes;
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
        private async ValueTask<bool> RoomForFootnotesChanges(Canvas g, int slot, int lastSlot, List<PlacedFootnoteCall> calls)
        {
            var inForce = FootnoteAreaHeightsBySlot.GetValueOrDefault(slot);
            var first = _footnoteSlotsDecided.Add(slot);
            var renumbered = NumberFootnotesOf(slot, calls);

            calls.RemoveAll(placed => placed.NotesInColumn);
            _callsOfDecidedPages[slot] = [.. calls];

            var rule = ResolveFootnoteAreaRule(slot, FootnoteAreaWidthOf(slot));
            var continued = _continuedFootnotes.GetValueOrDefault(slot) ?? [];
            var needed = RoomForContinuedFootnotes(slot, rule, continued);
            var room = needed;
            var cut = continued.Count > 0;
            FootnoteStack? own = null;

            if (calls.Count > 0)
            {
                own = await MeasureFootnotesOf(g, slot, calls);

                // The notes stay behind one another on the page also where a call is not to move any more.
                calls.RemoveAll(placed => MovesTo(slot, placed.Call) > MaxFootnoteCallMoves);

                if (calls.Count > 0)
                {
                    (room, needed, var cutHere) = RoomThatKeepsCalls(slot, calls, own, continued, rule);
                    cut |= cutHere;
                }
            }

            // Nothing that was placed runs into the notes, and this layout has decided this room before: what is blank above them stays blank.
            if (!first && !(calls.Count == 0 && _slotsLeftToFootnotes.Contains(slot)))
            {
                if (needed <= inForce + 0.01)
                {
                    room = inForce;
                }
                else
                {
                    room = Math.Max(room, inForce);
                    if (room <= inForce + 0.01 && !cut) room = needed;
                }
            }

            var changes = Math.Abs(room - inForce) > 0.01;

            if (changes)
            {
                if (room > 0) FootnoteAreaHeightsBySlot[slot] = room;
                else FootnoteAreaHeightsBySlot.Remove(slot);
            }

            // An area of a declared height holds what lands on its page, however tall: only notes that go on there already are cut.
            var rest = rule.Height is not null && continued.Count == 0
                ? []
                : ShareOfFootnotes(rule, continued, own, room).Rest;
            var goesOn = ContinueFootnotesAt(slot + 1, rest);

            // A page of this pass behind this one was filled without knowing whether notes go on there.
            return renumbered || changes || goesOn && slot < lastSlot;
        }

        /// <summary>The room at the foot of <paramref name="slot"/> that keeps the calls whose notes fit and moves the line of the first that does not.</summary>
        /// <remarks>
        /// A line is not moved where that would leave much of the page blank, or where its note would not fit beside it on any page. The note is then cut,
        /// and goes on at the foot of the next page.
        /// </remarks>
        /// <returns>the room, how much all of the notes would need, and whether one of them is cut</returns>
        private (double Room, double Needed, bool Cut) RoomThatKeepsCalls(
            int slot, List<PlacedFootnoteCall> calls, FootnoteStack own, IReadOnlyList<FootnoteRest> continued, FootnoteAreaRule rule)
        {
            var before = FootnoteStack.HeightOf(continued, FootnoteBodySpacing) + (continued.Count > 0 ? FootnoteBodySpacing : 0);
            var heights = new double[calls.Count];
            for (var i = 0; i < heights.Length; i++) heights[i] = rule.TotalHeight(before + own.HeightOf(i + 1));

            var needed = heights[^1];
            var noRoomForText = PageBandHeightOf(slot) * MaxContinuedFootnoteShare;
            var bottom = PageBottomOf(slot) - BottomFloatAreaHeightsBySlot.GetValueOrDefault(slot);

            for (var i = 0; i < calls.Count; i++)
            {
                if (calls[i].LineBottom is not { } lineBottom || EndOfTextWith(slot, calls[i]) + heights[i] <= bottom + 0.01) continue;

                var roomBefore = i > 0 ? heights[i - 1] : RoomForContinuedFootnotes(slot, rule, continued);
                var fitsAfterMoving = GetsRoomByMoving(slot, calls[i], heights[i] - roomBefore);

                if (rule.Height is null)
                {
                    // What the page loses with the line: its other notes go with it.
                    var firstOfLine = i;
                    while (firstOfLine > 0 && calls[firstOfLine - 1].LineTop == calls[i].LineTop) firstOfLine--;
                    var blank = bottom - calls[i].LineTop - (firstOfLine > 0 ? heights[firstOfLine - 1] : RoomForContinuedFootnotes(slot, rule, continued));
                    var betterMoved = fitsAfterMoving && blank <= PageBandHeightOf(slot) * MaxBlankToKeepAFootnoteWhole;

                    if (!betterMoved && RoomForPartOfAFootnote(slot, calls[i], i, own, continued, rule, bottom, roomBefore) is { } part)
                        return (part, needed, true);
                }
                else if (!fitsAfterMoving)
                {
                    break;
                }

                // Past the tolerance with which a line still counts as inside the page.
                return (Math.Max(roomBefore, bottom - lineBottom + 2 * PageBoundaryEpsilon), needed, false);
            }

            // In columns, the lines above a call are not all before it: the notes take what leaves room for some.
            if (rule.Height is null && needed > noRoomForText && calls.Exists(placed => placed.LineBottom is null))
            {
                var share = ShareOfFootnotes(rule, continued, own, noRoomForText);
                return (share.Pieces.Count == 0 ? 0 : rule.TotalHeight(share.Height), needed, true);
            }

            return (needed, needed, false);
        }

        /// <summary>Notes that <paramref name="call"/> is on <paramref name="slot"/> now, and returns how often it has moved to a later page.</summary>
        private int MovesTo(int slot, CssBoxFootnoteCall call)
        {
            var moves = _footnoteCallMoves.TryGetValue(call, out var before) ? before.Moves + (slot > before.Slot ? 1 : 0) : 0;
            _footnoteCallMoves[call] = (slot, moves);
            return moves;
        }

        /// <summary>
        /// Whether <paramref name="placed"/>'s line can move to the next page. The first line of a page has nothing to gain from that.
        /// </summary>
        private bool CanMove(int slot, PlacedFootnoteCall placed) =>
            placed.LineTop > PageTopOf(slot) + TopFloatAreaHeightsBySlot.GetValueOrDefault(slot) + 2 * PageBoundaryEpsilon
            && _footnoteCallMoves.GetValueOrDefault(placed.Call).Moves < MaxFootnoteCallMoves;

        /// <summary>
        /// Whether <paramref name="placed"/>'s line can move and fits on a page of its own with its whole note, <paramref name="noteHeight"/> deep.
        /// </summary>
        private bool GetsRoomByMoving(int slot, PlacedFootnoteCall placed, double noteHeight) =>
            CanMove(slot, placed) && placed.LineBottom - placed.LineTop + noteHeight <= PageBandHeightOf(slot + 1);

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

        /// <summary>The notes of <paramref name="calls"/> under one another, as they are when nothing cuts them.</summary>
        private async ValueTask<FootnoteStack> MeasureFootnotesOf(Canvas g, int slot, List<PlacedFootnoteCall> calls)
        {
            // The calls that stay are usually the first of those measured for the run before.
            if (_measuredFootnotes.TryGetValue(slot, out var known) && known.FirstNumber == _footnoteNumbers.GetValueOrDefault(calls[0].Call)
                && StartsWith(known.Calls, calls))
            {
                return known.Stack.First(calls.Count);
            }

            var width = FootnoteAreaWidthOf(slot);
            var rule = ResolveFootnoteAreaRule(slot, width);
            var area = new FootnoteAreaGroup(Column: null, MarginLeft, width, PageBottomOf(slot), PageBandHeightOf(slot));

            foreach (var placed in calls) area.Calls.Add(placed.Call);

            await StackFootnoteBodies(g, area, rule);

            var stack = FootnoteStack.Of(area.Calls);

            _measuredFootnotes[slot] = new MeasuredFootnotes([.. area.Calls], _footnoteNumbers.GetValueOrDefault(calls[0].Call), stack);
            return stack;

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

        /// <summary>The box that the pass which has just ended leaves to the next one, whole, although it has laid it out: too few of its lines had room.</summary>
        private CssBox? _boxLeftForTheNextPage;

        private static CssBox? BoxBrokenBefore(BreakToken? token)
        {
            for (var link = token as BlockBreakToken; link is not null; link = link.ChildToken as BlockBreakToken)
            {
                if (link is { IsBreakBefore: true, ChildToken: null } && link.ResumeChildIndex < link.Box.Boxes.Count) return link.Box.Boxes[link.ResumeChildIndex];
            }

            return null;
        }

        private bool IsLeftForTheNextPage(CssBox box)
        {
            if (_boxLeftForTheNextPage is null) return false;

            for (CssBox? ancestor = box; ancestor is not null; ancestor = ancestor.ParentBox)
            {
                if (ReferenceEquals(ancestor, _boxLeftForTheNextPage)) return true;
            }

            return false;
        }

        /// <summary>
        /// Where the layout in progress has placed <paramref name="call"/>, or null when it has not come to it yet (its place is that of the layout before,
        /// or of a run that was discarded).
        /// </summary>
        private PlacedFootnoteCall? PlacedCallOf(CssBoxFootnoteCall call)
        {
            if (call.Words.Count == 0 && call.RectangleCount == 0 || HasItsNoteBesideTheText(call)) return null;
            if (FootnotePolicyContainingBlockOf(call).AwaitsThisLayout || IsLeftForTheNextPage(call)) return null;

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

            return new PlacedFootnoteCall(call, slot, line.FlowTop ?? top, bottom, Line: line);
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
            var tops = new Dictionary<CssBox, double>();
            CollectTopsOfContinuedBoxes(token, tops);
            return tops;
        }

        private static void CollectTopsOfContinuedBoxes(BreakToken? token, Dictionary<CssBox, double> tops)
        {
            const int longestRunKeptTogether = 16;

            // Not inside columns: there a box that goes on has the place of the column being filled, on every page another.
            while (token is BlockBreakToken { ChildToken: not null, Box.EstablishesMultiColumnContext: false } link)
            {
                for (var i = link.ResumeChildIndex; i >= 0 && i > link.ResumeChildIndex - longestRunKeptTogether; i--)
                {
                    tops[link.Box.Boxes[i]] = link.Box.Boxes[i].Location.Y;
                }

                token = link.ChildToken;
            }

            if (token is null or BlockBreakToken) return;

            foreach (var continuation in token.FanOutContinuations) CollectTopsOfContinuedBoxes(continuation, tops);
        }

        /// <summary>
        /// The record to run the pass again with. A box it continued may not be on the page before any more: a paragraph that would leave a single line
        /// here is moved here whole. The pass then begins before that box, because the lines the record counts are no longer there.
        /// </summary>
        /// <param name="token">the record the pass was entered with</param>
        /// <param name="continued">the places from before the pass (<see cref="TopsOfContinuedBoxes"/>)</param>
        /// <param name="isInACellOrItem">whether the box the record is of is in a table cell or an item of a row</param>
        private BreakToken? WithMovedBoxesFromTheirStart(BreakToken? token, Dictionary<CssBox, double> continued, bool isInACellOrItem = false)
        {
            switch (token)
            {
                case TableBreakToken table:
                    return table with { UnfinishedCells = [.. table.UnfinishedCells.Select(cell => cell with { Token = WithMovedBoxesFromTheirStart(cell.Token, continued, true)! })] };
                case FlexBreakToken flex:
                    return flex with { UnfinishedItems = [.. flex.UnfinishedItems.Select(item => item with { Token = WithMovedBoxesFromTheirStart(item.Token, continued, true)! })] };
                case GridBreakToken grid:
                    return grid with { UnfinishedItems = [.. grid.UnfinishedItems.Select(item => item with { Token = WithMovedBoxesFromTheirStart(item.Token, continued, true)! })] };
                case FlexColumnBreakToken column:
                    return column with { UnfinishedLines = [.. column.UnfinishedLines.Select(line => line with { ItemToken = WithMovedBoxesFromTheirStart(line.ItemToken, continued, true) })] };
            }

            if (token is not BlockBreakToken { ChildToken: { } child } block) return token;

            var moved = -1;

            for (var i = block.ResumeChildIndex; i >= 0 && continued.TryGetValue(block.Box.Boxes[i], out var top); i--)
            {
                if (Math.Abs(block.Box.Boxes[i].Location.Y - top) <= 0.01) break;
                // What a cell or an item holds also moves when it is aligned there, which leaves it on its page.
                if (isInACellOrItem && SlotStartingAt(block.Box.Boxes[i].Location.Y) <= SlotStartingAt(top)) break;

                moved = i;
            }

            return moved < 0
                ? block with { ChildToken = WithMovedBoxesFromTheirStart(child, continued, isInACellOrItem) }
                : new BlockBreakToken(
                    block.Box, block.ResumeSlotIndex, moved, ChildToken: null, IsBreakBefore: true, block.Box.Boxes[moved].Location.Y);
        }

        /// <summary>Notes that <paramref name="box"/>, a float just laid out whole by the pass that is running, reaches over the foot of a page.</summary>
        internal void RecordFloatOverPages(CssBox box)
        {
            if (!HasFootnotes || CurrentPassIndex < 0 || SlotEndingAt(box.ActualBottom) <= SlotStartingAt(box.Location.Y)) return;

            _floatsOverPages.RemoveAll(placed => placed.Float == box);
            _floatsOverPages.Add((box, CurrentPassIndex));
        }

        /// <summary>
        /// The pass to run again so that nothing is in the notes of <paramref name="slot"/>: the one that has just ended, or an earlier one that placed a float
        /// which reaches into them from a page before.
        /// </summary>
        private int PassOfTheFloatsInTheNotesOf(int slot)
        {
            var pass = CurrentPassIndex;
            var notes = PageBottomOf(slot) - TotalBandEndReservationFor(slot);

            foreach (var (box, placedIn) in _floatsOverPages)
            {
                if (placedIn < pass && box.Location.Y < PageTopOf(slot) && box.ActualBottom > notes) pass = placedIn;
            }

            return pass;
        }

        /// <summary>
        /// The first page nothing but the pass <paramref name="pass"/> and those after it recorded anything of: a pass that resumes on the page the one before it
        /// ended on shares that page with it, and with it what is recorded there.
        /// </summary>
        private int FirstPageOfItsOwn(int pass)
        {
            var slot = _passEntries[pass].Slot;
            return pass > 0 && _passEntries[pass - 1].Slot >= slot ? slot + 1 : slot;
        }

        /// <summary>
        /// Discards the repeated headers, columns and continued boxes the passes from <paramref name="pass"/> on recorded, because those passes are run again: they
        /// record their own, and those left of the discarded run would be drawn beside them.
        /// </summary>
        private void ForgetRecordedByPassesFrom(int pass)
        {
            var own = FirstPageOfItsOwn(pass);
            _emitter?.ForgetRecordedFrom(own, pass);
            ColumnFragmentainers.RemoveAll(record => record.Slot >= own);
        }

        /// <summary>Puts everything back that was placed by the passes from <see cref="_firstPassToRunAgain"/> on, so that they can be run again.</summary>
        private void DiscardPasses(ref int slot, ref BreakToken? token)
        {
            var first = _firstPassToRunAgain;
            (slot, token) = _passEntries[first];
            if (first < CurrentPassIndex) _emitter?.InvalidateFrom(slot, Root!);

            token = WithMovedBoxesFromTheirStart(token, _topsOfContinuedBoxes.GetValueOrDefault(first) ?? []);

            // Which pages a forced break leaves to notes is found again.
            _slotsLeftToFootnotes.RemoveWhere(left => left >= FirstPageOfItsOwn(first));
            ForgetRecordedByPassesFrom(first);
            PassRewind.RollBackTo(token, Root!.Boxes, rearm: true);
            TruncatePassEntries(first);
        }
    }
}

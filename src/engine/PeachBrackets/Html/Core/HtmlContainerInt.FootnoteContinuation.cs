using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragmentation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html
{
    // Notes that go on at the foot of the next page: those a page has no room for beside its text. Each begins on the page of its call wherever a line
    // of it fits there.
    internal sealed partial class HtmlContainerInt
    {
        /// <summary>
        /// How much of a page notes that go on from the page before may take where the page has text as well. More would leave room for no text, and a
        /// line that finds none is printed over the notes.
        /// </summary>
        private const double MaxContinuedFootnoteShare = 0.75;

        /// <summary>
        /// The part of a page that may stay blank so that a note is not cut. A line that would leave more behind stays, and its note goes on at the foot
        /// of the next page.
        /// </summary>
        private const double MaxBlankToKeepAFootnoteWhole = 0.125;

        /// <summary>The fewest lines of a note on the page of its call, and after it, for a cut to be better than moving the call to the next page.</summary>
        private const int FewestLinesOfACutFootnote = 2;

        /// <summary>What goes on at the foot of a page from the one before.</summary>
        private readonly Dictionary<int, IReadOnlyList<FootnoteRest>> _continuedFootnotes = [];

        /// <summary>The pages a forced break left to the notes that go on there. The text begins behind them.</summary>
        private readonly HashSet<int> _slotsLeftToFootnotes = [];

        /// <summary>Whether notes of an earlier page go on at the foot of <paramref name="slot"/>.</summary>
        internal bool FootnotesGoOnAt(int slot) => _continuedFootnotes.ContainsKey(slot);

        /// <summary>
        /// What of <paramref name="reservedEnd"/>, the room kept at the foot of the page of <paramref name="top"/>, content that starts there would miss on
        /// every page: not the room for the notes of this one, unless the content begins the page and keeps it that small itself.
        /// </summary>
        internal double ReservedOnEveryPage(double top, double reservedEnd)
        {
            if (CurrentFragmentainer is not { HasOwnBand: false }) return reservedEnd;

            var slot = SlotStartingAt(top);

            if (!FootnoteAreaHeightsBySlot.TryGetValue(slot, out var notes)) return reservedEnd;

            return KeepsThePageSmallItself(top) ? reservedEnd : Math.Max(0, reservedEnd - notes);
        }

        /// <summary>
        /// Whether what starts at <paramref name="top"/> begins a page whose notes are all called in it or behind it. The next page has no more room for it:
        /// its notes go there with it.
        /// </summary>
        internal bool KeepsThePageSmallItself(double top)
        {
            var slot = SlotStartingAt(top);

            return FootnoteAreaHeightsBySlot.ContainsKey(slot) && !FootnotesGoOnAt(slot)
                && top <= PageTopOf(slot) + TopFloatAreaHeightsBySlot.GetValueOrDefault(slot) + 2 * PageBoundaryEpsilon;
        }

        /// <summary>
        /// Whether a page from <paramref name="slot"/> to the one before the page being filled keeps room for notes. A box that fits on no page beside them
        /// stays where it was broken: laid out again on such a page, it would have to end the page there, and that page is already behind the pass.
        /// </summary>
        internal bool FootnotesTakeRoomBeforeThePassFrom(int slot)
        {
            for (; slot < CurrentFragmentainer?.SlotIndex; slot++)
            {
                if (FootnoteAreaHeightsBySlot.ContainsKey(slot)) return true;
            }

            return false;
        }

        /// <summary>
        /// Leaves <paramref name="slot"/> to the notes that go on there, because a chapter does not begin above those of the one before it, and finds
        /// what goes on behind it.
        /// </summary>
        internal void LeaveToFootnotes(int slot)
        {
            var rule = ResolveFootnoteAreaRule(slot, FootnoteAreaWidthOf(slot));
            var rest = _continuedFootnotes[slot];

            _slotsLeftToFootnotes.Add(slot);
            var room = FootnoteAreaHeightsBySlot[slot] = RoomForContinuedFootnotes(slot, rule, rest);
            ContinueFootnotesAt(slot + 1, ShareOfFootnotes(rule, rest, own: null, room).Rest);
        }

        /// <summary>Whether <paramref name="slot"/> has a note area, so that it is a page even where no text is on it.</summary>
        internal bool HoldsFootnotes(int slot) => _footnoteAreasBySlot.TryGetValue(slot, out var areas) && areas.Exists(area => area.Pieces is { Count: > 0 })
            || _verticalFootnotesBySlot.ContainsKey(slot);

        /// <summary>The last page that notes go on to, or null when none do.</summary>
        internal int? LastSlotOfContinuedFootnotes =>
            _footnoteAreasBySlot.Where(slot => slot.Value.Exists(area => area.Pieces is { Count: > 0 })).Select(slot => (int?)slot.Key).Max();

        /// <summary>Records what goes on at the foot of <paramref name="slot"/>, and keeps the room for it where the page has not been filled yet.</summary>
        /// <returns>true when that is something else than before</returns>
        private bool ContinueFootnotesAt(int slot, IReadOnlyList<FootnoteRest> rest)
        {
            var decided = _footnoteSlotsDecided.Contains(slot);

            if (rest.Count == 0)
            {
                if (!_continuedFootnotes.Remove(slot)) return false;
                if (!decided) FootnoteAreaHeightsBySlot.Remove(slot);
                return true;
            }

            var changes = !_continuedFootnotes.TryGetValue(slot, out var before) || !rest.SequenceEqual(before);
            _continuedFootnotes[slot] = rest;

            if (!decided)
            {
                FootnoteAreaHeightsBySlot[slot] = RoomForContinuedFootnotes(slot, ResolveFootnoteAreaRule(slot, FootnoteAreaWidthOf(slot)), rest);
            }

            return changes;
        }

        /// <summary>Forgets what a run before this one let go on behind <paramref name="slot"/>.</summary>
        private void ForgetFootnotesContinuedBehind(int slot)
        {
            foreach (var behind in _continuedFootnotes.Keys.Where(behind => behind > slot).ToList()) ContinueFootnotesAt(behind, []);
        }

        /// <summary>The room that <paramref name="rest"/> takes at the foot of <paramref name="slot"/> when no note of the page itself is there.</summary>
        private double RoomForContinuedFootnotes(int slot, FootnoteAreaRule rule, IReadOnlyList<FootnoteRest> rest)
        {
            if (rest.Count == 0) return 0;

            var band = PageBandHeightOf(slot) * (_slotsLeftToFootnotes.Contains(slot) ? 1 : MaxContinuedFootnoteShare);
            var share = FootnoteStack.Take(rest, band - rule.ChromeHeight, FootnoteBodySpacing, takesSomething: true);
            return Math.Min(rule.TotalHeight(share.Height), PageBandHeightOf(slot));
        }

        /// <summary>
        /// What a page shows of the notes that go on there and of those of its own calls, given the room it keeps, and what goes on behind it. Asked while
        /// the pages are filled and again for the areas that are drawn, with the same answer.
        /// </summary>
        private static FootnoteShare ShareOfFootnotes(FootnoteAreaRule rule, IReadOnlyList<FootnoteRest> continued, FootnoteStack? own, double room)
        {
            IReadOnlyList<FootnoteRest> notes = own is null ? continued : [.. continued, own.Whole];
            return FootnoteStack.Take(notes, room - rule.ChromeHeight, FootnoteBodySpacing, takesSomething: continued.Count > 0);
        }

        /// <summary>
        /// The room at the foot of <paramref name="slot"/> for as much of the note of <paramref name="placed"/> as fits below its line, or null when the
        /// note is not to be cut there and its line can move to the next page.
        /// </summary>
        /// <param name="slot">the page</param>
        /// <param name="placed">the first call whose note does not fit</param>
        /// <param name="note">which note of <paramref name="own"/> that is</param>
        /// <param name="own">the notes of the page's calls</param>
        /// <param name="continued">the notes that go on from the page before</param>
        /// <param name="rule">the note area of the page</param>
        /// <param name="bottom">where the room for text and notes ends</param>
        /// <param name="roomBefore">the room the notes before this one need</param>
        private double? RoomForPartOfAFootnote(
            int slot, PlacedFootnoteCall placed, int note, FootnoteStack own, IReadOnlyList<FootnoteRest> continued, FootnoteAreaRule rule,
            double bottom, double roomBefore)
        {
            var before = FootnoteStack.HeightOf(continued, FootnoteBodySpacing) + (continued.Count > 0 ? FootnoteBodySpacing : 0);

            var room = bottom - EndOfTextWith(slot, placed);
            var canMove = CanMove(slot, placed);

            // The line stands where the notes of the calls before it go.
            if (canMove && room < roomBefore) return null;

            var (fitting, all) = own.LinesOf(note, room - rule.ChromeHeight - before);

            // One line that is left over takes another with it.
            if (canMove && (fitting < FewestLinesOfACutFootnote || all - fitting < FewestLinesOfACutFootnote && fitting <= FewestLinesOfACutFootnote)) return null;

            // Where not even one line fits, what may not be separated from the line of the call gives way.
            if (fitting == 0) room = bottom - placed.LineBottom!.Value;

            var share = ShareOfFootnotes(rule, continued, own, room);
            return share.Pieces.Count == 0 ? 0 : rule.TotalHeight(share.Height);
        }

        /// <summary>
        /// How far down the text of a page reaches that ends with the line of <paramref name="placed"/>, or with the first one after it behind which the
        /// paragraph can break: enough lines before and behind it (<c>orphans</c>, <c>widows</c>).
        /// </summary>
        private double EndOfTextWith(int slot, PlacedFootnoteCall placed)
        {
            var end = placed.LineBottom!.Value;

            if (placed.Line is not { } line) return end;

            var paragraph = line.OwnerBox;
            var lines = paragraph.LineBoxes.FindAll(candidate => candidate.Words.Count > 0 && SlotStartingAt(candidate.LineTop) == slot);
            var index = lines.IndexOf(line);
            if (index < 0) return end;

            var orphans = CssBox.OrphansOf(paragraph);
            var widows = int.TryParse(paragraph.Widows, out var w) ? w : 1;

            while (index < lines.Count - 1 && (index + 1 < orphans || lines.Count - 1 - index < widows)) index++;

            foreach (var word in lines[index].Words) end = Math.Max(end, word.Bottom);
            return end;
        }

        /// <summary>Gives the notes that are left when the text has ended pages of their own.</summary>
        private void PlaceFootnotesBehindTheText()
        {
            while (_continuedFootnotes.Keys.Where(slot => !_footnoteSlotsDecided.Contains(slot)).Select(slot => (int?)slot).Min() is { } slot)
            {
                _footnoteSlotsDecided.Add(slot);
                LeaveToFootnotes(slot);
            }
        }

        /// <summary>
        /// Lays the notes of <paramref name="area"/> and those that go on there out in parts, where they do not fit whole, and returns what goes on at the
        /// foot of the next page.
        /// </summary>
        private IReadOnlyList<FootnoteRest> ShareFootnoteArea(int slot, FootnoteAreaGroup area, FootnoteAreaRule rule, IReadOnlyList<FootnoteRest> continued)
        {
            var room = _footnoteSlotsDecided.Contains(slot)
                ? FootnoteAreaHeightsBySlot.GetValueOrDefault(slot)
                : RoomForContinuedFootnotes(slot, rule, continued);
            var share = ShareOfFootnotes(rule, continued, area.Calls.Count > 0 ? FootnoteStack.Of(area.Calls) : null, room);

            area.Pieces = share.Pieces;
            area.TotalHeight = share.Pieces.Count == 0 ? 0 : rule.TotalHeight(share.Height);
            area.AreaTop = area.BandBottom - area.TotalHeight;
            area.DividerTop = rule.DividerTopFor(area.AreaTop);
            area.DividerThickness = rule.DividerThickness;
            area.DividerColor = rule.DividerColor;

            return share.Rest;
        }

        /// <summary>The fragments of the parts of <paramref name="area"/>, in the space of the page whose origin is <paramref name="localOriginY"/>.</summary>
        private static List<Fragments.BoxFragment> FragmentsOfPieces(FootnoteAreaGroup area, FootnoteAreaRule rule, double localOriginY)
        {
            var bodiesTop = rule.BodiesTopFor(area.AreaTop) - localOriginY;
            var bodies = new List<Fragments.BoxFragment>();

            foreach (var piece in area.Pieces!)
            {
                foreach (var call in piece.Stack.Calls)
                {
                    if (MarginBoxContentFragmentBuilder.Build(call.Body, piece.From, piece.To, piece.From - piece.Top - bodiesTop) is { } part)
                        bodies.Add(part);
                }
            }

            return bodies;
        }
    }
}

using PeachBrackets.Html.Fragmentation;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// Shares the pages of a vertical flow between its text and its footnotes. The notes stand at the block-end side of the page, on the left in <c>vertical-rl</c>, as columns
    /// that go on from those of the text: the area a page footnote floats to is at the block end of the page (css-gcpm-3 section 2), and along the foot of the page the
    /// lines of every note would be as short as the area is high.
    /// </summary>
    /// <remarks>
    /// The flow is one long strip that is cut into pages all at once (<see cref="VerticalColumnFlow"/>), so the room of a page is settled here, page after page: a page whose
    /// calls need more than it keeps is given it, and the text is cut again. A line whose note has no room beside it goes to the next page. A note that no page
    /// has room for beside its line, and what has no room behind such a note, goes on from page to page.
    /// </remarks>
    internal sealed class VerticalFootnotePlan(
        VerticalColumnFlow.Node root, double available, double spacing, Func<int, FootnoteAreaRule> ruleOfPage)
    {
        /// <summary>The most of a page that notes going on from the page before may take while there is text to be shown.</summary>
        private const double MostOfAPage = 0.75;

        /// <summary>How often the line of a call may be sent to the next page before the page is left as it is: what stands around the line may keep it there.</summary>
        private const int MostMoves = 8;

        /// <summary>A bound against notes that never end.</summary>
        private const int MostPages = 10_000;

        /// <summary>The break points of <paramref name="call"/>'s note as it was laid out, and what of the text the call is in.</summary>
        internal sealed class Note(CssBoxFootnoteCall call, VerticalColumnFlow.Node body, VerticalColumnFlow.Anchor anchor)
        {
            internal CssBoxFootnoteCall Call { get; } = call;
            internal VerticalColumnFlow.Node Body { get; } = body;
            internal VerticalColumnFlow.Anchor Anchor { get; } = anchor;

            /// <summary>The room the note was given on each page it is on so far.</summary>
            internal List<double> Rooms { get; } = [];

            internal double Extent => Body.End - Body.Start;

            /// <summary>The note cut to <see cref="Rooms"/>, with the last strip holding everything that is left.</summary>
            internal List<VerticalColumnFlow.Strip> Cut() =>
                VerticalColumnFlow.PackAll(Body, 1, Extent, balances: false, strip => strip < Rooms.Count ? Rooms[strip] : double.PositiveInfinity).Strips;
        }

        /// <summary>The strip <paramref name="Strip"/> of a note, which begins <paramref name="Start"/> behind the start of its page's notes.</summary>
        internal readonly record struct Part(Note Note, int Strip, double Start);

        /// <summary>The notes of a page and how much of its block axis they take, without the rule and the space before them.</summary>
        internal sealed record Page(List<Part> Parts, double Extent);

        /// <summary>The pages of the text.</summary>
        internal List<VerticalColumnFlow.Strip> Strips { get; private set; } = [];

        /// <summary>The notes of each page, those of the pages behind the text included.</summary>
        internal List<Page> Pages { get; } = [];

        private readonly List<double> _taken = [];

        internal double RoomForText(int page) => page < _taken.Count ? available - _taken[page] : available;

        private void CutText() => Strips = VerticalColumnFlow.PackAll(root, 1, available, balances: false, RoomForText).Strips;

        internal void Settle(IReadOnlyList<Note> notes)
        {
            CutText();
            var waiting = new List<Note>();
            var next = 0;

            for (var page = 0; page < MostPages && (page < Strips.Count || waiting.Count > 0); page++)
            {
                _taken.Add(0);
                var chrome = ruleOfPage(page).ChromeHeight;
                var parts = new List<Part>();
                var used = 0d;

                var most = (page < Strips.Count ? available * MostOfAPage : available) - chrome;
                while (waiting.Count > 0 && TakeRest(waiting[0], most, parts, ref used)) waiting.RemoveAt(0);

                if (parts.Count > 0) KeepRoom(page, chrome + used);

                next = SettleCallsOf(page, notes, next, chrome, waiting, parts, ref used);
                Pages.Add(new Page(parts, used));
            }
        }

        private void KeepRoom(int page, double room)
        {
            if (page >= Strips.Count || room <= _taken[page] + 0.01) return;

            _taken[page] = room;
            CutText();
        }

        /// <summary>Gives <paramref name="page"/> what it has room for of a note that goes on there.</summary>
        /// <returns>whether the note ends on the page</returns>
        private bool TakeRest(Note note, double most, List<Part> parts, ref double used)
        {
            var start = parts.Count > 0 ? used + spacing : 0;
            var room = most - start;
            if (parts.Count > 0 && room < LeastOf(note)) return false;

            var strip = note.Rooms.Count;
            note.Rooms.Add(Math.Max(room, LeastOf(note)));
            var strips = note.Cut();

            parts.Add(new Part(note, strip, start));
            used = start + Math.Min(strips[strip].Extent, note.Rooms[strip]);
            return strips.Count <= strip + 1;
        }

        /// <summary>The first two lines of a note, or all of one that is not made of lines: less than that does not begin on a page.</summary>
        private static double LeastOf(Note note)
        {
            var first = note.Body;
            while (first.Kids.Count > 0 && first.Kids[0].Line is null) first = first.Kids[0];

            return first.Kids.Count == 0 ? note.Extent : first.Kids[Math.Min(1, first.Kids.Count - 1)].End - note.Body.Start;
        }

        private int SettleCallsOf(int page, IReadOnlyList<Note> notes, int next, double chrome, List<Note> waiting, List<Part> parts, ref double used)
        {
            for (var moves = 0; next < notes.Count && page < Strips.Count && notes[next].Anchor.Page <= page;)
            {
                var note = notes[next];
                var strip = Strips[page];
                var start = parts.Count > 0 ? used + spacing : 0;
                var room = available - (note.Anchor.End - strip.Start) - chrome - start;

                if (waiting.Count > 0)
                {
                    // Nothing overtakes a note that goes on.
                    waiting.Add(note);
                    next++;
                    continue;
                }

                if (note.Extent <= room + 0.01)
                {
                    note.Rooms.Add(note.Extent);
                    parts.Add(new Part(note, 0, start));
                    used = start + note.Extent;
                    KeepRoom(page, chrome + used);
                    next++;
                    continue;
                }

                var canMove = note.Anchor.Start - strip.Start > 0.5 && moves < MostMoves;
                var fitsWhole = note.Anchor.End - note.Anchor.Start + chrome + note.Extent <= available;

                if (canMove && (fitsWhole || room < LeastOf(note)))
                {
                    moves++;
                    KeepRoom(page, available - (note.Anchor.End - strip.Start) + 0.5);
                    if (note.Anchor.Page <= page) moves = MostMoves;
                    continue;
                }

                used = start;
                note.Rooms.Add(Math.Max(room, LeastOf(note)));
                var strips = note.Cut();
                used += Math.Min(strips[0].Extent, note.Rooms[0]);
                parts.Add(new Part(note, 0, start));
                KeepRoom(page, chrome + used);
                if (strips.Count > 1) waiting.Add(note);
                next++;
            }

            return next;
        }
    }
}

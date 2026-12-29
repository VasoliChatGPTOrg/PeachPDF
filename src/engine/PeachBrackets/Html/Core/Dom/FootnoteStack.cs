using PeachBrackets.Css;
using PeachBrackets.Html.Fragmentation;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Dom
{
    /// <summary>What is left of a stack of notes that goes on at the foot of a later page: everything from its unit <paramref name="Unit"/> on.</summary>
    internal readonly record struct FootnoteRest(FootnoteStack Stack, int Unit)
    {
        /// <summary>Whether <paramref name="other"/> is the same part of the same notes, also where they were measured again since.</summary>
        public bool Equals(FootnoteRest other) => Unit == other.Unit && Stack.IsLike(other.Stack);

        public override int GetHashCode() => Unit;
    }

    /// <summary>The part of a stack from <paramref name="From"/> to <paramref name="To"/>, which stands <paramref name="Top"/> below the top of its page's notes.</summary>
    internal readonly record struct FootnotePiece(FootnoteStack Stack, double From, double To, double Top);

    /// <summary>The notes a page has room for, how tall they are together, and what goes on at the foot of the next page.</summary>
    internal readonly record struct FootnoteShare(IReadOnlyList<FootnotePiece> Pieces, double Height, IReadOnlyList<FootnoteRest> Rest);

    /// <summary>
    /// The notes of one page's calls, laid out whole under one another from zero on, and the places at which they can be cut so that the rest goes on at
    /// the foot of the next page. A cut falls between two lines. A table, a picture, a float with the text beside it, or anything else that is not
    /// plain lines is never cut.
    /// </summary>
    internal sealed class FootnoteStack
    {
        /// <summary>Boxes that begin above the end of the one before by less than this still stand under it.</summary>
        private const double Tolerance = 0.5;

        /// <summary>The fewest lines of a note that may stand alone on its last page, where the page before has one more to give.</summary>
        private const int FewestLastLines = 2;

        /// <summary>A line, or something else that stays in one piece, and the note it belongs to.</summary>
        private readonly record struct Unit(double Top, double Bottom, int Body);

        private readonly List<Unit> _units;

        private readonly double[] _bottoms;

        private FootnoteStack(IReadOnlyList<CssBoxFootnoteCall> calls, double[] bottoms, List<Unit> units)
        {
            Calls = calls;
            _bottoms = bottoms;
            _units = units;
        }

        internal IReadOnlyList<CssBoxFootnoteCall> Calls { get; }

        /// <summary>The height of all notes together.</summary>
        internal double Height => HeightOf(Calls.Count);

        /// <summary>The height of the first <paramref name="count"/> notes together.</summary>
        internal double HeightOf(int count) => _bottoms[count - 1];

        /// <summary>Whether <paramref name="other"/> holds the same notes with the same places to cut them.</summary>
        internal bool IsLike(FootnoteStack other) =>
            ReferenceEquals(this, other)
            || Calls.Count == other.Calls.Count && Math.Abs(Height - other.Height) < 0.01 && _units.Count == other._units.Count
            && ReferenceEquals(Calls[0], other.Calls[0]) && ReferenceEquals(Calls[^1], other.Calls[^1]);

        /// <summary>The whole stack, as something still to be placed.</summary>
        internal FootnoteRest Whole => new(this, 0);

        /// <summary>The stack of <paramref name="calls"/>, whose bodies have just been laid out under one another from zero on.</summary>
        internal static FootnoteStack Of(IReadOnlyList<CssBoxFootnoteCall> calls)
        {
            var bottoms = new double[calls.Count];
            var units = new List<Unit>();
            var height = 0d;

            for (var i = 0; i < calls.Count; i++)
            {
                var body = calls[i].Body;
                var before = units.Count;

                AddUnitsOf(body, i, units);
                if (units.Count == before) units.Add(new Unit(body.Location.Y, body.ActualBottom, i));

                height = Math.Max(height, body.ActualBottom);
                bottoms[i] = height;
            }

            return new FootnoteStack([.. calls], bottoms, Merged(units));
        }

        /// <summary>The same stack without the notes from <paramref name="count"/> on.</summary>
        internal FootnoteStack First(int count) =>
            count == Calls.Count ? this : new FootnoteStack([.. Take(Calls, count)], _bottoms[..count], _units.FindAll(unit => unit.Body < count));

        /// <summary>The height of <paramref name="rests"/> under one another.</summary>
        internal static double HeightOf(IReadOnlyList<FootnoteRest> rests, double spacing)
        {
            var height = 0d;

            foreach (var rest in rests) height += (height > 0 ? spacing : 0) + rest.Stack.Height - rest.Stack.TopOf(rest.Unit);

            return height;
        }

        /// <summary>How many lines of the note at <paramref name="note"/> fit into <paramref name="room"/> when the stack begins at its top, and how many it has.</summary>
        internal (int Fitting, int All) LinesOf(int note, double room)
        {
            var (fitting, all) = (0, 0);

            foreach (var unit in _units)
            {
                if (unit.Body != note) continue;

                all++;
                if (unit.Bottom <= room + 0.01) fitting++;
            }

            return (fitting, all);
        }

        /// <summary>Takes as much of <paramref name="rests"/>, in their order, as fits into <paramref name="room"/>.</summary>
        /// <param name="rests">what is still to be placed</param>
        /// <param name="room">the height for the notes, without the line above them</param>
        /// <param name="spacing">the space between two stacks</param>
        /// <param name="takesSomething">whether the first line, picture or table is taken even where it is too tall, so that the notes come to an end</param>
        internal static FootnoteShare Take(IReadOnlyList<FootnoteRest> rests, double room, double spacing, bool takesSomething)
        {
            var pieces = new List<FootnotePiece>();
            var height = 0d;

            for (var i = 0; i < rests.Count; i++)
            {
                var (stack, first) = rests[i];
                var top = height > 0 ? height + spacing : 0;
                var from = stack.TopOf(first);
                var end = stack.EndThatFits(first, from + room - top);

                if (end == first && takesSomething && pieces.Count == 0) end = first + 1;

                if (end > first)
                {
                    var to = stack.BottomOf(end);
                    pieces.Add(new FootnotePiece(stack, from, to, top));
                    height = top + to - from;
                }

                if (end == stack._units.Count) continue;

                return new FootnoteShare(pieces, height, [new FootnoteRest(stack, end), .. Skip(rests, i + 1)]);
            }

            return new FootnoteShare(pieces, height, []);
        }

        private double TopOf(int unit) => unit == 0 ? 0 : _units[unit].Top;

        private double BottomOf(int end) => end == _units.Count ? Height : _units[end - 1].Bottom;

        private int EndThatFits(int first, double bottom)
        {
            var end = first;
            while (end < _units.Count && BottomOf(end + 1) <= bottom + 0.01) end++;

            if (end == first || end == _units.Count) return end;

            // The last line of a note does not go on alone.
            var body = _units[end].Body;
            var left = 0;
            while (end + left < _units.Count && _units[end + left].Body == body) left++;

            var here = 0;
            while (end - here > first && _units[end - here - 1].Body == body) here++;

            return left < FewestLastLines && here > FewestLastLines ? end - 1 : end;
        }

        private static void AddUnitsOf(CssBox box, int body, List<Unit> units)
        {
            if (box.DerivedStyle.ActualDisplay == Css.Keywords.None) return;

            if (StaysWhole(box))
            {
                if (box.ActualBottom > box.Location.Y) units.Add(new Unit(box.Location.Y, box.ActualBottom, body));
                return;
            }

            for (var i = 0; i < box.LineBoxes.Count; i++)
            {
                var line = box.LineBoxes[i];
                if (line.Words.Count == 0) continue;

                var top = line.LineTop;
                var bottom = line.LineBottom;
                foreach (var word in line.Words) bottom = Math.Max(bottom, word.Bottom);

                // The letters of closely set lines reach over one another; the lines do not.
                if (i + 1 < box.LineBoxes.Count && box.LineBoxes[i + 1] is { Words.Count: > 0 } next && next.LineTop > top)
                    bottom = Math.Min(bottom, next.LineTop);

                units.Add(new Unit(top, Math.Max(top, bottom), body));
            }

            foreach (var child in box.Boxes)
            {
                if (!child.IsInline) AddUnitsOf(child, body, units);
            }
        }

        /// <summary>
        /// Whether <paramref name="box"/> is shown in one piece: it lays its content out in another way than one line or block under the other. A note that
        /// asks for no break inside it (<c>break-inside: avoid</c>) is cut all the same, because it is only cut where it does not fit.
        /// </summary>
        internal static bool StaysWhole(CssBox box) =>
            MonolithicContent.IsMonolithic(box)
            || box.EstablishesMultiColumnContext
            || box.WritingMode.Value.IsVertical()
            || box.IsFloated
            || !(box.IsInline || box.DerivedStyle.ActualDisplay is Css.Keywords.Block or Css.Keywords.ListItem or Css.Keywords.FlowRoot)
            || HoldsAFloat(box);

        /// <summary>Whether <paramref name="box"/> stands somewhere in <paramref name="outer"/>.</summary>
        internal static bool IsIn(CssBox box, CssBox outer)
        {
            for (var parent = box.ParentBox; parent is not null; parent = parent.ParentBox)
            {
                if (ReferenceEquals(parent, outer)) return true;
            }

            return false;
        }

        private static bool HoldsAFloat(CssBox box)
        {
            foreach (var child in box.Boxes)
            {
                if (child.IsFloated || child.IsInline && HoldsAFloat(child)) return true;
            }

            return false;
        }

        /// <summary>Puts what stands beside or over one another together, from the top down.</summary>
        private static List<Unit> Merged(List<Unit> units)
        {
            units.Sort(static (a, b) => a.Top != b.Top ? a.Top.CompareTo(b.Top) : a.Bottom.CompareTo(b.Bottom));

            var merged = new List<Unit>(units.Count);

            foreach (var unit in units)
            {
                if (merged.Count > 0 && unit.Top < merged[^1].Bottom - Tolerance)
                    merged[^1] = merged[^1] with { Bottom = Math.Max(merged[^1].Bottom, unit.Bottom) };
                else
                    merged.Add(unit);
            }

            return merged;
        }

        private static IEnumerable<T> Take<T>(IReadOnlyList<T> list, int count)
        {
            for (var i = 0; i < count; i++) yield return list[i];
        }

        private static IEnumerable<T> Skip<T>(IReadOnlyList<T> list, int count)
        {
            for (var i = count; i < list.Count; i++) yield return list[i];
        }
    }
}

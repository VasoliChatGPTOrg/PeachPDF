using PeachBrackets.Html.Dom;
using System.Collections.Generic;

namespace PeachBrackets.Html.Utils
{
    /// <summary>
    /// The floats that come before a block in its formatting context and reach below the lines laid out so far, in document order. The lookups for the
    /// floats beside a line are made for every word, and each looked through everything before the block: a book with an initial or a picture
    /// in every paragraph took time by the square of its length.
    /// </summary>
    /// <remarks>
    /// Kept for one flow of the block's lines (<see cref="Entities.CssLineBoxCoordinates.FloatsBefore"/>). What comes before the block is laid out and does not
    /// move while its lines are made, and the lines go down only, so a float that ends above a line stays above the next. A lookup higher up than <see cref="_from"/>
    /// collects them again.
    /// </remarks>
    internal sealed class FloatsBeforeTheLines
    {
        private readonly List<CssBox> _floats = [];

        private CssBox? _owner;
        private (double X, double Y) _frame;
        private double _from = double.PositiveInfinity;

        /// <param name="owner">The block whose lines are laid out.</param>
        /// <param name="reader">The box on the line the lookup is made for: with relative offsets in the document the floats are placed in its frame.</param>
        /// <param name="lineTop">The top of the line.</param>
        /// <param name="boxesVisited">Accumulator: every box examined is added to it.</param>
        public List<CssBox> Reaching(CssBox owner, CssBox reader, double lineTop, ref int boxesVisited)
        {
            var frame = reader.HtmlContainer is { HasRelativeOffsets: true } ? reader.RelativeChainOffset(includeSelf: true) : default;

            if (ReferenceEquals(owner, _owner) && frame == _frame && lineTop >= _from) return _floats;

            _owner = owner;
            _frame = frame;
            _from = lineTop;
            _floats.Clear();

            for (var box = owner; box.ParentBox is { } parent; box = parent)
            {
                // A float has no effect outside its formatting context (CSS 2.1 section 9.5). Whether the owner itself is one is for the lookup to ask: the left
                // and the right one answer it differently.
                if (!ReferenceEquals(box, owner) && DomUtils.KeepsOuterFloatsOut(box)) break;

                var index = parent.IndexOfChild(box);
                for (var i = 0; i < index; i++) Collect(parent.Boxes[i], reader, ref boxesVisited);
            }

            return _floats;
        }

        private void Collect(CssBox box, CssBox reader, ref int boxesVisited)
        {
            if (box.FloatFree) return;

            boxesVisited++;

            if (box.IsFloated && box.FlowOuterBottomEdgeIn(reader) > _from) _floats.Add(box);

            // The floats inside a box that is a formatting context of its own, which a float is as well, stay inside it (CSS 2.1 section 9.4.1).
            if (DomUtils.EstablishesIndependentFormattingContext(box)) return;

            foreach (var child in box.Boxes) Collect(child, reader, ref boxesVisited);
        }
    }
}

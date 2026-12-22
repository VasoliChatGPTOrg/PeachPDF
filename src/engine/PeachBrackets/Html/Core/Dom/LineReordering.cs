using PeachDrawing.Text.Unicode;
using System;
using System.Collections.Generic;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// Puts what one line holds in the order it is seen in (UAX #9 rule L2) and says where each part stands, counted from the line's left: the left end of a
    /// horizontal line, and in a column the end the left sides of its letters are turned to.
    /// </summary>
    /// <remarks>
    /// What stands between two words - a space, the edge of an isolate - has an embedding level of its own (<see cref="CssRect.SeparatorLevel"/>) and takes part in the
    /// order as an item of its own. In right-to-left text the year and the Latin word of "1781 Kritik" are both of level 2, but the space between them is of level 1:
    /// they are two runs, and the year stands on the right. Taken by their own levels alone they would be one run, read from the left. The space is then where its
    /// level puts it as well, beside the word it goes with.
    /// </remarks>
    internal static class LineReordering
    {
        /// <summary>An inline box that takes room on a line beside what it holds there: on the left of the part that is seen furthest left, and on the right of the one furthest right.</summary>
        /// <param name="First">the first of the items it holds on the line, in reading order</param>
        /// <param name="Last">the last of them</param>
        /// <param name="Left">the room its margin, border and padding take on its left</param>
        /// <param name="Right">the room they take on its right</param>
        internal readonly record struct BoxEdges(int First, int Last, double Left, double Right);

        /// <summary>
        /// The runs of a line in visual order, its items (words, and boxes that stand on it as a whole) taking turns with the separators between them: 2i is item i, and
        /// 2i - 1 what stands before it.
        /// </summary>
        /// <param name="levels">the level of each item in reading order, with that of the spaces that end the line set to the paragraph's own (UAX #9 L1)</param>
        /// <param name="separators">the level of what stands before each item, or null where that is not known or nothing does</param>
        public static IReadOnlyList<BidiRun> Order(byte[] levels, byte?[] separators)
        {
            var parts = new byte[2 * levels.Length - 1];
            for (var i = 0; i < levels.Length; i++)
            {
                parts[2 * i] = levels[i];

                // Two items with nothing between them are as close as their levels let them be.
                if (i > 0) parts[2 * i - 1] = separators[i] ?? Math.Min(levels[i - 1], levels[i]);
            }

            return Bidi.ReorderLine(parts, 0, parts.Length);
        }

        /// <summary>Goes through a line from its left to its right and gives every item its place.</summary>
        /// <param name="runs">what <see cref="Order"/> returned for the line</param>
        /// <param name="lengths">how much of the line each item takes</param>
        /// <param name="gaps">how much of it is left before each item, the room of box edges not counted</param>
        /// <param name="edges">the inline boxes that take room on the line</param>
        /// <param name="place">is given each item's index and how far its left side is from where the line begins on the left</param>
        public static void Place(IReadOnlyList<BidiRun> runs, double[] lengths, double[] gaps, IReadOnlyList<BoxEdges> edges, Action<int, double> place)
        {
            var parts = new List<int>(2 * lengths.Length - 1);
            foreach (var run in runs)
            {
                for (var k = 0; k < run.Length; k++)
                    parts.Add(run.IsRtl ? run.Start + run.Length - 1 - k : run.Start + k);
            }

            var (left, right) = RoomBesideItems(parts, lengths.Length, edges);
            var offset = 0d;
            foreach (var part in parts)
            {
                if (part % 2 == 1)
                {
                    offset += gaps[(part + 1) / 2];
                    continue;
                }

                var item = part / 2;
                offset += left[item];
                place(item, offset);
                offset += lengths[item] + right[item];
            }
        }

        private static (double[] Left, double[] Right) RoomBesideItems(List<int> parts, int count, IReadOnlyList<BoxEdges> edges)
        {
            var left = new double[count];
            var right = new double[count];
            if (edges.Count == 0) return (left, right);

            var seenAt = new int[count];
            var next = 0;
            foreach (var part in parts)
            {
                if (part % 2 == 0) seenAt[part / 2] = next++;
            }

            foreach (var box in edges)
            {
                var (first, last) = (box.First, box.First);
                for (var i = box.First + 1; i <= box.Last; i++)
                {
                    if (seenAt[i] < seenAt[first]) first = i;
                    if (seenAt[i] > seenAt[last]) last = i;
                }

                left[first] += box.Left;
                right[last] += box.Right;
            }

            return (left, right);
        }
    }
}

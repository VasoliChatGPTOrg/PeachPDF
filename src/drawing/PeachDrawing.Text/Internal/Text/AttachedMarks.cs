using PeachDrawing.Text.Internal.Fonts.OpenType;
using PeachDrawing.Text.Shaping;
using System.Collections.Generic;

namespace PeachDrawing.Text.Internal.Text
{
    /// <summary>
    /// Finds the glyph a mark is over, and keeps attached marks in place while the glyphs before them still change. The offset of an attached mark counts from the pen, which
    /// stands behind everything from its base up to the mark itself: a lookup that moves or widens one of those glyphs later would take the mark away from its base.
    /// Nothing here allocates, because it is asked for the glyphs of every run.
    /// </summary>
    internal static class AttachedMarks
    {
        /// <summary>
        /// The glyph a mark is over: the nearest one before it that is no mark and stays in the run, or -1. The flag of a lookup says which marks it places and has no part in
        /// this (nor has it in HarfBuzz), so the second accent of a letter finds the letter past the first one.
        /// </summary>
        public static int FindBase(List<PlacedGlyph> glyphs, int markIndex, GdefTable? gdef)
        {
            for (int i = markIndex - 1; i >= 0; i--)
            {
                if (CanBeBase(glyphs[i], gdef))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// Moves the marks attached to a glyph, or to one before it, after the offsets of that glyph have grown by <paramref name="x"/> and <paramref name="y"/> and its advance
        /// by <paramref name="advance"/>. The first ones move with the glyph, and none of them moves with the pen. A mark without an anchor is drawn at the pen, as every
        /// glyph is, and what is over such a mark goes where it goes.
        /// </summary>
        public static void Follow(List<PlacedGlyph> glyphs, int index, double x, double y, double advance, GdefTable? gdef)
        {
            for (int i = index + 1; i < glyphs.Count; i++)
            {
                if (glyphs[i].AttachedToIndex is null)
                {
                    if (CanBeBase(glyphs[i], gdef))
                        return; // the marks from here on are over this one

                    continue;
                }

                int under = i;
                while (under > index && glyphs[under].AttachedToIndex is { } lower && lower < under)
                    under = lower;
                if (under > index)
                    continue;

                bool moves = under == index;
                glyphs[i] = glyphs[i] with
                {
                    XOffset = glyphs[i].XOffset - advance + (moves ? x : 0),
                    YOffset = glyphs[i].YOffset + (moves ? y : 0),
                };
            }
        }

        private static bool CanBeBase(PlacedGlyph glyph, GdefTable? gdef) =>
            !glyph.IsHiddenIgnorable && GlyphSequenceFilter.Participates((ushort)glyph.GlyphIndex, GlyphSequenceFilter.IgnoreMarks, gdef, null);
    }
}

using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PeachDrawing.Text.Internal.Text
{
    /// <summary>
    /// Which glyphs of a shaped run make one typographic character unit (CSS Text 3, section 1.4: an extended grapheme cluster), as a letter and its marks do. What is added between the
    /// characters of a text, letter spacing above all, goes after the last glyph of a unit and not between a letter and its mark.
    /// </summary>
    internal static class CharacterUnits
    {
        /// <summary>Takes <see cref="PlacedGlyph.EndsUnit"/> from every glyph that another one of its unit follows, in the order the glyphs are drawn in.</summary>
        internal static void Mark(List<PlacedGlyph> glyphs, string text)
        {
            if (glyphs.Count < 2 || !MayShareUnits(glyphs, text))
                return;

            var boundaries = Segmenter.FindGraphemeBoundaries(text);
            var unit = UnitsOf(glyphs[0], boundaries);
            for (var i = 1; i < glyphs.Count; i++)
            {
                var next = UnitsOf(glyphs[i], boundaries);
                if (unit.First <= next.Last && next.First <= unit.Last)
                    glyphs[i - 1] = glyphs[i - 1] with { EndsUnit = false };
                unit = next;
            }
        }

        /// <summary>Whether any unit can have several glyphs. Nearly every run answers no, without its text being segmented.</summary>
        private static bool MayShareUnits(List<PlacedGlyph> glyphs, string text)
        {
            foreach (var glyph in glyphs)
            {
                if (glyph.ClusterLength <= 0)
                    return true;
            }

            foreach (var c in text)
            {
                if (c >= CanonicalComposition.FirstMark && ContinuesUnit(c))
                    return true;
            }

            return false;
        }

        /// <summary>Whether a character can belong to the unit of the one before it: a mark, a joiner, a part of a Hangul syllable, a halfwidth sound mark, or half of a character beyond the first plane, which may be a mark or an emoji.</summary>
        private static bool ContinuesUnit(char c) =>
            char.IsSurrogate(c)
            || c is '\u200C' or '\u200D' or (>= '\u1100' and <= '\u11FF') or (>= '\uA960' and <= '\uA97F') or (>= '\uD7B0' and <= '\uD7FF') or '\uFF9E' or '\uFF9F'
            || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

        /// <summary>The first and the last unit a glyph stands for: several for a ligature, that of its source for a glyph a substitution added.</summary>
        private static (int First, int Last) UnitsOf(in PlacedGlyph glyph, int[] boundaries)
        {
            if (glyph.ClusterLength <= 0)
            {
                var source = UnitAt(boundaries, Math.Max(0, glyph.ClusterStart - 1));
                return (source, source);
            }

            return (UnitAt(boundaries, glyph.ClusterStart), UnitAt(boundaries, glyph.ClusterStart + glyph.ClusterLength - 1));
        }

        private static int UnitAt(int[] boundaries, int index)
        {
            var place = Array.BinarySearch(boundaries, index);
            return place >= 0 ? place : ~place - 1;
        }
    }
}

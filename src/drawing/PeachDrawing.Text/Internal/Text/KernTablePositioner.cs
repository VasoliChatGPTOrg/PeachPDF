using PeachDrawing.Text.Internal.Fonts.OpenType;
using PeachDrawing.Text.Shaping;
using System.Collections.Generic;

namespace PeachDrawing.Text.Internal.Text
{
    /// <summary>
    /// Kerns a glyph run by the font's old kerning table (<see cref="KernTable"/>), which is what a font without kerning in its <c>GPOS</c> table for the run's
    /// script has. It comes after <see cref="GposPositioner"/>, whose answer says whether it is needed.
    /// </summary>
    internal static class KernTablePositioner
    {
        /// <summary>Whether a run is one this table is for: kerning is on for it, and its script is set without reordering, for which browsers do not use the table.</summary>
        private static bool Kerns(ShapeSettings features)
        {
            if (features.UseCategories is not null || features.KhmerCategories is not null || features.ScriptTag is "thai" or "lao ")
                return false;

            // An explicit setting decides over the switch, and the last one of a tag counts.
            bool kerning = features.Kerning;
            for (int i = 0; i < (features.ExplicitFeatures?.Count ?? 0); i++)
            {
                if (features.ExplicitFeatures![i].Tag == "kern")
                    kerning = features.ExplicitFeatures[i].Value > 0;
            }

            return kerning;
        }

        public static void Apply(OpenTypeDescriptor descriptor, List<PlacedGlyph> glyphs, string text, ShapeSettings features)
        {
            if (glyphs.Count < 2 || descriptor.FontFace.cmap.symbol || descriptor.FontFace.Kerning is not { } kerning || !Kerns(features))
                return;

            int previous = -1;
            for (int i = 0; i < glyphs.Count; i++)
            {
                // Two letters with an accent or an invisible character between them stand beside each other.
                if (glyphs[i].IsHiddenIgnorable || descriptor.IsMark(glyphs[i], text))
                    continue;

                if (previous >= 0)
                    Kern(descriptor, kerning, glyphs, previous, i, features.ReverseForDisplay);
                previous = i;
            }
        }

        /// <summary>
        /// Moves two neighbours together or apart. The table names a pair as it stands on the page, so in a run that is still to be reversed the later glyph is the
        /// left one. The room between them belongs to the left glyph, whose advance the value changes.
        /// </summary>
        private static void Kern(OpenTypeDescriptor descriptor, KernTable kerning, List<PlacedGlyph> glyphs, int first, int second, bool reversed)
        {
            int left = reversed ? second : first;
            int value = kerning.GetKerning(glyphs[left].GlyphIndex, glyphs[reversed ? first : second].GlyphIndex);
            if (value == 0)
                return;

            GdefTable? gdef = descriptor.FontFace.gdef?.Table;
            glyphs[left] = glyphs[left] with { XAdvanceDelta = glyphs[left].XAdvanceDelta + value };
            AttachedMarks.Follow(glyphs, left, 0, 0, value, gdef);

            // A mark between them that has no anchor is drawn over the first glyph all the same. When that is the one whose advance changed, the pen has moved and the mark has not.
            for (int k = first + 1; k < second && !reversed; k++)
            {
                if (glyphs[k].AttachedToIndex is not null)
                    continue;

                glyphs[k] = glyphs[k] with { XOffset = glyphs[k].XOffset - value };
                AttachedMarks.Follow(glyphs, k, -value, 0, 0, gdef);
            }
        }
    }
}

using System.Collections.Generic;

namespace PeachDrawing.Text.Shaping
{
    /// <summary>
    /// The result of shaping one run of text: its glyphs, in the order they are drawn, and the face they belong to.
    /// </summary>
    public sealed class GlyphRun
    {
        internal GlyphRun(Typeface typeface, IReadOnlyList<PlacedGlyph> glyphs)
        {
            Typeface = typeface;
            Glyphs = glyphs;
        }

        /// <summary>The face the run was shaped in.</summary>
        public Typeface Typeface { get; }

        /// <summary>The glyphs, in the order they are drawn.</summary>
        public IReadOnlyList<PlacedGlyph> Glyphs { get; }

        /// <summary>
        /// The horizontal distance the pen travels along the run, in design units: the advance of every glyph plus its
        /// positioning adjustment, exactly as the values are and without rounding.
        /// </summary>
        public double Advance
        {
            get
            {
                double advance = 0;
                for (var i = 0; i < Glyphs.Count; i++)
                {
                    var glyph = Glyphs[i];
                    advance += Typeface.GetAdvance((ushort)glyph.GlyphIndex) + glyph.XAdvanceDelta;
                }

                return advance;
            }
        }

        /// <summary>
        /// How many typographic character units the glyphs make, which is how often letter spacing is added: as many as there are glyphs, less those that another glyph of the
        /// same unit follows (see <see cref="PlacedGlyph.EndsUnit"/>).
        /// </summary>
        public int UnitCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < Glyphs.Count; i++)
                {
                    if (Glyphs[i].EndsUnit)
                        count++;
                }

                return count;
            }
        }
    }
}

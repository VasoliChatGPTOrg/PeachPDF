using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Tests.Hinting;
using PeachDrawing.Text.Tests.TestSupport;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// Which two glyphs a <c>GPOS</c> pair lookup (type 2) takes for a pair: the second one is the next that the lookup's own flag lets take part, and it begins the next
    /// pair unless the lookup has values for it as well (OpenType, "Lookup type 2 subtable", and what HarfBuzz does with both).
    /// </summary>
    public class GposPairTests
    {
        private const int First = -40, Second = -9;

        private static readonly ShapeSettings Unkerned = ShapeSettings.Default with { Kerning = false };

        private static readonly Typeface Source = TypefaceFixtures.Shared(BundledFonts.Ttf);

        private static double[] Kerning(Typeface face, string text) => [.. face.ShapeGlyphs(text, ShapeSettings.Default).Select(glyph => glyph.XAdvanceDelta)];

        private static double[] Places(Typeface face, string text, ShapeSettings? settings = null) => [.. SyntheticGpos.Places(face, text, settings).Select(place => place.X)];

        [Theory]
        [InlineData("T\u0301o", -66)]
        [InlineData("T\u200Co", -66)]
        [InlineData("V\u0308A", -14)]
        public void ALookupThatIgnoresMarks_KernsTheLettersOnBothSidesOfOne(string text, int kerning)
        {
            var places = Places(Source, text);
            var plain = Places(Source, text, Unkerned);

            Assert.Equal(plain[^1] + kerning, places[^1]);
            Assert.Equal(plain[..^1], places[..^1]); // the accent has an anchor, so it stays over its letter
        }

        [Theory]
        [InlineData(0, null, false)]
        [InlineData(SyntheticGpos.IgnoreMarks, null, true)]
        [InlineData(SyntheticGpos.UseMarkFilteringSet, '\u0301', false)] // only the marks of the set take part
        [InlineData(SyntheticGpos.UseMarkFilteringSet, '\u0308', true)]
        public void TheFlagOfTheLookup_DecidesWhetherAMarkStandsBetween(int flag, char? markOfTheSet, bool kerned)
        {
            var face = Font(flag, null, markOfTheSet);
            Assert.Equal([First, 0], Kerning(face, "To"));

            // The accent has no anchor in this font and no width, so it is drawn where the pen stands, as in HarfBuzz.
            var places = Places(face, "T\u0301o");
            var plain = Places(face, "T\u0301o", Unkerned);
            Assert.Equal(plain.Select((place, i) => i > 0 && kerned ? place + First : place), places);
        }

        [Fact]
        public void TheSecondGlyphOfAPair_BeginsTheNextOne_UnlessThePairHasAValueForIt()
        {
            Assert.Equal([First, First, First, 0], Kerning(Font(0, null, null, "oo"), "oooo"));
            Assert.Equal([First, Second, First, Second], Kerning(Font(0, Second, null, "oo"), "oooo"));
            Assert.Equal([First, Second, 0], Kerning(Font(0, Second, null, "oo"), "ooo"));
            Assert.Equal([0, First, Second], Kerning(Font(0, Second, null, "oo"), "Too"));

            // A value of nothing is a value too, by the format of the subtable.
            Assert.Equal([First, 0, First, 0], Kerning(Font(0, 0, null, "oo"), "oooo"));
        }

        /// <summary>The bundled font with one kerning lookup of one pair as its whole <c>GPOS</c> table, and with its own glyph classes unless a mark is given for a set.</summary>
        private static Typeface Font(int flag, int? second, char? markOfTheSet, string pair = "To")
        {
            var gpos = SyntheticGpos.Table("latn", ("kern", SyntheticGpos.Pair(Source.GlyphOf(pair[0]), Source.GlyphOf(pair[1]), First, second, flag)));
            var font = HostileFonts.WithTable(File.ReadAllBytes(BundledFonts.Ttf), "GPOS", gpos);
            if (markOfTheSet is { } mark)
                font = HostileFonts.WithTable(font, "GDEF", SyntheticGpos.Marks([GlyphOverT('\u0301'), GlyphOverT('\u0308')], GlyphOverT(mark)));

            return TypefaceFixtures.FromBytes(font);
        }

        /// <summary>The glyph of an accent over a capital, which is another one than over a small letter.</summary>
        private static int GlyphOverT(char mark) => Source.ShapeGlyphs("T" + mark, ShapeSettings.Default)[1].GlyphIndex;
    }
}

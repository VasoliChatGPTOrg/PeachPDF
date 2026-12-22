using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Tests.Hinting;
using PeachDrawing.Text.Tests.TestSupport;
using PeachDrawing.Text.Unicode;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// The order in which the marks of a letter go to the rules of a font. A text can have them in every order that is canonically equivalent (UAX #15), and a rule of a font names one. The expected
    /// orders are those that HarfBuzz gives. A font of these tests has glyphs of the bundled one for the characters it needs, so that a glyph tells which character it was made for.
    /// </summary>
    public class MarkOrderTests
    {
        private const string Shin = "\u05E9", Patah = "\u05B7", Qamats = "\u05B8", Sheva = "\u05B0", Hiriq = "\u05B4", Dagesh = "\u05BC", ShinDot = "\u05C1", Meteg = "\u05BD";
        private const string Beh = "\u0628", Fatha = "\u064E", Shadda = "\u0651", HamzaAbove = "\u0654", HamzaBelow = "\u0655";
        private const string Macron = "\u0304", Diaeresis = "\u0308", DotBelow = "\u0323", GraphemeJoiner = "\u034F";

        private static readonly byte[] Source = File.ReadAllBytes(BundledFonts.Ttf);

        private static readonly Typeface Latin = TypefaceFixtures.Shared(BundledFonts.Ttf);

        /// <summary>The characters of the tests, each with the glyph of the letter in its place in the alphabet.</summary>
        private const string Characters = Shin + Patah + Qamats + Sheva + Hiriq + Dagesh + ShinDot + Meteg + Beh + Fatha + Shadda + HamzaAbove + HamzaBelow + Macron + Diaeresis + DotBelow + GraphemeJoiner;

        private static int GlyphOf(char character) => Latin.GlyphOf((char)('A' + Characters.IndexOf(character)));

        private static readonly byte[] Data = SyntheticCharacterMap.With(Source, null, [.. Characters.Select(character => ((int)character, GlyphOf(character)))]);

        private static readonly Typeface Face = TypefaceFixtures.FromBytes(Data);

        [Theory]
        [InlineData(Shin + Qamats + ShinDot, Shin + ShinDot + Qamats)] // the canonical order has the vowel before the dot that is a part of the letter
        [InlineData(Shin + ShinDot + Qamats, Shin + ShinDot + Qamats)]
        [InlineData(Shin + Sheva + Dagesh, Shin + Dagesh + Sheva)]
        [InlineData(Shin + Qamats + Dagesh + ShinDot, Shin + ShinDot + Dagesh + Qamats)]
        [InlineData(Shin + Meteg + Qamats, Shin + Qamats + Meteg)]
        [InlineData(Shin + Hiriq + Patah + Meteg, Shin + Patah + Meteg + Hiriq)] // the lamed of Jerusalem in the Bible: the meteg stands between the two vowels
        [InlineData(Shin + Patah + Meteg + Sheva, Shin + Patah + Meteg + Sheva)]
        public void HebrewPoints_GoFromTheLetterOutwards(string text, string expected)
        {
            Assert.Equal(expected, Drawn(text));
        }

        [Theory]
        [InlineData(Beh + Fatha + Shadda, Beh + Shadda + Fatha)] // the vowel is written on the shadda
        [InlineData(Beh + Fatha + HamzaAbove, Beh + HamzaAbove + Fatha)] // the hamza makes another letter of the one under it (UTR #53)
        [InlineData(Beh + HamzaAbove + Shadda + HamzaBelow, Beh + HamzaBelow + HamzaAbove + Shadda)]
        [InlineData(Beh + DotBelow + HamzaBelow, Beh + DotBelow + HamzaBelow)] // of one class, and only what is at the head of its class moves
        public void ArabicVowels_ComeAfterWhatBelongsToTheLetter(string text, string expected)
        {
            Assert.Equal(expected, Drawn(text));
        }

        [Theory]
        [InlineData("q" + Macron + DotBelow, "q" + DotBelow + Macron)]
        [InlineData("q" + Macron + Diaeresis, "q" + Macron + Diaeresis)] // which of the two is over the other one has a meaning
        [InlineData("q" + Diaeresis + Macron, "q" + Diaeresis + Macron)]
        [InlineData(Shin + Qamats + Shin + ShinDot, Shin + Qamats + Shin + ShinDot)]
        [InlineData(Macron + DotBelow + "q", DotBelow + Macron + "q")] // marks without a letter
        public void MarksOfOtherScripts_AreInCanonicalOrder(string text, string expected)
        {
            Assert.Equal(expected, Drawn(text));
        }

        [Fact]
        public void NothingMovesPastAGraphemeJoiner()
        {
            // An editor of the Bible puts one between two marks to keep their order (The Unicode Standard, section 23.2).
            Assert.Equal(Shin + Qamats + ShinDot, Drawn(Shin + Qamats + GraphemeJoiner + ShinDot).Replace(GraphemeJoiner, ""));
        }

        [Fact]
        public void EveryGlyph_KeepsThePlaceOfItsCharacterInTheText()
        {
            Assert.Equal([(GlyphOf(Shin[0]), 0, 1), (GlyphOf(ShinDot[0]), 2, 1), (GlyphOf(Qamats[0]), 1, 1)], Glyphs(Face, Shin + Qamats + ShinDot));
        }

        [Theory]
        [InlineData(Shin + Qamats + ShinDot)]
        [InlineData(Shin + ShinDot + Qamats)]
        public void ALetterThatIsOneGlyphWithItsDot_TellsTheVowelBetweenThemToo(string text)
        {
            // The rule names the dot right after the letter, where it stands in only one of the two texts.
            const string composed = "Q";
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(Data, "GSUB", SyntheticGpos.Table("latn", ("liga", SyntheticGpos.Ligature(GlyphOf(Shin[0]), GlyphOf(ShinDot[0]), Latin.GlyphOf(composed[0]))))));
            var dot = text.IndexOf(ShinDot[0]);

            Assert.Equal([(Latin.GlyphOf(composed[0]), 0, dot + 1), (GlyphOf(Qamats[0]), text.IndexOf(Qamats[0]), dot == 1 ? 1 : 0)], Glyphs(face, text));
        }

        [Fact]
        public void AMarkThatALigaturePassesOver_StandsForNoTextOfItsOwn()
        {
            // The vowel of the lam in a lam-alef: the ligature's stretch of the text has it already, and what reads the text back from the glyphs would find it twice.
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(
                HostileFonts.WithTable(Data, "GSUB", SyntheticGpos.Table("latn", ("liga", SyntheticGpos.Ligature(Latin.GlyphOf('T'), Latin.GlyphOf('o'), Latin.GlyphOf('Q'), SyntheticGpos.IgnoreMarks)))), "GDEF", SyntheticGpos.Marks([GlyphOf(Fatha[0])], GlyphOf(Fatha[0]))));
            var vowel = GlyphOf(Fatha[0]);

            Assert.Equal([(Latin.GlyphOf('Q'), 0, 3), (vowel, 1, 0), (Latin.GlyphOf('n'), 3, 1), (vowel, 4, 1)], Glyphs(face, "T" + Fatha + "on" + Fatha));
            Assert.Equal([(Latin.GlyphOf('Q'), 0, 2), (vowel, 2, 1)], Glyphs(face, "To" + Fatha));
        }

        /// <summary>The characters of a text in the order in which their glyphs come.</summary>
        private static string Drawn(string text) => string.Concat(Face.ShapeGlyphs(text, ShapeSettings.Default).Select(glyph => glyph.GlyphIndex == Latin.GlyphOf('q') ? 'q' : Characters.Single(character => GlyphOf(character) == glyph.GlyphIndex)));

        private static (int Glyph, int Start, int Length)[] Glyphs(Typeface face, string text) => [.. face.ShapeGlyphs(text, ShapeSettings.Default).Select(glyph => (glyph.GlyphIndex, glyph.ClusterStart, glyph.ClusterLength))];
    }
}

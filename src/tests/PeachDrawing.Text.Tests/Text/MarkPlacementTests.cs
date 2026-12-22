using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Tests.Hinting;
using PeachDrawing.Text.Tests.TestSupport;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// Where marks are drawn: over the letter they belong to, whatever else of the letter or of the other marks changes, in both directions of the text. The expected places
    /// are what HarfBuzz makes of such tables. The font is the bundled one with "x" and "y" declared to be marks, because marks with a width of their own, as fonts with
    /// one width for all glyphs have them, show what the bundled accents, which have none, cannot.
    /// </summary>
    public class MarkPlacementTests
    {
        /// <summary>Where the points of the marks bring them to, counted from the left of the letter.</summary>
        private const double X = 300 - 100, Y = 300 - 50, Up = 500;

        private static readonly Typeface Source = TypefaceFixtures.Shared(BundledFonts.Ttf);

        private static readonly ShapeSettings Reversed = ShapeSettings.Default with { ReverseForDisplay = true };

        private static int Glyph(char c) => Source.GlyphOf(c);

        private static double Width(char c) => Source.AdvanceOf(Glyph(c));

        /// <summary>Both marks over the letter "T".</summary>
        private static SyntheticGpos.Lookup OverLetter => SyntheticGpos.Anchors((Glyph('T'), 300, 500), overMark: false, (Glyph('x'), 100, 0), (Glyph('y'), 50, 0));

        private static Typeface Font(params (string Tag, SyntheticGpos.Lookup? Lookup)[] features) => TypefaceFixtures.FromBytes(Data(features));

        private static byte[] Data(params (string Tag, SyntheticGpos.Lookup? Lookup)[] features)
        {
            var font = HostileFonts.WithTable(File.ReadAllBytes(BundledFonts.Ttf), "GPOS", SyntheticGpos.Table("latn", features));
            return HostileFonts.WithTable(font, "GDEF", SyntheticGpos.Marks([Glyph('x'), Glyph('y')], Glyph('x')));
        }

        [Fact]
        public void EveryMarkOfALetter_StandsOverTheLetter_AndTakesNoRoom()
        {
            // The lookup has no flag to pass over marks, and the search for the letter passes over them all the same.
            Assert.Equal([(0, 0), (X, Up), (Y, Up), (Width('T'), 0)], SyntheticGpos.Places(Font(("mark", OverLetter)), "Txyo"));
            Assert.Equal([(0, 0), (Y, Up), (X, Up), (Width('T'), 0)], SyntheticGpos.Places(Font(("mark", OverLetter)), "Tyxo"));
        }

        [Fact]
        public void AMarkOfTheNextLetter_IsNotOverThisOne()
        {
            var places = SyntheticGpos.Places(Font(("mark", OverLetter)), "ToxTy");
            double second = Width('T') + Width('o');

            // "o" has no point for a mark, so its mark is drawn back over it, at the end of its width.
            Assert.Equal([(0, 0), (Width('T'), 0), (second - Width('x'), 0), (second, 0), (second + Y, Up)], places);
        }

        /// <summary>A lam-alef is one glyph with a place for the vowel of the lam and another one for that of the alef.</summary>
        [Fact]
        public void TheMarksOfTwoLettersInALigature_DoNotStandOnEachOther()
        {
            var overMark = SyntheticGpos.Anchors((Glyph('x'), 100, 400), overMark: true, (Glyph('y'), 50, 0));
            var ligature = SyntheticGpos.Ligature(Glyph('T'), Glyph('o'), Glyph('Q'), SyntheticGpos.IgnoreMarks);
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(Data(("mkmk", overMark)), "GSUB", SyntheticGpos.Table("latn", ("liga", ligature))));

            // The ligature has no points here, so the first mark is drawn at the end of it, and the second one there as well or on the first one.
            var first = Width('Q') - Width('x');
            Assert.Equal([(0, 0), (first, 0), (first + 100 - 50, 400)], SyntheticGpos.Places(face, "Txyo"));
            Assert.Equal([(0, 0), (first, 0), (first + 100 - 50, 400)], SyntheticGpos.Places(face, "Toxy"));
            Assert.Equal([(0, 0), (first, 0), (Width('Q') - Width('y'), 0)], SyntheticGpos.Places(face, "Txoy"));
        }

        /// <summary>A font may give its marks no width with a lookup of its own, after the one that places them (DejaVu Sans Mono does).</summary>
        [Fact]
        public void AWidthThatALaterLookupTakesFromAMark_LeavesTheNextMarkInPlace()
        {
            var face = Font(("mark", OverLetter), ("mark", SyntheticGpos.Single(Glyph('x'), 0, -(int)Width('x'))));
            Assert.Equal([(0, 0), (X, Up), (Y, Up), (Width('T'), 0)], SyntheticGpos.Places(face, "Txyo"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheMarksOfALetter_GoWithIt_WhenALaterLookupMovesOrWidensIt(bool oneOverTheOther)
        {
            const int moved = 30, wider = -50, kerned = -40;
            var second = oneOverTheOther ? SyntheticGpos.Anchors((Glyph('x'), 120, 200), overMark: true, (Glyph('y'), 50, 0)) : null;
            var face = Font(
                ("mark", OverLetter), ("mkmk", second), ("kern", SyntheticGpos.Single(Glyph('T'), moved, wider)),
                ("kern", SyntheticGpos.Pair(Glyph('T'), Glyph('o'), kerned, flag: SyntheticGpos.IgnoreMarks)));

            var y = oneOverTheOther ? (moved + X + 120 - 50, Up + 200) : (moved + Y, Up);
            Assert.Equal([(moved, 0), (moved + X, Up), y, (Width('T') + wider + kerned, 0)], SyntheticGpos.Places(face, "Txyo"));
        }

        [Fact]
        public void ARunThatIsDrawnFromTheRight_KeepsTheMarksOverTheirLetters()
        {
            // "oTxy" is drawn as y, x, T, o, and the marks have no width in it either.
            var places = SyntheticGpos.Places(Font(("mark", OverLetter)), "oTxy", Reversed);
            Assert.Equal([(Y, Up), (X, Up), (0, 0), (Width('T'), 0)], places);
        }

        [Fact]
        public void APlacement_MovesAGlyphToTheSameSide_InBothDirections()
        {
            const int right = 30;
            var face = Font(("mark", OverLetter), ("kern", SyntheticGpos.Single(Glyph('T'), right, 0)));
            Assert.Equal([(0, 0), (Width('o') + right, 0), (Width('o') + right + X, Up)], SyntheticGpos.Places(face, "oTx"));
            Assert.Equal([(right + X, Up), (right, 0), (Width('T'), 0)], SyntheticGpos.Places(face, "oTx", Reversed));
        }

        /// <summary>
        /// Without a point to stand on, a mark keeps its place in the glyph's own box. That box ends where the letter ends when the mark comes after it, and begins where the
        /// letter begins when the text runs from the right and the mark is drawn first.
        /// </summary>
        [Fact]
        public void AMarkWithoutAnAnchor_IsDrawnAtTheEndOfItsLetter()
        {
            var face = Font(("mark", null));
            Assert.Equal([(0, 0), (Width('T') - Width('x'), 0), (Width('T'), 0)], SyntheticGpos.Places(face, "Txo"));
            Assert.Equal([(0, 0), (0, 0), (Width('T'), 0)], SyntheticGpos.Places(face, "oTx", Reversed));
        }
    }
}

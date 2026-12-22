using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using PeachPDF.Tests.TestSupport;
using System.Globalization;
using System.Text;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// A letter that a text writes with its accents after it, an "s" and a caron, is drawn with the glyph of the accented letter where the font has one. Many text fonts have the
    /// accented letters and no accents, and would draw such a letter without them. The expected glyphs are those HarfBuzz gives for the same fonts.
    /// </summary>
    public class ComposedLettersTests
    {
        private static readonly byte[] Source = File.ReadAllBytes(BundledFonts.Ttf);

        /// <summary>A font with accented letters and accents.</summary>
        private static readonly Typeface Whole = TypefaceFixtures.Shared(BundledFonts.Ttf);

        /// <summary>The same font without a glyph for any accent.</summary>
        private static readonly Typeface WithoutMarks =
            TypefaceFixtures.FromBytes(SyntheticCharacterMap.Without(Source, rune => Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark));

        private static (int Glyph, int Start, int Length)[] Glyphs(Typeface face, string text, ShapeSettings? settings = null) =>
            [.. face.ShapeGlyphs(text, settings ?? ShapeSettings.Default).Select(glyph => (glyph.GlyphIndex, glyph.ClusterStart, glyph.ClusterLength))];

        [Theory]
        [InlineData("s\u030C", 'š')]
        [InlineData("Z\u030C", 'Ž')]
        [InlineData("e\u0301", 'é')]
        [InlineData("и\u0306", 'й')]
        public void ALetterAndItsAccent_AreTheGlyphOfTheAccentedLetter(string text, char composed)
        {
            foreach (var face in new[] { Whole, WithoutMarks })
            {
                int glyph = face.GlyphOf(composed);
                Assert.NotEqual(0, glyph);
                Assert.Equal([(face.GlyphOf('a'), 0, 1), (glyph, 1, 2), (face.GlyphOf('o'), 3, 1)], Glyphs(face, "a" + text + "o"));
            }
        }

        [Fact]
        public void AComposedLetter_IsKernedAndMeasuredLikeTheOneOfASingleCharacter()
        {
            Assert.Equal(Shaper.Shape(Whole, "ToŠAV", ShapeSettings.Default).Advance, Shaper.Shape(Whole, "ToS\u030CAV", ShapeSettings.Default).Advance);
        }

        [Theory]
        [InlineData("e\u0323\u0302")]
        [InlineData("e\u0302\u0323")] // the same letter, with its marks in the other order
        public void TheOrderOfTheMarks_MakesNoDifference(string text)
        {
            Assert.Equal([(Whole.GlyphOf('ệ'), 0, 3)], Glyphs(Whole, text));

            // A font that has the letter with one of the marks only: "x" stands for it here, because this font takes its own "ẹ" apart again when another mark follows.
            var partly = TypefaceFixtures.FromBytes(SyntheticCharacterMap.With(Source, rune => rune.Value == 'ệ', ('ẹ', Whole.GlyphOf('x'))));
            Assert.Equal([partly.GlyphOf('x'), partly.GlyphOf('\u0302')], Glyphs(partly, text).Select(glyph => glyph.Glyph));
        }

        [Fact]
        public void AMarkBehindAnotherOfItsKind_StaysWhereItIs()
        {
            // The double acute stands between the letter and the acute, on the same side of the letter: é and a double acute would be another text.
            var glyphs = Whole.ShapeGlyphs("e\u030B\u0301", ShapeSettings.Default);
            Assert.Equal(3, glyphs.Count);
            Assert.Equal(Whole.GlyphOf('e'), glyphs[0].GlyphIndex);
        }

        [Fact]
        public void WhatTheFontHasNoAccentedLetterFor_KeepsItsAccent()
        {
            Assert.Equal(Whole.GlyphOf('q'), Whole.ShapeGlyphs("q\u0301", ShapeSettings.Default)[0].GlyphIndex);
            Assert.Equal(2, Whole.ShapeGlyphs("q\u0301", ShapeSettings.Default).Count);

            var without = TypefaceFixtures.FromBytes(SyntheticCharacterMap.Without(Source, rune => rune.Value == 'š'));
            Assert.Equal(without.GlyphOf('s'), without.ShapeGlyphs("s\u030C", ShapeSettings.Default)[0].GlyphIndex);
            Assert.Equal(2, without.ShapeGlyphs("s\u030C", ShapeSettings.Default).Count);
        }

        [Fact]
        public void AHangulSyllableInItsParts_IsTheGlyphOfTheSyllable()
        {
            var face = TypefaceFixtures.FromBytes(SyntheticCharacterMap.With(Source, null,
                (0x1112, Whole.GlyphOf('a')), (0x1161, Whole.GlyphOf('b')), (0x11AB, Whole.GlyphOf('c')), ('하', Whole.GlyphOf('x')), ('한', Whole.GlyphOf('y'))));

            Assert.Equal([(face.GlyphOf('한'), 0, 3), (face.GlyphOf('하'), 3, 2)], Glyphs(face, "\u1112\u1161\u11AB\u1112\u1161"));
        }

        [Fact]
        public void TheLettersAfterAComposedOne_KeepTheirJoiningForms()
        {
            // Alef with a hamza above, then beh and yeh: beh has its form for the beginning of a word and yeh the one for the end.
            const string text = "\u0627\u0654\u0628\u064A";
            var arabic = TypefaceFixtures.Shared(BundledFonts.Arabic);
            int composed = arabic.GlyphOf('1');
            var face = TypefaceFixtures.FromBytes(SyntheticCharacterMap.With(File.ReadAllBytes(BundledFonts.Arabic), null, (0x0623, composed)));

            var word = Glyphs(face, text, Joined(text));
            var rest = Glyphs(face, text[2..], Joined(text[2..]));
            Assert.Equal([(composed, 0, 2), .. rest.Select(glyph => (glyph.Glyph, glyph.Start + 2, glyph.Length))], word);
            Assert.NotEqual(face.GlyphOf('\u0628'), rest[0].Glyph);

            static ShapeSettings Joined(string text) => ShapeSettings.Default with { ScriptTag = "arab", JoiningForms = ArabicJoining.Resolve([.. text.EnumerateRunes().Select(rune => rune.Value)]) };
        }
    }
}

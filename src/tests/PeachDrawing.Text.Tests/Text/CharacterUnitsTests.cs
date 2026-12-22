using PeachDrawing.Text.Internal.Text;
using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// Which glyphs end a character as a reader sees it. Letter spacing goes after those (CSS Text 3 section 8.2 adds it between typographic character units), so that an
    /// accent with a glyph of its own stays on its letter and the letter is spaced once.
    /// </summary>
    public class CharacterUnitsTests
    {
        private static readonly Typeface Source = TypefaceFixtures.Shared(BundledFonts.Ttf);

        private static bool[] Ends(IReadOnlyList<PlacedGlyph> glyphs) => [.. glyphs.Select(glyph => glyph.EndsUnit)];

        /// <summary>The same for glyphs that stand for the given parts of a text.</summary>
        private static bool[] Ends(string text, params (int Start, int Length)[] clusters)
        {
            List<PlacedGlyph> glyphs = [.. clusters.Select(cluster => new PlacedGlyph(1, cluster.Start, cluster.Length))];
            CharacterUnits.Mark(glyphs, text);
            return Ends(glyphs);
        }

        [Fact]
        public void EveryGlyphOfPlainText_EndsACharacter()
        {
            var run = Shaper.Shape(Source, "Wave, fi 12", ShapeSettings.Default);
            Assert.All(run.Glyphs, glyph => Assert.True(glyph.EndsUnit));
            Assert.Equal(run.Glyphs.Count, run.UnitCount);
        }

        [Fact]
        public void AnAccent_EndsTheCharacterOfItsLetter()
        {
            var run = Shaper.Shape(Source, "aq\u0301q\u0323\u0301x", ShapeSettings.Default);
            Assert.Equal([true, false, true, false, false, true, true], Ends(run.Glyphs));
            Assert.Equal(4, run.UnitCount);
        }

        [Fact]
        public void InARunThatIsDrawnFromTheRight_TheLetterEndsItsCharacter()
        {
            // "aq'" is drawn as the accent, the q and the a.
            var run = Shaper.Shape(Source, "aq\u0301", ShapeSettings.Default with { ReverseForDisplay = true });
            Assert.Equal([false, true, true], Ends(run.Glyphs));
            Assert.Equal(2, run.UnitCount);
        }

        [Fact]
        public void AMarkOnALigature_BelongsToIt()
        {
            // One glyph for "fi", the accent of the i, and the next letter.
            Assert.Equal([false, true, true], Ends("fi\u0301x", (0, 2), (2, 1), (3, 1)));
        }

        [Fact]
        public void AGlyphThatASubstitutionAdds_BelongsToTheCharacterItCameFrom()
        {
            // The second glyph stands for no characters: it is anchored behind those of the first.
            Assert.Equal([false, true, true], Ends("ab", (0, 1), (1, 0), (1, 1)));
        }

        [Theory]
        [InlineData("\U0001F468\u200D\U0001F469x")] // two people joined into one picture
        [InlineData("\U0001F1F7\U0001F1F8x")]       // a flag, which is two letters
        [InlineData("\u1112\u1161x")]               // a syllable in its parts
        public void TheGlyphsOfOneCharacter_NeedNoMarkBetweenThem(string text)
        {
            List<(int, int)> clusters = [];
            for (var index = 0; index < text.Length; index += clusters[^1].Item2)
                clusters.Add((index, char.IsSurrogatePair(text, index) ? 2 : 1));

            var ends = Ends(text, [.. clusters]);
            Assert.All(ends[..^2], end => Assert.False(end));
            Assert.Equal([true, true], ends[^2..]);
        }
    }
}

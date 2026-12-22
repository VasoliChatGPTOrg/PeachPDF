using PeachDrawing.Text.Unicode;
using System.Text;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>What belongs to a letter, and which fonts can draw it with all of that (CSS Fonts 4 section 5.3 chooses one font for the whole of it).</summary>
    public class CombiningSequencesTests
    {
        private static bool IsSupported(string sequence, string characters) => CombiningSequences.IsSupported(sequence, new HashSet<Rune>(characters.EnumerateRunes()).Contains);

        [Theory]
        [InlineData("sa", 1)]
        [InlineData("s\u030Ca", 2)]
        [InlineData("e\u0323\u0302a", 3)]
        [InlineData("a\u200D\u0301b", 3)]              // a joiner between the two
        [InlineData("\u1112\u1161\u11AB\u1112", 3)]    // a syllable in its parts, and the next one
        [InlineData("\U0001D158\U0001D165\U0001D16Ex", 6)] // characters of two units each
        [InlineData("\u0301\u0301a", 2)]               // marks with no letter
        public void ACharacter_ReachesToTheEndOfItsMarks(string text, int length) => Assert.Equal(length, CombiningSequences.LengthAt(text, 0));

        [Fact]
        public void ThePlace_HasToBeInTheText()
        {
            Assert.Equal(1, CombiningSequences.LengthAt("ab", 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => CombiningSequences.LengthAt("ab", 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => CombiningSequences.LengthAt("ab", -1));
            Assert.Throws<ArgumentNullException>(() => CombiningSequences.LengthAt(null!, 0));
        }

        [Theory]
        [InlineData("s\u030C", 'š')]
        [InlineData("e\u0302\u0323", 'ệ')]
        [InlineData("q\u0301", 'q')]
        [InlineData("e\u030B\u0301", 'e')]
        [InlineData("\u1112\u1161\u11AB", '한')]
        [InlineData("s", 's')]
        public void TheAccentedLetter_IsWhatUnicodeSaysTheMarksMakeOfIt(string sequence, char composed) => Assert.Equal(new Rune(composed), CombiningSequences.Compose(sequence));

        [Fact]
        public void NothingAtAll_IsNoLetter() => Assert.Throws<ArgumentException>(() => CombiningSequences.Compose(default));

        [Theory]
        [InlineData("s\u030C", "s\u030C", true)]
        [InlineData("s\u030C", "š", true)]                 // the accented letter alone will do
        [InlineData("s\u030C", "s", false)]
        [InlineData("s\u030C", "\u030C", false)]
        [InlineData("e\u0302\u0323", "ẹ\u0302", true)]     // the letter with one of them, and the other
        [InlineData("e\u0302\u0323", "ẹ", false)]
        [InlineData("q\u0301", "q\u0301", true)]
        [InlineData("q\u0301", "q", false)]
        [InlineData("a\u200D", "a", true)]                 // what is never drawn needs no glyph
        [InlineData("a\uFE0F", "a", true)]
        [InlineData("", "", true)]
        public void AFontCanDrawALetter_WithItsMarksOrAsTheAccentedOne(string sequence, string characters, bool expected) => Assert.Equal(expected, IsSupported(sequence, characters));

        [Fact]
        public void MoreMarksThanAnyLetterHas_AreLookedAtOneByOne()
        {
            var sequence = "s\u030C" + new string('\u0301', 200);
            Assert.Equal(sequence.Length, CombiningSequences.LengthAt(sequence, 0));
            Assert.Equal(new Rune('š'), CombiningSequences.Compose(sequence));
            Assert.True(IsSupported(sequence, "š\u0301"));
            Assert.False(IsSupported(sequence, "š"));
        }
    }
}

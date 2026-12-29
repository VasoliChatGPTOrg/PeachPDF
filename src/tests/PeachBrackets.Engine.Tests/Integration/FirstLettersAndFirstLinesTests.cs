using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Initials and first lines as books set them: a letter set into the first lines (<c>::first-letter</c> floated, <c>initial-letter</c>) and a first line in small
    /// capitals (<c>::first-line</c>). The requirements are those of css-pseudo-4 sections 2.1 and 2.2 and css-inline-3 section 7; the expected
    /// results were compared with Chromium's print of the same paragraphs. Each case was drawn wrong before.
    /// </summary>
    public class FirstLettersAndFirstLinesTests
    {
        private const string Text = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty";

        private static async Task<CssBox> Lay(string css, string body, int width = 240)
        {
            var (root, _) = await LayoutAsync(Wrap($"<style>body{{margin:0;font:10pt/14pt Arial}}p{{margin:0;width:{width}pt}}{css}</style>{body}"));
            return root;
        }

        private static CssBox Letter(CssBox root) => Assert.Single(Descendants(root), b => b.IsFirstLetterPseudoElement);

        private static List<List<CssRect>> Lines(CssBox p) =>
            Descendants(p).Where(b => !b.IsFloated && !b.IsFirstLetterPseudoElement).SelectMany(b => b.Words).Where(w => w is { IsLineBreak: false, Width: > 0 })
                .GroupBy(w => Math.Round(w.Bottom)).OrderBy(g => g.Key).Select(g => g.OrderBy(w => w.Left).ToList()).ToList();

        private static string Drawn(CssRect word) => word.FirstLineText ?? word.Text!;

        // ---- the letter -----------------------------------------------------------------------------------

        // css-pseudo-4 section 2.2.1: the punctuation before the letter with the spaces in it, a dash among it, and the punctuation after the letter that is no
        // opening one and no dash.
        [Theory]
        [InlineData("— Kada", "— K", "ada")]
        [InlineData("– „Kada", "– „K", "ada")]
        [InlineData("« Kada", "« K", "ada")]
        [InlineData("(1) prvo", "(1)", " prvo")]
        [InlineData("K. Popović", "K.", " Popović")]
        [InlineData("A-dur", "A", "-dur")]
        [InlineData("A(b)", "A", "(b)")]
        [InlineData("„Kada", "„K", "ada")]
        public async Task TheFirstLetterHasItsPunctuation(string text, string letter, string rest)
        {
            var root = await Lay("p::first-letter{color:red}", $"<p id=p>{text}</p>");

            Assert.Equal(letter, Letter(root).Text);
            Assert.Equal(rest, Assert.Single(FindById(root, "p")!.Boxes, b => b is { Text: not null, IsFirstLetterPseudoElement: false }).Text);
        }

        [Fact]
        public async Task PunctuationWithNoLetterDoesNotTakeTheSpaceAfterIt()
        {
            var root = await Lay("p::first-letter{color:red}", "<p id=p>* <b>Kada</b></p>");

            Assert.Equal("*", Letter(root).Text!.Trim());
        }

        // css-pseudo-4 section 2.1.1: the first formatted line of a block that begins with a block is that of the inner one.
        [Fact]
        public async Task TheFirstLetterOfASectionIsThatOfItsFirstParagraph()
        {
            var root = await Lay("section::first-letter{color:red}", $"<section>\n<p id=p>Kada {Text}</p><p>Druga</p></section>");

            Assert.Same(FindById(root, "p"), Letter(root).ParentBox);
        }

        [Fact]
        public async Task ALetterHasTheStyleOfTheInnermostRule_AndIsCutOnce()
        {
            var root = await Lay("section::first-letter{color:rgb(1,1,1)}p::first-letter{color:rgb(2,2,2)}", $"<section><p id=p>Kada {Text}</p></section>");

            Assert.Equal("rgb(2, 2, 2)", Letter(root).Color);
        }

        // CSS 2.1 section 5.12.2: a floated first letter is a block box, whose lines are as high as its line-height says. It was as high as its font.
        [Theory]
        [InlineData("0.8", 24)]
        [InlineData("1", 30)]
        [InlineData("2", 60)]
        public async Task AFloatedLetterIsAsHighAsItsLineHeight(string lineHeight, double height)
        {
            var root = await Lay($"p::first-letter{{float:left;font-size:30pt;line-height:{lineHeight}}}", $"<p id=p>Kada {Text}</p>");
            var letter = Letter(root);

            Assert.Equal(height, letter.ActualBottom - letter.Location.Y, 1);
        }

        // css-pseudo-4 section 2.1: a float is not on the first line, so a floated letter is not in its style.
        [Fact]
        public async Task AFloatedLetterIsNotInTheStyleOfTheFirstLine()
        {
            var root = await Lay("p::first-line{color:blue;font-size:8pt}p::first-letter{float:left;font-size:30pt;color:red}", $"<p id=p>Kada {Text}</p>");

            var letter = Letter(root);
            Assert.All(letter.Words, w => Assert.Null(w.FirstLineStyle));
            Assert.All(Lines(FindById(root, "p")!)[0], w => Assert.NotNull(w.FirstLineStyle));
        }

        // css-inline-3 section 7 (initial-letter: 3 1): the letter rises over the first line, and the text of the block is lowered to make room for it.
        [Fact]
        public async Task ARaisedInitialStaysInItsOwnParagraph()
        {
            var root = await Lay("p{padding-top:3pt}.r::first-letter{initial-letter:3 1}", $"<p id=plain>before</p><p id=p class=r>Kada {Text}</p>");
            var p = FindById(root, "p")!;
            var letter = Letter(root);
            var capTop = letter.Words[0].Top + letter.ActualFont.Ascent - letter.ActualFont.CapHeightEm!.Value * letter.GetEmHeight();

            // Two lines above the first one, which would begin at the top padding.
            var plain = FindById(root, "plain")!;
            Assert.Equal(28 + Lines(plain)[0][0].Top - plain.Location.Y, Lines(p)[0][0].Top - p.Location.Y, 1);
            Assert.InRange(capTop, p.Location.Y + 3, p.Location.Y + 3 + 14);
            // Only the first line is beside it.
            Assert.Equal(p.Location.X, Lines(p)[1][0].Left, 1);
        }

        // ---- the first line -------------------------------------------------------------------------------

        // css-fonts-4 section 6.10: small capitals of a font that has none are drawn as smaller capitals, on a first line as anywhere else.
        [Fact]
        public async Task AFirstLineInSmallCapitalsIsDrawnInThem_AndTheOtherLinesAreNot()
        {
            var root = await Lay("p::first-line{font-variant:small-caps}", $"<p id=p>Kada Noć <em>nežna</em> {Text}</p>");
            var lines = Lines(FindById(root, "p")!);
            var plainSize = lines[1][0].OwnerBox.ActualFont.Size;

            Assert.Equal("K ADA N OĆ NEŽNA ONE TWO", string.Join(' ', lines[0].Take(7).Select(Drawn)));
            Assert.Equal(plainSize, SizeOf(lines[0][0]), 3);
            Assert.All(lines[0].Skip(1).Take(1).Concat(lines[0].Skip(4)), w => Assert.Equal(plainSize * CssBox.SmallCapsFontScale, SizeOf(w), 3));

            Assert.All(lines.Skip(1).SelectMany(l => l), w =>
            {
                Assert.Null(w.FirstLineText);
                Assert.Equal(plainSize, SizeOf(w), 3);
            });

            // No letter lost or doubled where the words were cut and put together.
            Assert.Equal(("KadaNoćnežna" + Text.Replace(" ", "")).ToLowerInvariant(), string.Concat(lines.SelectMany(l => l).Select(Drawn)).ToLowerInvariant());
        }

        private static double SizeOf(CssRect word) => CssBox.ResolveWordFont(word, word.FirstLineStyle ?? word.OwnerBox).Size;

        // A word that begins on the first line and does not fit goes to the next one whole, in one piece, as it was before it was cut.
        [Fact]
        public async Task AWordThatDoesNotStayOnTheFirstLineIsWholeAgain()
        {
            var root = await Lay("p::first-line{font-variant:small-caps}", "<p id=p>Aa Bb McDonald McDonald McDonald McDonald</p>", width: 60);
            var lines = Lines(FindById(root, "p")!);

            Assert.True(lines[0].Count > 2);
            Assert.All(lines.Skip(1).SelectMany(l => l), w => Assert.Equal("McDonald", Drawn(w)));
        }

        [Fact]
        public async Task ASecondLayoutGivesTheSameLines()
        {
            const string html = "<style>body{margin:0;font:10pt/14pt Arial}p{margin:0;width:120pt}p::first-line{font-variant:small-caps}</style><p id=p>Kada McDonald " + Text + "</p>";
            List<string>? before = null;
            var (root, _) = await LayoutAsync(Wrap(html), after: async (laidOut, container, canvas) =>
            {
                before = Drawing(laidOut);
                await container.PerformLayout(canvas);
            });

            Assert.Equal(before!, Drawing(root));

            static List<string> Drawing(CssBox root) => Lines(FindById(root, "p")!).Select(l => string.Join(' ', l.Select(Drawn))).ToList();
        }

        // css-text-3 section 6.1: a hyphenated word is drawn on both lines as the lines are. Its first part lost the style of the first line, and the words
        // after it kept that style on the lines below.
        [Fact]
        public async Task AWordHyphenatedAtTheEndOfTheFirstLineIsInItsStyle()
        {
            var root = await Lay("p{hyphens:manual}p::first-line{font-size:12pt;font-variant:small-caps}", "<p id=p>aaaa mani&shy;fes&shy;ta&shy;tion and more words after it</p>", width: 90);
            var lines = Lines(FindById(root, "p")!);

            Assert.Equal("MANIFESTA-", Drawn(lines[0][^1]));
            Assert.All(lines[0], w => Assert.Equal(12 * CssBox.SmallCapsFontScale, SizeOf(w), 2));
            Assert.Equal("tion", Drawn(lines[1][0]));
            Assert.All(lines.Skip(1).SelectMany(l => l), w => Assert.Equal(10, SizeOf(w), 2));
        }

        // CSS Text 3 section 5.2: a word broken anywhere is broken where it fits as it is drawn. It was measured in lower case.
        [Fact]
        public async Task AWordBrokenToFitAFirstLineInCapitalsFitsIt()
        {
            var root = await Lay("p{overflow-wrap:anywhere}p::first-line{text-transform:uppercase}", "<p id=p>predstavništvonajdužerečiikada</p>", width: 80);
            var p = FindById(root, "p")!;

            Assert.All(Lines(p), line => Assert.True(line[^1].Right <= p.Location.X + 80.1));
        }

        // CSS 2.1 section 5.12.1: an inline element inherits from the first line it is on. A size relative to it was taken of the element's own size.
        [Fact]
        public async Task ASizeRelativeToTheFirstLineIsNotAppliedTwice()
        {
            var root = await Lay("p::first-line{font-size:12pt}em{font-size:150%}b{font-size:.5em}", $"<p id=p><em>big<b>small</b></em> {Text}</p>");
            var words = Descendants(FindById(root, "p")!).SelectMany(b => b.Words).ToList();

            Assert.Equal(18, SizeOf(words.Single(w => w.Text == "big")), 2);
            Assert.Equal(9, SizeOf(words.Single(w => w.Text == "small")), 2);
        }

        // css-pseudo-4 section 2.1.1, as for the letter above. What the rules of the outer and of the inner block both declare is as the inner one says.
        [Fact]
        public async Task TheFirstLineOfASectionIsThatOfItsFirstParagraph()
        {
            var root = await Lay("section::first-line{color:rgb(1,1,1);font-size:12pt}p::first-line{color:rgb(2,2,2)}", $"<section>\n<p id=p>Kada {Text}</p><p id=q>Kada {Text}</p></section>");

            var first = Lines(FindById(root, "p")!);
            Assert.All(first[0], w => Assert.Equal(12, SizeOf(w), 2));
            Assert.All(first[0], w => Assert.Equal("rgb(2, 2, 2)", w.FirstLineStyle!.Color));
            Assert.All(first.Skip(1).SelectMany(l => l), w => Assert.Null(w.FirstLineStyle));
            Assert.All(Lines(FindById(root, "q")!)[0], w => Assert.Equal(10, SizeOf(w), 2));
        }

        [Fact]
        public async Task TheTextASectionBeginsWithIsItsFirstLine()
        {
            var root = await Lay("section::first-line{font-size:12pt}", $"<section id=s style='width:240pt'>Kada {Text}<p id=p>Kada {Text}</p></section>");

            Assert.All(Lines(FindById(root, "s")!)[0], w => Assert.Equal(12, SizeOf(w), 2));
            Assert.All(Lines(FindById(root, "p")!)[0], w => Assert.Equal(10, SizeOf(w), 2));
        }
    }
}

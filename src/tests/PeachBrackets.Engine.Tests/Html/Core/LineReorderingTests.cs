using PeachBrackets.Css;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Html.Core
{
    /// <summary>
    /// Where the parts of a line that holds text of both directions stand (UAX #9 rules N1, N2, W7 and L2, CSS Writing Modes 4 section 2, CSS 2.1 section 8.6). As in the examples of UAX #9, a capital
    /// letter of these tests is a letter of a right-to-left script, a Hebrew one, and a picture shows the line as it is seen, from its left to its right, with as many spaces in it as the room between
    /// two words is wide. Every expected line is the one Chromium lays out.
    /// </summary>
    public class LineReorderingTests
    {
        [Theory]
        // The space between two runs stands at the end of the one it follows, not at the end of the one it is written in.
        [InlineData("rtl", "AB abc de CD", "DC abc de BA")]
        [InlineData("ltr", "ab AB CD cd", "ab DC BA cd")]
        [InlineData("rtl", "abc de AB", "BA abc de")]
        // A space next to a number is of the level of the paragraph, so the number and the Latin word are two runs, and so are two numbers.
        [InlineData("rtl", "AB 17 abc CD", "DC abc 17 BA")]
        [InlineData("rtl", "17 abc", "abc 17")]
        [InlineData("rtl", "AB 17 18 CD", "DC 18 17 BA")]
        // After a Latin word a number belongs to it.
        [InlineData("rtl", "AB abc 17 de CD", "DC abc 17 de BA")]
        [InlineData("ltr", "ab AB 17 cd", "ab 17 BA cd")]
        public async Task AMixedLine_IsSeenInTheOrderOfItsLevels(string direction, string text, string seen)
        {
            Assert.Equal(seen, (await LayOutAsync($"<p id='p' dir='{direction}'>{text}</p>")).Seen());
        }

        [Theory]
        // To the text around it an isolate is one neutral character: two names next to each other keep the order of the paragraph.
        [InlineData("rtl", "AB <bdi>abc</bdi> <bdi>de</bdi> CD", "DC de abc BA")]
        [InlineData("rtl", "AB <span dir='ltr'>abc</span> de CD", "DC de abc BA")]
        [InlineData("rtl", "AB <bdi>abc</bdi><bdi>de</bdi> CD", "DC deabc BA")]
        [InlineData("ltr", "ab AB <bdi>CD</bdi> cd", "ab BA DC cd")]
        [InlineData("ltr", "ab <bdi>AB</bdi> <bdi>CD</bdi> cd", "ab BA DC cd")]
        // So it is where the line begins or ends with one, and in a line that has letters of no other direction.
        [InlineData("rtl", "<bdi>ab</bdi> cd <bdi>ef</bdi>", "ef cd ab")]
        [InlineData("rtl", "<bdi>ab</bdi> <bdi>cd</bdi> 17", "17 cd ab")]
        [InlineData("ltr", "ab <span dir='rtl'><bdi>cd</bdi> <bdi>ef</bdi></span> gh", "ab ef cd gh")]
        [InlineData("rtl", "AB <bdi>a</bdi><bdi>b</bdi><bdi>c</bdi><bdi>d</bdi> CD", "DC dcba BA")]
        [InlineData("rtl", "AB <bdo dir='rtl'>ab cd</bdo> ef CD", "DC ef dc ba BA")]
        // An embedding is not.
        [InlineData("rtl", "AB <span style='unicode-bidi:embed;direction:ltr'>abc</span> de CD", "DC abc de BA")]
        [InlineData("rtl", "AB abc <span style='unicode-bidi:embed;direction:ltr'>de</span> CD", "DC abc de BA")]
        public async Task AnIsolate_StandsApartFromTheTextBesideIt(string direction, string text, string seen)
        {
            Assert.Equal(seen, (await LayOutAsync($"<p id='p' dir='{direction}'>{text}</p>")).Seen());
        }

        [Theory]
        // The left padding stands at the word that is seen furthest left and the right one at the word furthest right, whichever comes first in the text.
        [InlineData("rtl", "AB <i>abc CD</i> EF", "FE  DC abc   BA")]
        [InlineData("rtl", "AB <i>CD EF</i> abc", "abc  FE DC   BA")]
        [InlineData("rtl", "<i>AB</i> CD", "DC  BA  ")]
        [InlineData("ltr", "ab <i>AB cd</i> ef", "ab  BA cd   ef")]
        [InlineData("ltr", "ab <i>AB</i> CD ef", "ab DC  BA   ef")]
        public async Task ThePaddingOfAnInlineBox_IsOnTheSidesItIsSeenOn(string direction, string text, string seen)
        {
            // As wide as two spaces and as one.
            var space = (await LayOutAsync("<p id='p'>a b</p>")).Space;
            var line = await LayOutAsync($"<style>i {{ padding: 0 {Points(2 * space)} 0 {Points(space)} }}</style><p id='p' dir='{direction}'>{text}</p>");

            Assert.Equal(seen, line.Seen());
        }

        [Theory]
        // An image, a drawing, a formula, an inline-block, -table, -grid and -flex are one neutral character each.
        [InlineData("rtl", "AB {0} CD", "DC ## BA")]
        [InlineData("rtl", "AB{0}CD", "DC##BA")]
        [InlineData("rtl", "abc {0} de AB", "BA abc ## de")]
        [InlineData("rtl", "AB {0} abc", "abc ## BA")]
        [InlineData("ltr", "ab AB {0} CD cd", "ab DC ## BA cd")]
        [InlineData("ltr", "ab AB {0} cd", "ab BA ## cd")]
        public async Task ABoxInTheLine_StandsWhereANeutralCharacterWould(string direction, string text, string seen)
        {
            string[] boxes =
            [
                "<img style='width:12pt;height:5pt' src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'>",
                "<svg style='width:12pt;height:5pt' viewBox='0 0 2 1'><rect width='2' height='1'/></svg>",
                "<b style='display:inline-block'>##</b>",
                "<b style='display:inline-block'><u style='display:block'>##</u></b>",
                "<b style='display:inline-table'>##</b>",
                "<b style='display:inline-grid'><u>##</u></b>",
                "<b style='display:inline-flex'><u>##</u></b>",
                "<math><mi>x</mi><mo>+</mo><mi>y</mi></math>"
            ];

            foreach (var box in boxes)
                Assert.Equal((box, seen), (box, (await LayOutAsync($"<p id='p' dir='{direction}'>{string.Format(text, box)}</p>")).Seen()));
        }

        [Theory]
        [InlineData("rtl", "AB <b>abc CD</b> EF", "FE DC abc BA")]
        [InlineData("ltr", "ab <b>abc AB</b> CD cd", "ab abc BA DC cd")]
        [InlineData("ltr", "ab AB <b>CD abc</b> cd", "ab BA DC abc cd")]
        [InlineData("rtl", "<b>abc</b> <b>de</b> AB", "BA de abc")]
        public async Task TheWordsOfAnInlineBlock_AreOrderedAmongThemselves(string direction, string text, string seen)
        {
            var line = await LayOutAsync($"<style>b {{ display: inline-block; font-weight: normal }}</style><p id='p' dir='{direction}'>{text}</p>");

            Assert.Equal(seen, line.Seen());
        }

        [Theory]
        [InlineData("AB abc&shy;def", "abc- BA")]
        [InlineData("AB CDE&shy;FGH", "-EDC BA")]
        public async Task AWordCutAtAHyphen_StaysInItsPlace(string text, string seen)
        {
            var line = await LayOutAsync($"<p id='p' dir='rtl' style='width:40pt'>{text}</p>");

            Assert.Equal(seen, line.Seen());
        }

        [Theory]
        [InlineData("leader('.') '17'", "17##BA")]
        [InlineData("leader('.') 'page 128'", "page 128##BA")]
        [InlineData("leader('.') 'CD 17'", "17 DC##BA")]
        [InlineData("'1 ' leader('.') 'abc'", "abc## 1BA")]
        public async Task ALeader_FillsTheLineBetweenTheTextAndThePageNumber(string content, string seen)
        {
            var line = await LayOutAsync($"<style>p::after {{ content: {content} }}</style><p id='p' dir='rtl' style='width:200pt'>AB</p>");

            Assert.Equal(seen, line.Seen());
            Assert.Equal(200, line.End - line.Start, 3);
        }

        [Theory]
        [InlineData("vertical-rl", "center", 40)]
        [InlineData("vertical-rl", "right", 80)]
        [InlineData("sideways-lr", "center", 40)]
        public async Task AColumnIsAligned_WithTheRoomOfItsBoxes(string writingMode, string alignment, double before)
        {
            const string text = "<b style='padding:10pt 0;font-weight:normal'>ab</b> cd";
            var natural = await LayOutAsync($"<p id='p' style='writing-mode:{writingMode}'>{text}</p>");
            var extent = natural.BlockExtent;

            var line = await LayOutAsync($"<p id='p' style='writing-mode:{writingMode};text-align:{alignment};height:{Points(extent + 80)}'>{text}</p>");

            Assert.Equal(before + 10, line.Gaps().First(), 3);
        }

        [Theory]
        [InlineData("ltr", "ab <b>cd</b> ef gh", "ab cd ef gh")]
        [InlineData("rtl", "AB <b>cd</b> EF GH", "HG FE cd BA")]
        [InlineData("ltr", "ab cd<b>ef</b> gh i", "ab cdef gh i")]
        [InlineData("ltr", "ab <i>cd <b>ef</b></i> gh", "ab cd ef gh")]
        public async Task AJustifiedLine_WidensTheSpacesAroundABoxToo(string direction, string text, string seen)
        {
            var line = await LayOutAsync($"<style>b {{ display: inline-block; font-weight: normal }}</style><p id='p' dir='{direction}' style='text-align:justify;text-align-last:justify;width:200pt'>{text}</p>");

            // All of them are equally wide, and the line reaches from one end of the paragraph to the other.
            line.Space = line.Gaps().Max();
            Assert.True(line.Space > 20);
            Assert.Equal(seen, line.Seen());
            Assert.Equal(200, line.End - line.Start, 3);
        }

        [Theory]
        [InlineData("ltr", "row-reverse", "ab efcd gh")]
        [InlineData("rtl", "row", "gh efcd ab")]
        [InlineData("rtl", "row-reverse", "gh cdef ab")]
        public async Task AnInlineFlexBoxFilledFromTheRight_EndsWithItsItems(string direction, string flow, string seen)
        {
            // Without a width of its own it is as wide as its items, and they stay in it.
            var line = await LayOutAsync($"<p id='p' dir='{direction}'>{(direction == "rtl" ? "<bdi>ab</bdi>" : "ab")} <b style='display:inline-flex;flex-direction:{flow}'><u>cd</u><u>ef</u></b> <bdi>gh</bdi></p>");

            Assert.Equal(seen, line.Seen());
        }

        [Theory]
        [InlineData("vertical-rl", "ltr", "to <i>abc</i> hi", "to abc hi")]
        [InlineData("vertical-rl", "ltr", "to <i>abc</i> <u>de</u> hi", "to abc de hi")]
        [InlineData("sideways-lr", "ltr", "to <i>abc</i> hi", "to abc hi")]
        [InlineData("vertical-rl", "rtl", "AB abc de CD", "DC abc de BA")]
        [InlineData("sideways-lr", "rtl", "AB abc de CD", "DC abc de BA")]
        [InlineData("sideways-lr", "rtl", "AB 17 abc CD", "DC abc 17 BA")]
        [InlineData("vertical-rl", "rtl", "abc de AB", "BA abc de")]
        [InlineData("vertical-rl", "ltr", "ab AB <s>CD</s> cd", "ab  DC   BA cd")]
        [InlineData("vertical-rl", "rtl", "AB <s>abc CD</s> EF", "FE  DC abc   BA")]
        // The room of a box at the end of a column is content of the line as well.
        [InlineData("vertical-rl", "ltr", "<s>ab cd</s> ef", " ab cd   ef")]
        [InlineData("vertical-lr", "ltr", "ab <s>cd ef</s>", "ab  cd ef  ")]
        [InlineData("vertical-rl", "rtl", "<s>AB CD</s> EF", "FE  DC BA  ")]
        [InlineData("sideways-lr", "ltr", "<s>ab cd</s> ef", "  ab cd  ef")]
        [InlineData("vertical-rl", "rtl", "AB <b style='display:inline-block'>##</b> CD", "DC ## BA")]
        public async Task InAColumn_TheLineIsTheSame(string writingMode, string direction, string text, string seen)
        {
            var space = (await LayOutAsync("<p id='p'>a b</p>")).Space;
            var line = await LayOutAsync($"<style>s {{ padding: {Points(space)} 0 {Points(2 * space)} }}</style><p id='p' dir='{direction}' style='writing-mode:{writingMode}'>{text}</p>");

            Assert.Equal(seen, line.Seen());
        }

        [Fact]
        public async Task AColumn_EndsWithAWordThatFitsWithoutTheSpaceAfterIt()
        {
            // css-text-3 section 4.1.2: that space is removed there.
            var tall = await LayOutAsync("<p id='p' style='writing-mode:vertical-rl;height:300pt'>ab cd</p>");
            var line = await LayOutAsync($"<p id='p' style='writing-mode:vertical-rl;height:{Points(tall.End - tall.Start + 0.01)}'>ab cd ef</p>");

            Assert.Equal("ab cd", line.Seen());
        }

        [Theory]
        [InlineData("rtl", "AB abc de CD")]
        [InlineData("rtl", "AB 17 abc CD")]
        [InlineData("rtl", "AB <bdi>abc</bdi> <bdi>de</bdi> CD")]
        [InlineData("ltr", "ab AB 17 CD cd")]
        [InlineData("ltr", "ab AB cd")]
        [InlineData("ltr", "ab <span dir='rtl'>AB CD</span> cd")]
        [InlineData("rtl", "AB <span dir='ltr'>ab cd</span> CD")]
        public async Task TheSpacesOfTheText_AreDrawnWhereTheLineHasThem(string direction, string text)
        {
            var line = await LayOutAsync($"<p id='p' dir='{direction}'>{text}</p>");
            var canvas = new TestRecordingGraphics();
            line.Paint(canvas);

            // One in every gap between two words, and none anywhere else.
            var drawn = canvas.DrawStringCalls.Where(static call => call.Text == " ").Select(static call => call.PaintPoint.X + call.Size.Width / 2).Order().ToArray();
            var gaps = line.Words.OrderBy(static word => word.Left).Zip(line.Words.OrderBy(static word => word.Left).Skip(1), static (left, right) => (left.Right, right.Left)).ToArray();
            Assert.Equal(gaps.Length, drawn.Length);
            Assert.All(gaps.Zip(drawn), static pair => Assert.InRange(pair.Second, pair.First.Right, pair.First.Left));
        }

        private static string Points(double length) => FormattableString.Invariant($"{length}pt");

        private static async Task<SeenLine> LayOutAsync(string body)
        {
            var text = new StringBuilder();
            var inTag = false;
            foreach (var c in body)
            {
                inTag = c == '<' || inTag && c != '>';
                text.Append(!inTag && c is >= 'A' and <= 'Z' ? (char)('\u05D0' + (c - 'A')) : c);
            }

            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<style>p {{ font-size: 10pt; font-family: Arial; text-align: left }}</style>{text}"));
            return new SeenLine(LayoutHarness.FindById(root, "p")!, container);
        }

        /// <summary>The first line of a paragraph, or its first column seen from the side it is read from.</summary>
        private sealed class SeenLine
        {
            private readonly bool _isColumn;
            private readonly bool _isTurnedLeft;

            public SeenLine(CssBox block, HtmlContainerInt container)
            {
                Block = block;
                Container = container;
                Space = block.ActualWordSpacing;
                _isColumn = block.WritingMode.Value != WritingMode.HorizontalTb;
                _isTurnedLeft = block.WritingMode.Value == WritingMode.SidewaysLr;

                var words = WordsOf(block).ToList();
                Words = [.. words.Where(word => _isColumn ? Math.Abs(word.Left - words[0].Left) < word.Width / 2 : word.Top < words[0].Top + words[0].Height / 2).OrderBy(StartOf)];
            }

            private CssBox Block { get; }

            public double Space { get; set; }

            private HtmlContainerInt Container { get; }

            public void Paint(TestRecordingGraphics canvas) => FragmentPaintHarness.PaintBox(Container, Block, canvas);

            /// <summary>The words of the line from its left to its right, an image and a drawing among them.</summary>
            public List<CssRect> Words { get; }

            public double Start => !_isColumn ? Block.ClientLeft : _isTurnedLeft ? -Block.ClientBottom : Block.ClientTop;

            public double End => EndOf(Words[^1]);

            public double BlockExtent => Block.ClientBottom - Block.ClientTop;

            /// <summary>The room before every word.</summary>
            public IEnumerable<double> Gaps() => Words.Select((word, i) => StartOf(word) - (i == 0 ? Start : EndOf(Words[i - 1])));

            /// <summary>The line as it is seen, with a space for every space there is room for and number signs for an image and a drawing.</summary>
            public string Seen()
            {
                var line = new StringBuilder();
                foreach (var (word, gap) in Words.Zip(Gaps()))
                {
                    line.Append(' ', SpacesIn(gap)).Append(word is CssRectWord textWord ? DisplayText(textWord) : "##");
                }

                // The room of a box that ends after its last word.
                var ends = Block.LineBoxes[0].Rectangles.Where(static entry => entry.Key.IsInline).Select(entry => _isColumn ? _isTurnedLeft ? -entry.Value.Top : entry.Value.Bottom : entry.Value.Right);
                return line.Append(' ', SpacesIn(ends.Append(End).Max() - End)).ToString();
            }

            private int SpacesIn(double room)
            {
                var spaces = Math.Round(room / Space);
                Assert.Equal(spaces * Space, room, 0.05 * Space);
                return (int)spaces;
            }

            private double StartOf(CssRect word) => !_isColumn ? word.Left : _isTurnedLeft ? -word.Bottom : word.Top;

            private double EndOf(CssRect word) => StartOf(word) + (_isColumn ? word.Height : word.Width);

            private static string DisplayText(CssRectWord word)
            {
                var text = new string([.. word.Text!.Select(static c => c is >= '\u05D0' and <= '\u05EA' ? (char)('A' + (c - '\u05D0')) : c)]);
                return word.DisplayOrderReversed ? new string([.. text.Reverse()]) : text;
            }

            private static IEnumerable<CssRect> WordsOf(CssBox box) =>
                box.Words.Where(static word => word is not CssRectAtomicInline && !word.IsLineBreak && !word.IsSpaces).Concat(box.Boxes.SelectMany(WordsOf));
        }
    }
}

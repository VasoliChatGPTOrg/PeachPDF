using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A box of vertical text with an automatic width is as wide as its lines side by side (CSS Writing Modes 4 section 7.3), whatever places it: a float, an <c>inline-block</c>, a flex item.
    /// The places were measured in Chromium. Protects boxes that were measured as if their text were horizontal and then shrunk towards their right edge, whose text went off the left edge of the
    /// page and was lost.
    /// </summary>
    public class VerticalBoxWidthTests
    {
        private const string Vertical = "writing-mode:vertical-rl;line-height:20pt;font-size:10pt";

        private static async Task<CssBox> LayOut(string body) =>
            (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 400, pageHeight: 600, margin: 30)).Root;

        private static CssRect Word(CssBox root, string text) => LayoutHarness.Descendants(root).SelectMany(box => box.Words).Single(word => word.Text == text);
        private static double Middle(CssRect word) => (word.Left + word.Right) / 2;

        [Theory]
        [InlineData("float:left")]
        [InlineData("display:inline-block")]
        [InlineData("position:absolute")]
        public async Task ABoxWithTextAndBlocksIsAsWideAsItsLines(string style)
        {
            var root = await LayOut($"<div id='c'><div id='a' style='{style};{Vertical}'><b>ab</b><div>cd</div><i>ef</i></div></div>");
            var (container, box) = (LayoutHarness.FindById(root, "c")!, LayoutHarness.FindById(root, "a")!);

            Assert.Equal(container.Location.X, box.Location.X, 1);
            Assert.Equal(60, box.ActualRight - box.Location.X, 1);
            Assert.Equal([50, 30, 10], new[] { "ab", "cd", "ef" }.Select(text => System.Math.Round(Middle(Word(root, text)) - box.Location.X)));
        }

        [Theory]
        [InlineData("display:flex", "")]
        [InlineData("display:flex", "height:60pt")]
        [InlineData("display:flex", "display:inline-block")]
        [InlineData("display:inline-flex", "")]
        [InlineData("display:grid;grid-template-columns:auto 1fr", "")]
        public async Task AnItemIsAsWideAsItsLines(string container, string style)
        {
            var root = await LayOut($"<div id='c' style='{container}'><div id='a' style='{style};{Vertical}'><b>ab</b><div>cd</div><i>ef</i></div><div>x</div></div>");
            var (holder, box) = (LayoutHarness.FindById(root, "c")!, LayoutHarness.FindById(root, "a")!);

            Assert.Equal(holder.Location.X, box.Location.X, 1);
            Assert.Equal(60, box.ActualRight - box.Location.X, 1);
            Assert.Equal(box.ActualRight, Word(root, "x").Left, 1);
            Assert.Equal(box.Location.X + 50, Middle(Word(root, "ab")), 1);
        }

        // A box that contains its floats is as wide as they need, as one of horizontal text is as high (CSS 2.1 section 10.6.7).
        [Theory]
        [InlineData("<div style='float:left'><div>ab</div><div>cd</div></div>", 40)]
        [InlineData("<div style='float:left'><div>ab</div><div>cd</div></div>ef", 40)]
        [InlineData("<div style='float:left;margin:0 5pt'>ab</div>", 30)]
        [InlineData("<div><div style='float:right'><div>ab</div><div>cd</div></div>ef</div>", 40)]
        public async Task ItReachesAsFarAsItsFloats(string content, double width)
        {
            var root = await LayOut($"<div id='c'><div id='a' style='height:100pt;{Vertical}'>{content}</div></div>");
            var box = LayoutHarness.FindById(root, "a")!;

            Assert.Equal(LayoutHarness.FindById(root, "c")!.Location.X, box.Location.X, 1);
            Assert.Equal(width, box.ActualRight - box.Location.X, 1);
        }

        // Its last line is on the baseline of the line it is in, as in horizontal text (CSS 2.1 section 10.8.1); that of a table is its first.
        [Theory]
        [InlineData("display:inline-block", "ab<br>cd", "cd")]
        [InlineData("display:inline-block", "ab<div>cd</div>", "cd")]
        [InlineData("display:inline-block;padding:0 3pt 0 9pt;margin:0 2pt", "ab<br>cd", "cd")]
        [InlineData("display:inline-block;font-size:16pt", "ab<br>cd", "cd")]
        [InlineData("display:inline-table", "ab<div>cd</div>", "ab")]
        public async Task AnAtomicBoxIsOnTheBaselineOfItsLine(string style, string content, string word)
        {
            var root = await LayOut($"<div style='height:200pt;{Vertical}'>xx<span style='{style}'>{content}</span></div>");

            Assert.Equal(Middle(Word(root, "xx")), Middle(Word(root, word)), 0);
        }

        // Without a baseline of its own the middle of the box is on that of the line.
        [Theory]
        [InlineData("overflow:hidden", "ab<br>cd")]
        [InlineData("width:30pt;height:20pt", "")]
        [InlineData("writing-mode:horizontal-tb", "ab<br>cd")]
        public async Task ABoxWithoutABaselineIsCentered(string style, string content)
        {
            var root = await LayOut($"<div style='height:200pt;{Vertical}'>xx<span id='a' style='display:inline-block;{style}'>{content}</span></div>");
            var box = LayoutHarness.FindById(root, "a")!;

            Assert.Equal(Middle(Word(root, "xx")), (box.Location.X + box.ActualRight) / 2, 0);
        }

        // Columns in a vertical box that fits on one page: the box is as wide as its columns beside each other, not as the long strip they were cut from.
        [Fact]
        public async Task ABoxThatHoldsColumnsIsAsWideAsTheyLeaveIt()
        {
            var root = await LayOut($"<div id='c'><div id='a' style='height:100pt;{Vertical}'><div style='columns:2;orphans:1;widows:1'><div>ab</div><div>cd</div><div>ef</div><div>gh</div></div>xy</div></div>");
            var box = LayoutHarness.FindById(root, "a")!;

            Assert.Equal(LayoutHarness.FindById(root, "c")!.Location.X, box.Location.X, 1);
            Assert.Equal(60, box.ActualRight - box.Location.X, 1);
            Assert.Equal(Word(root, "ab").Left, Word(root, "ef").Left, 1);
            Assert.Equal(box.Location.X + 10, Middle(Word(root, "xy")), 1);
        }

        // css-break-3 section 3.3: columns are not balanced to less than what orphans and widows keep together.
        [Theory]
        [InlineData(2, 2, true)]
        [InlineData(1, 1, false)]
        public async Task BalancedColumnsKeepTheLinesOfAParagraphTogether(int orphans, int widows, bool together)
        {
            var root = await LayOut($"<div style='height:100pt;columns:2;orphans:{orphans};widows:{widows};{Vertical}'>ab<br>cd</div>");

            Assert.Equal(together, Word(root, "cd").Left < Word(root, "ab").Left - 5);
        }
    }
}

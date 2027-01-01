using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The room a multi-column container gives its columns, and the height it takes from them (css-multicol-1 sections 2, 3 and 7). The places were measured in
    /// Chromium. The page is 300pt wide with margins of 30pt.
    /// </summary>
    public class MulticolContentBoxTests
    {
        private const string Block = "<div style='height:20pt;break-inside:avoid'></div>";

        private static async Task<CssBox> LayOut(string body)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 300, pageHeight: 400, margin: 30);
            return root;
        }

        private static CssBox Box(CssBox root, string id) => LayoutHarness.FindById(root, id)!;

        /// <summary>With <c>box-sizing: border-box</c> the stated width holds the padding and the border (css-sizing-3 section 3.3): the columns reached over them.</summary>
        [Theory]
        [InlineData("width:200pt;padding:10pt", 10, 80, 110)]
        [InlineData("padding:10pt", 10, 100, 130)]
        [InlineData("width:200pt;padding:0 5pt;border:5pt solid", 10, 80, 110)]
        [InlineData("float:left;width:200pt;padding:10pt", 10, 80, 110)]
        [InlineData("display:inline-block;width:200pt;padding:10pt", 10, 80, 110)]
        public async Task ColumnsStayInsideTheEdgesOfABorderBox(string style, double first, double width, double second)
        {
            var root = await LayOut(
                $"<div id='c' style='box-sizing:border-box;columns:2;column-gap:20pt;{style}'><div id='a' style='height:20pt;break-inside:avoid'></div><div id='b' style='height:20pt;break-inside:avoid'></div></div>");
            var (container, a, b) = (Box(root, "c"), Box(root, "a"), Box(root, "b"));

            Assert.Equal(first, a.Location.X - container.Location.X, 1);
            Assert.Equal(width, a.ActualRight - a.Location.X, 1);
            Assert.Equal(second, b.Location.X - container.Location.X, 1);
            Assert.Equal(a.Location.Y, b.Location.Y, 1);
        }

        /// <summary>A stated height holds the padding too, so the column it leaves is lower, and <c>max-height</c> holds the columns as <c>height</c> does.</summary>
        [Theory]
        [InlineData("height:60pt;padding:10pt")]
        [InlineData("max-height:60pt;padding:10pt")]
        [InlineData("height:40pt")]
        [InlineData("max-height:40pt")]
        public async Task ColumnsAreNoHigherThanTheContainerLetsThemBe(string style)
        {
            var root = await LayOut(
                $"<div id='c' style='box-sizing:border-box;overflow:hidden;columns:2;{style}'>{Block}{Block}<div id='b' style='height:20pt;break-inside:avoid'></div>{Block}{Block}{Block}</div><div id='n'>next</div>");
            var container = Box(root, "c");

            Assert.Equal(container.ClientTop, Box(root, "b").Location.Y, 1);
            Assert.True(Box(root, "b").Location.X > container.ClientLeft + 50);
            Assert.Equal(container.ActualBottom, Box(root, "n").Location.Y, 1);
            Assert.Equal(style.Contains("60pt") ? 60 : 40, container.ActualBottom - container.Location.Y, 1);
        }

        /// <summary>
        /// The container is a formatting context of its own (css-multicol-1 section 2), so the margin below its last child does not reach out of it: it is part of
        /// what the columns share. It was added below the container, where it opened a gap a browser does not have.
        /// </summary>
        [Theory]
        [InlineData(20, 9, 20)]
        [InlineData(20, 30, 25)]
        [InlineData(40, 10, 40)]
        public async Task TheMarginBelowTheLastChildIsInTheColumns(double height, double margin, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='columns:2'><div style='height:{height}pt;break-inside:avoid;margin-bottom:{margin}pt'></div></div><div id='n' style='margin-top:5pt'>next</div>");
            var container = Box(root, "c");

            Assert.Equal(expected, container.ActualBottom - container.Location.Y, 1);
            Assert.Equal(container.ActualBottom + 5, Box(root, "n").Location.Y, 1);
        }

        [Fact]
        public async Task TheMarginBelowASpanningBoxAtTheEndIsInTheContainer()
        {
            var root = await LayOut(
                "<div id='c' style='columns:2'><div style='column-span:all;height:20pt;margin-bottom:12pt'></div></div><div id='n' style='margin-top:5pt'>next</div>");

            Assert.Equal(32, Box(root, "c").ActualBottom - Box(root, "c").Location.Y, 1);
        }

        /// <summary>A paragraph with a margin above it went to the second column and left the first one empty.</summary>
        [Fact]
        public async Task AParagraphWithAMarginAboveItBeginsTheFirstColumn()
        {
            var root = await LayOut(
                "<div id='c' style='columns:2;font:10pt/12pt Arial'><p id='a' style='margin:9pt 0'>one<br>two</p></div>");
            var (container, words) = (Box(root, "c"), LayoutHarness.Descendants(Box(root, "a")).Prepend(Box(root, "a")).SelectMany(box => box.Words).Where(word => word.Width > 0));

            Assert.All(words, word => Assert.Equal(container.ClientLeft, word.Left, 1));
        }

        /// <summary>The height of a flex or grid item with columns is that of its columns side by side (css-sizing-3 section 5.1): it was measured with all in one.</summary>
        [Theory]
        [InlineData("display:grid;grid-template-columns:1fr 1fr", "")]
        [InlineData("display:grid;grid-template-columns:1fr 1fr", "width:80pt")]
        [InlineData("display:grid;grid-template-columns:auto;align-items:start", "width:80pt")]
        [InlineData("display:flex", "width:80pt")]
        [InlineData("display:flex;flex-direction:column", "width:80pt")]
        [InlineData("display:flex;flex-direction:column", "")]
        public async Task AnItemWithColumnsIsAsHighAsTheyAre(string outer, string item)
        {
            var root = await LayOut(
                $"<div id='o' style='{outer}'><div id='c' style='columns:2;{item}'>{Block}<div id='a' style='height:20pt;break-inside:avoid'></div><div id='b' style='height:20pt;break-inside:avoid'></div>{Block}</div></div>");
            var (container, a, b) = (Box(root, "c"), Box(root, "a"), Box(root, "b"));

            Assert.Equal(40, container.ActualBottom - container.Location.Y, 1);
            Assert.Equal(40, Box(root, "o").ActualBottom - Box(root, "o").Location.Y, 1);
            Assert.Equal(container.Location.Y + 20, a.Location.Y, 1);
            Assert.Equal(container.Location.Y, b.Location.Y, 1);
        }
    }
}

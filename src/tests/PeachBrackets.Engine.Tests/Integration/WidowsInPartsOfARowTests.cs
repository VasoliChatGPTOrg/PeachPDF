using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// <c>widows</c> (css-break-3 section 5.4, initial value 2) holds in table cells and in grid and flex items, for several of them in one row, and for a paragraph that
    /// goes over more than two pages: the page before the last gives the lines up. The expected places are Chromium's, printed on the same page.
    /// </summary>
    public class WidowsInPartsOfARowTests
    {
        // Pages of eight lines of 20pt.
        private const string Styles = "<style>p{margin:0;font:10pt/20pt serif}table{border-spacing:0}td,th{padding:0;font:10pt/20pt serif;vertical-align:top}</style>";

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(0, count).Select(line => name + line));

        private static string Space(int height) => $"<div style='height:{height}pt'><p>s</p></div>";

        // The row begins on the fourth line of the page. In a table a row stands above it: a table with the one row alone goes to the next page whole.
        private static string Row(string display, string first, string second) => display is "table"
            ? $"<table><tr><td>{Space(60)}</td></tr><tr><td>{first}</td><td><p>{second}</p></td></tr></table>"
            : $"{Space(60)}<div style='display:{display};grid-template-columns:80pt 80pt'><div><p>{first}</p></div><div><p>{second}</p></div></div>";

        [Theory]
        [InlineData("table")]
        [InlineData("grid")]
        [InlineData("flex")]
        public async Task BothPartsOfARow_KeepTheirLastTwoLinesTogether(string display)
        {
            Assert.Equal(["s0 a:3-6 b:3-6", "a:0-1 b:0-1 z2"], await PagesOf($"{Row(display, Lines("a", 6), Lines("b", 6))}<p>z</p>"));
        }

        [Theory]
        [InlineData("table")]
        [InlineData("grid")]
        [InlineData("flex")]
        public async Task OnePartGivesALineUp_AndTheOtherStaysAsItIs(string display)
        {
            Assert.Equal(["s0 a:3-6 b:3-7", "a:0-1 b:0-1 z2"], await PagesOf($"{Row(display, Lines("a", 6), Lines("b", 7))}<p>z</p>"));
        }

        [Theory]
        [InlineData("table")]
        [InlineData("grid")]
        [InlineData("flex")]
        public async Task APartOverThreePages_GivesALineUpOnTheSecond(string display)
        {
            Assert.Equal(["s0 a:3-7 b:3-6", "a:0-6 b:0-1", "a:0-1 z2"], await PagesOf($"{Row(display, Lines("a", 14), Lines("b", 6))}<p>z</p>"));
        }

        [Fact]
        public async Task ItemsOfAColumn_KeepTheirLastTwoLinesTogether()
        {
            Assert.Equal(["s0 a:5-6", "a:0-1 b:2-7", "b:0-2 z3"], await PagesOf(
                $"{Space(100)}<div style='display:flex;flex-direction:column'><p>{Lines("a", 4)}</p><p>{Lines("b", 9)}</p></div><p>z</p>"));

            Assert.Equal(["s0 a:3-6", "a:0-1 b:2-4 z5"], await PagesOf(
                $"{Space(60)}<div style='display:flex;flex-direction:column'><p>{Lines("a", 6)}</p><p>{Lines("b", 3)}</p></div><p>z</p>"));
        }

        // The page is laid out a second time for the line that is given up: its header stands there once.
        [Fact]
        public async Task TheRepeatedHeader_IsDrawnOnce()
        {
            Assert.Equal(["H0 s1 a:3-6 b:3-3", "H0 a:1-2 z3"], await PagesOf(
                $"<table><thead><tr><th>H</th></tr></thead><tr><td>{Space(40)}</td></tr><tr><td>{Lines("a", 6)}</td><td>{Lines("b", 1)}</td></tr></table><p>z</p>"));
        }

        [Theory]
        [InlineData(14, "a:3-7|a:0-6|a:0-1 z2")]
        [InlineData(15, "a:3-7|a:0-7|a:0-1 z2")]
        [InlineData(22, "a:3-7|a:0-7|a:0-6|a:0-1 z2")]
        public async Task AParagraphOverSeveralPages_KeepsItsLastTwoLinesTogether(int lines, string pages)
        {
            Assert.Equal(("s0 " + pages).Split('|'), await PagesOf($"{Space(60)}<p>{Lines("a", lines)}</p><p>z</p>"));
        }

        /// <summary>A float and an absolutely positioned box go on page by page on their own, beside the text around them, and a paragraph in one gives its lines up there too.</summary>
        [Theory]
        [InlineData("float:left", "<p>{0}</p>")]
        [InlineData("float:left", "{0}")]
        [InlineData("float:left", "<div><div><p>{0}</p></div></div>")]
        [InlineData("position:absolute", "<p>{0}</p>")]
        [InlineData("float:left", "<table><tr><td><p>p</p></td></tr><tr><td>{0}</td></tr></table>")]
        public async Task AFloatOrAPositionedBox_KeepsTheLastTwoLinesTogether(string style, string content)
        {
            var isTable = content.Contains("table");
            string[] expected = isTable ? ["s0 p3 a:4-6 b:3-7", "a:0-1 b:0-7", "b:0-2 z3"] : ["s0 a:3-6 b:3-7", "a:0-1 b:0-7", "b:0-2 z3"];

            Assert.Equal(expected, await PagesOf(
                $"{Space(60)}<div style='{style};width:60pt;font:10pt/20pt serif'>{string.Format(content, Lines("a", isTable ? 5 : 6))}</div><p style='padding-left:80pt'>{Lines("b", 16)}</p><p>z</p>"));
        }

        /// <summary>A float over three pages, and one that ends on the page a second one goes over.</summary>
        [Fact]
        public async Task FloatsOverSeveralPages_KeepTheirLastTwoLinesTogether()
        {
            Assert.Equal(["s0 a:3-7 b:3-6", "a:0-6 b:0-1", "a:0-1"], await PagesOf(
                $"{Space(60)}<div style='float:left;width:60pt'><p>{Lines("a", 14)}</p></div><div style='float:left;width:60pt'><p>{Lines("b", 6)}</p></div>"));
        }

        /// <summary>A line whose text reaches over the foot by less than half a point stays on its page, and is none of those after a break: the paragraph is not moved for it.</summary>
        [Theory]
        [InlineData("0")]
        [InlineData("3pt")]
        [InlineData("4.4pt")]
        public async Task ALineThatIsKeptAtTheFoot_CountsForItsPage(string margin)
        {
            Assert.Equal(["s0 a:6-7", "z0"], await PagesOf($"{Space(120)}<p style='margin-top:{margin}'>{Lines("a", 2)}</p><p>z</p>"));
        }

        /// <summary>The lines each paragraph has on each page, from 0, a lone word with its line.</summary>
        private static async Task<List<string>> PagesOf(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(Styles + body), pageWidth: 200, pageHeight: 200, margin: 20);

            return
            [
                .. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root)
                    .SelectMany(fragment => fragment.Words)
                    .Where(word => !string.IsNullOrWhiteSpace(word.Word.Text))
                    .Select(word => (Name: word.Word.Text![..1], Numbered: word.Word.Text!.Length > 1, Line: (int)((word.Rect.Y - 20) / 20)))
                    .GroupBy(word => (word.Name, word.Numbered))
                    .Select(words => words.Key.Numbered
                        ? $"{words.Key.Name}:{words.Min(word => word.Line)}-{words.Max(word => word.Line)}{(words.Count() == words.Max(word => word.Line) - words.Min(word => word.Line) + 1 ? "" : "!")}"
                        : string.Join(' ', words.Select(word => word.Name + word.Line)))))
            ];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

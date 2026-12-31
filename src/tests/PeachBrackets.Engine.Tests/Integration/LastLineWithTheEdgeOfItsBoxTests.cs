using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Fragments;
using PeachPDF;
using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// There is no place for a break between the last line of a block and the bottom edge of the box around it (css-break-3 section 4.1, class C): where the line fits the page
    /// and the edge does not, the line goes on with it, and as many before it as <c>widows</c> asks for. The edge used to go on alone, a strip of an empty box at the top of a page.
    /// The pages expected here are those Chromium prints.
    /// </summary>
    public class LastLineWithTheEdgeOfItsBoxTests
    {
        /// <summary>The page has room for the lines, and for less than what comes below them.</summary>
        [Theory]
        [InlineData("<div style='border: 2pt solid; padding: 6pt'>{12}</div>z", 194)]
        [InlineData("<div style='border: 2pt solid; padding: 6pt'><p>{12}</p></div>z", 194)]
        [InlineData("<div style='border: 2pt solid; padding: 6pt 6pt 2pt'><p style='margin-bottom: 6pt'>{12}</p></div>z", 194)]
        [InlineData("<div style='background: silver; padding: 8pt 0'>{12}</div>z", 194)]
        [InlineData("<div style='border: 2pt solid'><div style='padding: 6pt 0'>{12}</div></div>z", 194)]
        [InlineData("<div style='float: left; border: 2pt solid; padding: 6pt'>{12}</div><p style='clear: both'>z</p>", 194)]
        [InlineData("<div style='display: flex'><div style='border: 2pt solid; padding: 6pt'>{12}</div></div>z", 194)]
        [InlineData("<div style='display: flex; flex-direction: column'><div style='border: 2pt solid; padding: 6pt'>{12}</div></div>z", 194)]
        [InlineData("<div style='display: grid'><div style='border: 2pt solid; padding: 6pt'>{12}</div></div>z", 194)]
        public async Task TheEdgeDoesNotFit_TheLastLinesGoOnWithIt(string body, double height)
        {
            var pages = await PagesAsync(body, height);

            Assert.Equal(["t1 t2 t3 t4 t5 t6 t7 t8 t9 t10", "t11 t12 z"], pages);
        }

        /// <summary><c>widows</c> says how many lines go, and a paragraph too short to be parted goes whole, with its box.</summary>
        [Theory]
        [InlineData("<div style='widows: 1; border: 2pt solid; padding: 6pt'>{12}</div>z", 194, "t1 t2 t3 t4 t5 t6 t7 t8 t9 t10 t11|t12 z")]
        [InlineData("<div style='widows: 4; border: 2pt solid; padding: 6pt'>{12}</div>z", 194, "t1 t2 t3 t4 t5 t6 t7 t8|t9 t10 t11 t12 z")]
        [InlineData("a<div style='border: 2pt solid; padding: 6pt'>{1}</div>z", 68, "a|t1|z")]
        [InlineData("a<div style='border: 2pt solid; padding: 6pt'>{2}</div>z", 80, "a|t1 t2|z")]
        [InlineData("<ul style='margin: 0; border: 2pt solid; padding: 6pt 30pt'><li>a</li><li>b</li><li>c</li></ul>z", 86, "a b|c z")]
        public async Task WidowsAndShortParagraphs_GoWithTheEdge(string body, double height, string expected) =>
            Assert.Equal(expected.Split('|'), await PagesAsync(body, height));

        /// <summary>The lines stay where nothing is drawn below them, where the box has a height of its own or ends elsewhere, and where the box is that of a table cell.</summary>
        [Theory]
        [InlineData("<div style='padding: 8pt 0'>{12}</div>z")]
        [InlineData("<div style='border: 2pt solid; padding: 6pt; height: 150pt'>{12}</div>z")]
        [InlineData("<div style='border: 2pt solid; padding: 6pt; min-height: 150pt'>{12}</div>z")]
        [InlineData("<table style='border-spacing: 0'><tr><td style='border: 2pt solid; padding: 6pt'>{12}</td></tr></table>z")]
        [InlineData("<div style='box-decoration-break: clone; border: 2pt solid; padding: 2pt'>{12}</div>z")]
        [InlineData("<div style='display: flex'><div style='border: 2pt solid; padding: 6pt'>{12}</div><div style='height: 200pt'></div></div>z")]
        public async Task NoEdgeOfTheirBoxBelow_TheLinesStay(string body)
        {
            var pages = await PagesAsync(body, 194);

            Assert.Equal("t1 t2 t3 t4 t5 t6 t7 t8 t9 t10 t11 t12", pages[0].Replace(" z", "", StringComparison.Ordinal));
        }

        /// <summary>An edge no page has room for goes on without the line, and the document ends.</summary>
        [Fact]
        public async Task EdgeHigherThanAPage_GoesOnAlone()
        {
            var pages = await PagesAsync("<div style='border: 2pt solid; padding: 6pt 6pt 100pt'>{3}</div>z", 100);

            Assert.Equal("t1 t2 t3", pages[0]);
            Assert.Single(pages, page => page.Contains('z'));
        }

        /// <summary>In columns the last line goes to the next column with the edge.</summary>
        [Fact]
        public async Task InColumns_TheLastLineGoesToTheNextColumn()
        {
            var (_, container) = await LayoutAsync("<div style='columns: 2; column-fill: auto; height: 154pt'><div style='widows: 1; border: 2pt solid; padding: 6pt'>{12}</div></div>", 260);
            var words = Words(container.FragmentTree!.Fragmentainers[0].Root).ToList();

            Assert.Equal(["t12"], words.Where(word => word.Rect.X > 150).Select(word => word.Word.Text));
        }

        /// <summary>A line higher than its letters keeps its height in an item laid out for pages of different widths, and what follows the container is below the item.</summary>
        [Fact]
        public async Task ItemOverPagesOfTwoWidths_EndsBelowItsLastLine()
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><style>@page { size: 300pt 200pt; margin: 20pt } @page :first { margin-left: 40pt } body { margin: 0; font: 10pt/30pt serif }</style>"
                + $"<div style='display: flex'><div id='a' style='border: 1pt solid'>{Lines(17)}</div></div><div id='z'>z</div>", new PdfGenerateConfig());

            var item = LayoutHarness.FindById(root, "a")!;

            Assert.Equal(item.ActualBottom, LayoutHarness.FindById(root, "z")!.Location.Y, 0.5);
            Assert.Equal(item.LineBoxes[^1].LineTop + 30 + 1, item.ActualBottom, 0.5);
        }

        private static string Lines(int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => "t" + line));

        private static Task<(PeachBrackets.Html.Dom.CssBox Root, PeachBrackets.Html.HtmlContainerInt Container)> LayoutAsync(string body, double height)
        {
            foreach (var count in new[] { 1, 2, 3, 12 }) body = body.Replace("{" + count + "}", Lines(count), StringComparison.Ordinal);

            return LayoutHarness.LayoutAsync(LayoutHarness.Wrap("<style>body, p { margin: 0; font: 10pt/12pt serif }</style>" + body), pageWidth: 300, pageHeight: height, margin: 20);
        }

        private static async Task<List<string>> PagesAsync(string body, double height)
        {
            var (_, container) = await LayoutAsync(body, height);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', Words(page.Root).Select(word => word.Word.Text)))];
        }

        private static IEnumerable<TextFragment> Words(BoxFragment fragment) =>
            fragment.Words.Where(word => word.Word.Text?.Trim() is { Length: > 0 } text && text != "•").Concat(fragment.Children.SelectMany(Words))
                .OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X);
    }
}

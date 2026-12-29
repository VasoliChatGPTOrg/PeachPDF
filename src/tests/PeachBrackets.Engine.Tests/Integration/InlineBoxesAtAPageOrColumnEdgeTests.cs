using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A line that begins with a box having lines of its own (an inline-block, a base with its annotation) goes to the next page or column as a line of words does: the box with the words after
    /// it, drawn once. The box was left behind, or drawn in both places, or in neither.
    /// </summary>
    public class InlineBoxesAtAPageOrColumnEdgeTests
    {
        private const string Block = "<span id=k{0} style='display:inline-block;background:#eee'><b style='display:block'>k{0}</b></span>";
        private const string Ruby = "<span id=k{0}><ruby>k{0}<rt>r{0}</rt></ruby></span>";

        private static IEnumerable<BoxFragment> WithDescendants(BoxFragment fragment) => fragment.Children.SelectMany(WithDescendants).Prepend(fragment);

        private static async Task<List<(int Page, double X, double Y, string Text)>> DrawnAsync(string html, double pageHeight)
        {
            var (_, container) = await LayoutAsync(Wrap("<style>body{margin:0;font:12pt/16pt serif}</style>" + html), pageHeight: pageHeight);
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.All(pages, page => Assert.Contains(WithDescendants(page.Root), f => f.Words.Count > 0));

            return [.. pages.SelectMany((page, i) => WithDescendants(page.Root).SelectMany(f => f.Words).Where(w => !string.IsNullOrWhiteSpace(w.Word.Text)).Select(w => (i, w.Rect.X, w.Rect.Y, w.Word.Text!)))];
        }

        private static string Lines(string box, int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"{string.Format(box, i)} t{i}<br>"));

        [Theory]
        [InlineData(Block, "{0}")]
        [InlineData(Ruby, "{0}")]
        [InlineData(Block, "<div style='columns:2'>{0}</div>")]
        [InlineData(Ruby, "<div style='columns:2'>{0}</div>")]
        [InlineData(Block, "<div style='columns:2'><p>{0}</p></div><p>end</p>")]
        [InlineData(Ruby, "<div style='columns:2'><p>{0}</p></div><p>end</p>")]
        public async Task EachLineIsDrawnOnceAndWhole(string box, string around)
        {
            for (var above = 0; above < 100; above += 7)
            {
                var drawn = await DrawnAsync($"<div style='height:{above}pt'></div>{string.Format(around, $"<div>{Lines(box, 13)}</div>")}", 150);

                for (var i = 0; i < 13; i++)
                {
                    var text = Assert.Single(drawn, w => w.Text == $"t{i}");
                    var inBox = Assert.Single(drawn, w => w.Text == $"k{i}");
                    Assert.Equal(text.Page, inBox.Page);
                    Assert.Equal(text.Y, inBox.Y, 1);
                    Assert.InRange(text.X - inBox.X, 5, 30);
                    Assert.True(drawn.Count(w => w.Text == $"r{i}") == (box == Ruby ? 1 : 0), $"above {above}, line {i}");
                }
            }
        }

        // Two lines stay together (orphans, css-break-3 section 3.3): the column was made two line heights high, and a line with an annotation is higher than that.
        [Theory]
        [InlineData("{0}<br>{1}")]
        [InlineData("{0}<br>end")]
        [InlineData("t<br>{1}")]
        public async Task LinesWithAnnotationsThatStayTogetherAreInOneColumn(string lines)
        {
            var drawn = await DrawnAsync($"<div style='columns:2'><p style='margin:0'>{string.Format(lines, string.Format(Ruby, 0), string.Format(Ruby, 1))}</p></div>", 150);

            Assert.All(drawn, w => Assert.InRange(w.X, 20, 60));
        }

        // The marker of the item, and what is not displayed, was counted as a word of the line: a box before the break was taken for one behind it, and no column drew it.
        [Theory]
        [InlineData(Block, "<ul style='margin:0'><li>{0}</li></ul>")]
        [InlineData(Ruby, "<ul style='margin:0'><li>{0}</li></ul>")]
        [InlineData(Ruby, "<div><i style='display:none'>none</i>{0}</div>")]
        public async Task ABoxRightBeforeTheEndOfAColumnIsDrawn(string box, string around)
        {
            var drawn = await DrawnAsync($"<div style='columns:2;orphans:1;widows:1'>{string.Format(around, $"t {string.Format(box, 0)}<br>end")}</div>", 150);

            Assert.Equal(["t", "k0", .. box == Ruby ? new[] { "r0" } : [], "end"], drawn.Select(w => w.Text));
            Assert.True(drawn[^1].X > drawn[0].X + 100, "the line after the box is in the second column");
        }

        // The annotation of a line at the top of a page or column needs its room there: the line stands lower rather than the annotation above the page.
        [Theory]
        [InlineData("{0}")]
        [InlineData("<div style='columns:2'>{0}</div>")]
        public async Task AnAnnotationStaysWithinItsPage(string around)
        {
            for (var above = 0; above < 100; above += 9)
            {
                var drawn = await DrawnAsync($"<div style='height:{above}pt'></div>{string.Format(around, $"<div>{Lines(Ruby, 13)}</div>")}", 150);

                Assert.All(drawn, w => Assert.InRange(w.Y, 18, 130));
            }
        }

        // The width of the first box on a page was counted before the box, which left the sheet.
        [Theory]
        [InlineData("{0}")]
        [InlineData("<b style='display:block'>{0}</b>")]
        public async Task ABoxWithAWidthThatGoesToTheNextPageIsDrawnThere(string content)
        {
            var boxes = Enumerable.Range(0, 14).Select(i => $"<span style='display:inline-block;width:300pt'>{string.Format(content, $"i{i}")}</span>");
            var drawn = await DrawnAsync($"<div>{string.Join(' ', boxes)}</div>", 120);

            Assert.Equal(Enumerable.Range(0, 14).Select(i => $"i{i}"), drawn.Select(w => w.Text));
            Assert.All(drawn, w => Assert.Equal(20, w.X, 1));
        }

        [Fact]
        public async Task TheBackgroundOfABoxGoesWithIt()
        {
            for (var above = 0; above < 60; above += 5)
            {
                var (_, container) = await LayoutAsync(Wrap($"<style>body{{margin:0;font:12pt/16pt serif}}</style><div style='height:{above}pt'></div><div style='columns:2'>{Lines(Block, 13)}</div>"), pageHeight: 150);

                // A line may reach a hair's breadth over the foot; what is left of its box on the next page is that hair.
                for (var i = 0; i < 13; i++)
                    Assert.Single(container.FragmentTree!.Fragmentainers.SelectMany(p => WithDescendants(p.Root)).Where(f => f.Rect.Bottom > 21), f => f.Box.HtmlTag?.TryGetAttribute("id") == $"k{i}");
            }
        }
    }
}

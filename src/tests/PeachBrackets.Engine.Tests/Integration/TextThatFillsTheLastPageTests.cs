using System.Linq;
using System.Threading.Tasks;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A line is kept on a page whose foot it passes by less than the tolerance of the page grid, with the leading below it reaching further. A document that
    /// ends with such a line has no page after it: css-page-3 §3.2 leaves out a page that holds nothing printable.
    /// </summary>
    public class TextThatFillsTheLastPageTests
    {
        // The band is 200pt high and the text 169pt. The block above it takes as much as puts the bottom of the last words where the case wants it.
        private static async Task<int> PagesAsync(string css, string last, double wordsPastTheFoot)
        {
            var before = await LastWordAsync(css, last, 0);
            var above = before.Foot + wordsPastTheFoot - before.WordBottom;
            return (await LastWordAsync(css, last, above)).Pages;
        }

        private static async Task<(double WordBottom, double Foot, int Pages)> LastWordAsync(string css, string last, double above)
        {
            var lines = string.Concat(Enumerable.Repeat("word<br>", 12));
            var (root, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 240pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/13pt Arial } p { margin: 0; orphans: 1; widows: 1 } " + css + "</style></head><body>" +
                $"<div style='height: {above.ToString(System.Globalization.CultureInfo.InvariantCulture)}pt'></div><p id='p'>{lines}{last}</p></body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var bottom = LayoutHarness.FindById(root, "p")!.LineBoxes[^1].LineBottom;
            return (bottom, container.PageTopOf(1), container.FragmentTree!.Fragmentainers.Count);
        }

        [Theory]
        [InlineData("", "word")]
        [InlineData("", "<code style='background: #ccc'>word</code>")]
        [InlineData("p { background: #eee }", "word")]
        [InlineData("body { background: #eee } p { background: #fff }", "word")]
        public async Task NoPageFollowsIt(string css, string last)
        {
            foreach (var past in new[] { -1.0, -0.2, 0.1, 0.3, 0.45 })
                Assert.True(await PagesAsync(css, last, past) == 1, $"a page follows words that end {past}pt past the foot");
        }

        [Theory]
        [InlineData("p { border-bottom: 4pt solid #000 }")]
        [InlineData("p { background: #eee; padding-bottom: 9pt }")]
        public async Task WhatIsPaintedBelowTheText_IsOnTheNextPage(string css)
        {
            Assert.Equal(2, await PagesAsync(css, "word", 0.3));
        }

        [Fact]
        public async Task ALineThatDoesNotFit_IsOnTheNextPage()
        {
            Assert.Equal(2, await PagesAsync("", "word", 0.7));
        }
    }
}

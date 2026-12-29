using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An inline-block is one unit of its line (CSS 2.1 §9.4.2, §10.8.1): the line it opens has room for its margin box, and it is not broken inside.
    /// With no width of its own it was left to its words, and the line its first word opened had no room for what the box has above the text.
    /// </summary>
    public class InlineBlockThatOpensALineTests
    {
        private static async Task<CssBox> LayoutAsync(string paragraph, int lineHeight = 13)
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 400pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/" + lineHeight + "pt Arial } p { margin: 0 } " +
                "p span { display: inline-block; border: 1pt solid #000; padding: 6pt; margin: 3pt }</style></head><body>" +
                $"<p id='p'>{paragraph}</p></body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            return LayoutHarness.FindById(root, "p")!;
        }

        private static string Text(int words) => string.Join(" ", Enumerable.Repeat("word", words));

        private static string Boxes(int count) => string.Join(" ", Enumerable.Range(1, count).Select(n => $"<span id='s{n}'>box {n}</span>"));

        [Theory]
        [InlineData(12, 1, 0, 13)]
        [InlineData(9, 9, 3, 13)]
        [InlineData(0, 14, 20, 13)]
        [InlineData(9, 9, 3, 26)]
        public async Task ItsMarginBox_DoesNotReachIntoTheLineAbove(int before, int boxes, int after, int lineHeight)
        {
            var p = await LayoutAsync($"{Text(before)} {Boxes(boxes)} {Text(after)}", lineHeight);
            var lines = p.LineBoxes;

            Assert.True(lines.Count > 1);
            for (var i = 1; i < lines.Count; i++)
            {
                var above = Extents(lines[i - 1]).Max(extent => extent.Bottom);
                var top = Extents(lines[i]).Min(extent => extent.Top);
                Assert.True(top >= above - 0.1, $"line {i} begins at {top}, the one above ends at {above}");
            }
        }

        [Fact]
        public async Task ItIsNotBrokenBetweenItsWords()
        {
            for (var before = 1; before < 14; before++)
            {
                var p = await LayoutAsync($"{Text(before)} <span id='s'>a box of several words</span> {Text(4)}");
                var span = LayoutHarness.FindById(p, "s")!;

                Assert.True(p.LineBoxes.Count(line => line.Rectangles.ContainsKey(span)) == 1, $"broken after {before} words");
            }
        }

        // The words of the line, and the margin boxes of the inline-blocks on it.
        private static System.Collections.Generic.IEnumerable<(double Top, double Bottom)> Extents(CssLineBox line) =>
            line.Rectangles.Where(entry => entry.Key.HtmlTag?.Name == "span").Select(entry => (entry.Value.Top - 3, entry.Value.Bottom + 3))
                .Concat(line.Words.Select(word => (word.Top, word.Bottom)));
    }
}

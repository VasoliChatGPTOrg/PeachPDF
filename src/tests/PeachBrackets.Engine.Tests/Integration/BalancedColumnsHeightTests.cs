using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Balanced columns (<c>column-fill: balance</c>, css-multicol-1 section 7) are as low as their content allows. They were as high as the paragraphs needed to stay whole:
    /// three paragraphs of four lines stood as eight lines beside four, although a paragraph divides. The numbers are those of a browser.
    /// </summary>
    public class BalancedColumnsHeightTests
    {
        [Theory]
        [InlineData(2, 0, "7/6", 13)]
        [InlineData(2, 0, "16/15", 31)]
        [InlineData(2, 0, "6/6", 4, 4, 4)]
        [InlineData(2, 6, "6/6", 4, 4, 4)]
        [InlineData(2, 0, "7/7", 5, 5, 4)]
        [InlineData(2, 6, "5/5", 9, 1)]
        [InlineData(2, 6, "8/7", 2, 10, 3)]
        [InlineData(2, 0, "11/10", 7, 7, 7)]
        [InlineData(2, 6, "7/8", 3, 12)]
        [InlineData(3, 0, "11/11/9", 31)]
        [InlineData(3, 6, "6/5/5", 6, 2, 6, 2)]
        [InlineData(3, 6, "7/7/7", 7, 7, 7)]
        public async Task LinesOfParagraphs_AreDividedEvenly(int columns, int margin, string expected, params int[] paragraphs) =>
            Assert.Equal(expected, await LinesPerColumn(columns, string.Concat(paragraphs.Select(lines => $"<p style='margin: 0 0 {margin}pt'>{Lines(lines)}</p>"))));

        [Fact]
        public async Task ABoxThatDoesNotDivide_GivesItsHeightToTheOtherColumns() =>
            Assert.Equal("5/1", await LinesPerColumn(2, $"<p style='margin: 0'>{Lines(5)}</p><div style='height: 60pt; break-inside: avoid'>x</div>"));

        private static string Lines(int count) => string.Join("<br>", Enumerable.Repeat("x", count));

        private static async Task<string> LinesPerColumn(int columns, string content)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='font: 10pt/12pt serif; width: 260pt; columns: {columns}; column-gap: 20pt'>{content}</div>"), pageWidth: 320, pageHeight: 700, margin: 20);

            return string.Join('/', container.FragmentTree!.Fragmentainers.SelectMany(page => All(page.Root)).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text == "x").GroupBy(word => Math.Round(word.Rect.X)).OrderBy(column => column.Key).Select(column => column.Count()));
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

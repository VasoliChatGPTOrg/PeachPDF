using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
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
    /// The lines of a paragraph that <c>orphans</c> and <c>widows</c> keep together (<see href="https://www.w3.org/TR/css-break-3/#widows-orphans">css-break-3 §5.4</see>)
    /// in columns of the same height (<see href="https://www.w3.org/TR/css-multicol-1/#cf">css-multicol-1 §7</see>), and what counts as fitting a column.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, two columns of 120pt, and every line is 20pt high: eight to a column.</remarks>
    public class MulticolLinesTogetherTests
    {
        /// <summary>The page the text ends on tries more than one height for its columns: what one attempt decided is no answer for the next.</summary>
        [Fact]
        public async Task ParagraphBehindOthers_KeepsTwoFirstLinesTogether_OnThePageThatIsBalanced()
        {
            Assert.Equal(["a1 a2 a3 a4 a5 a6 a7 a8", "a9 a10 a11 a12 a13 a14 a15 a16", "b1 b2 b3 b4 b5 b6 b7", "c1 c2 c3 c4 c5 c6"],
                await ColumnsAsync($"<p>{Lines("a", 16)}</p><p style='break-inside: avoid'>{Lines("b", 7)}</p><p>{Lines("c", 6)}</p>"));
        }

        [Theory]
        [InlineData(10, "a9 a10")]
        [InlineData(11, "a9 a10 a11")]
        public async Task LastLinesOfAParagraph_AreNotDividedOverTwoColumns(int lines, string expected)
        {
            Assert.Equal(["a1 a2 a3 a4 a5 a6 a7 a8", expected], (await ColumnsAsync($"<div style='break-after: column'>x</div><p>{Lines("a", lines)}</p>")).Skip(1));
        }

        [Fact]
        public async Task LastLinesOfAParagraph_AreDivided_WhenWidowsAllowsIt()
        {
            Assert.Equal(["a9", "a10"], (await ColumnsAsync($"<div style='break-after: column'>x</div><p style='widows: 1; orphans: 1'>{Lines("a", 10)}</p>")).Skip(2));
        }

        /// <summary>The columns end before a box that spans them, on a page they go on to: they are as high as each other there, as they are where the text ends.</summary>
        [Fact]
        public async Task ColumnsBeforeASpanningBox_AreBalanced_OnThePageTheyGoOnTo()
        {
            var (container, columns) = await LayAsync($"<p>{Lines("a", 22)}</p><div style='column-span: all'>S</div><p>{Lines("b", 4)}</p>");

            Assert.Equal(["a1 a2 a3 a4 a5 a6 a7 a8", "a9 a10 a11 a12 a13 a14 a15 a16", "a17 a18 a19 S b1 b2", "a20 a21 a22 b3 b4"], columns);
            Assert.Equal(2, container.FragmentTree!.Fragmentainers.Count);
        }

        /// <summary>The space below the letters of the last line may reach over the foot of the column, as it may over that of a page; a set height may not.</summary>
        [Theory]
        [InlineData("", "a1 a2 a3 a4 a5 a6 a7 b1")]
        [InlineData("height: 20pt", "a1 a2 a3 a4 a5 a6 a7")]
        [InlineData("padding-bottom: 1pt", "a1 a2 a3 a4 a5 a6 a7")]
        public async Task ParagraphWhoseTextFits_StaysInTheColumn(string style, string firstColumn)
        {
            var columns = await ColumnsAsync($"<p>{Lines("a", 7)}</p><p style='{style}'>b1</p><p>{Lines("c", 12)}</p>", pageHeight: 197);

            Assert.Equal(firstColumn, columns[0]);
        }

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(i => name + i));

        private static async Task<List<string>> ColumnsAsync(string body, double pageHeight = 200) => (await LayAsync(body, pageHeight)).Columns;

        private static async Task<(HtmlContainerInt Container, List<string> Columns)> LayAsync(string body, double pageHeight = 200)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>p { margin: 0 }</style>"
                + $"<div style='columns: 2; column-gap: 20pt; font: 10pt/20pt serif'>{body}</div>"), pageWidth: 300, pageHeight: pageHeight, margin: 20);

            var columns = container.FragmentTree!.Fragmentainers
                .SelectMany(page => All(page.Root).SelectMany(fragment => fragment.Words).Where(word => !string.IsNullOrWhiteSpace(word.Word.Text))
                    .GroupBy(word => word.Rect.X > 150)
                    .OrderBy(column => column.Key)
                    .Select(column => string.Join(" ", column.OrderBy(word => word.Rect.Y).Select(word => word.Word.Text))))
                .ToList();

            return (container, columns);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

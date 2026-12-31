using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>Which rows get the height that a cell over several of them needs beyond them, and that a table states beyond its rows.</summary>
    /// <remarks>
    /// CSS 2.1 section 17.5.3 has the rows a cell spans together at least as high as the cell and does not say which grows. The heights are those of Chromium for the same markup: rows in which another span begins
    /// first, then rows by their content, and rows that state a height only where all do.
    /// </remarks>
    public class HeightOfSpanningCellsTests
    {
        public static TheoryData<string, string, double[]> Rows => new()
        {
            { "by their content", $"<tr><td>{Block(40)}<td rowspan=2>{Block(240)}<tr><td>{Block(80)}", [80, 160] },
            { "a row that states a height", $"<tr style='height:40pt'><td>{Block(20)}<td rowspan=2>{Block(240)}<tr><td>{Block(80)}", [40, 200] },
            { "a row whose cell states a height", $"<tr><td style='height:40pt'><td rowspan=2>{Block(240)}<tr><td>{Block(80)}", [40, 200] },
            { "all rows state one", $"<tr style='height:40pt'><td><td rowspan=2>{Block(240)}<tr style='height:80pt'><td>", [80, 160] },
            { "a row in which another span begins", $"<tr><td>{Block(40)}<td rowspan=2>{Block(160)}<td rowspan=3>{Block(400)}<tr><td rowspan=2>{Block(80)}<tr><td>{Block(40)}", [40, 320, 40] },
            { "empty rows", $"<tr><td><td rowspan=2>{Block(120)}<tr><td>", [0, 120] },
            { "a row below the span", $"<tr><td>{Block(40)}<td rowspan=3>{Block(360)}<tr><td>{Block(40)}<tr><td>{Block(40)}<tr><td>{Block(40)}<td>", [120, 120, 120, 40] },
        };

        [Theory]
        [MemberData(nameof(Rows))]
        public async Task ACellOverRows_SharesItsHeightAmongThem(string what, string rows, double[] expected)
        {
            foreach (var group in (string[])["tbody", "thead", "tfoot"])
            {
                var heights = await HeightsAsync($"<{group}>{rows}</{group}>");
                Assert.True(expected.SequenceEqual(heights), $"{what}, {group}");
            }
        }

        [Fact]
        public async Task TheSpacingBetweenTheRows_IsPartOfTheSpan()
        {
            var heights = await HeightsAsync($"<tr><td>{Block(40)}<td rowspan=2>{Block(248)}<tr><td>{Block(80)}", "border-spacing:8pt");

            Assert.Equal([80, 160], heights);
        }

        [Fact]
        public async Task TheHeightOfATable_GoesToTheRowsThatStateNone()
        {
            var heights = await HeightsAsync($"<tr style='height:40pt'><td><tr><td>{Block(40)}<tr><td>{Block(80)}", "height:400pt");

            Assert.Equal([40, 120, 240], heights);
        }

        [Fact]
        public async Task CellsOfRowsThatGrew_StandAndAlignInTheirRows()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(Table($"""
                <tr><td id='bottom' style='vertical-align:bottom'>{Block(40)}<td rowspan=3 id='span'>{Block(240)}<td id='top' style='vertical-align:top'>{Block(20)}
                <tr><td id='middle' style='vertical-align:middle'>{Block(40)}<td rowspan=2 id='inner'>{Block(80)}
                <tr><td id='last'>{Block(40)}
                <tr><td id='below'>{Block(40)}
                """, ""), pageWidth: 400, pageHeight: 800);

            // The two rows of the inner span hold it as they are. The outer one needs 120pt more, which the row that begins the inner span gets.
            Assert.Equal((0, 40, 0), Places("bottom"));
            Assert.Equal((0, 40, 0), Places("top"));
            Assert.Equal((40, 160, 60), Places("middle"));
            Assert.Equal((40, 200, 0), Places("inner"));
            Assert.Equal((0, 240, 0), Places("span"));
            Assert.Equal((200, 40, 0), Places("last"));
            Assert.Equal((240, 40, 0), Places("below"));

            (double Top, double Height, double Content) Places(string id)
            {
                var cell = LayoutHarness.FindById(root, id)!;
                var top = LayoutHarness.FindById(root, "table")!.Location.Y;

                return (Math.Round(cell.Location.Y - top, 2), Math.Round(cell.ActualBottom - cell.Location.Y, 2), Math.Round(cell.Boxes[0].Location.Y - cell.Location.Y, 2));
            }
        }

        [Fact]
        public async Task RowsOnThePageBefore_KeepTheirHeights()
        {
            var (root, container) = await LayoutHarness.LayoutAsync(Table($"""
                <tr><td id='a'>{Block(40)}<td rowspan=3>{Lines(16)}
                <tr><td id='b'>{Block(40)}
                <tr><td id='c'>{Block(40)}
                """, ""), pageWidth: 400, pageHeight: 200, margin: 40);

            var words = container.FragmentTree!.Fragmentainers.Select(page => page.Root).Sum(Count);
            Assert.Equal(16, words);
            Assert.Equal(40, LayoutHarness.FindById(root, "a")!.ActualBottom - LayoutHarness.FindById(root, "a")!.Location.Y, 1);
        }

        private static int Count(PeachBrackets.Html.Fragments.BoxFragment fragment) => fragment.Words.Count(word => word.Word.Text?.StartsWith('s') is true) + fragment.Children.Sum(Count);

        private static string Block(double height) => FormattableString.Invariant($"<div style='height:{height}pt'></div>");

        private static string Lines(int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => $"s{line}"));

        private static string Table(string content, string style) => LayoutHarness.Wrap(
            $"<style>table{{border-spacing:0;{style}}}td{{padding:0;vertical-align:top}}</style><table id='table'>{content}</table>");

        private static async Task<double[]> HeightsAsync(string content, string style = "")
        {
            var (root, _) = await LayoutHarness.LayoutAsync(Table(content, style), pageWidth: 400, pageHeight: 1200);
            var rows = LayoutHarness.Descendants(root).Select(box => box is CssProxyBox proxy ? proxy.SourceBox : box)
                .SelectMany(box => box.Boxes).Where(box => box.HtmlTag?.Name == "tr").Distinct();

            return [.. rows.Select(row => Math.Round(row.ActualBottom - row.Location.Y, 2))];
        }
    }
}

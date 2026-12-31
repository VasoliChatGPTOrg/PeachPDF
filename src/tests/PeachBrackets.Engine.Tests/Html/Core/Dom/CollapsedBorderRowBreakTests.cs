using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Html.Core.Dom
{
    /// <summary>
    /// A collapsed-border table that runs onto a second page: the resolved borders are built in one continuous space, so a
    /// vertical line has to be cut where the page break leaves a gap between two rows, and the horizontal line on the break
    /// has to be drawn above the row that continues as well as under the row it follows.
    /// </summary>
    public class CollapsedBorderRowBreakTests
    {
        private const double Tolerance = 0.6;

        private static async Task<(CssBox Table, List<CssBox> Rows, int Pages)> LayoutAsync(string head, int rows, string rowTemplate)
        {
            var body = string.Concat(Enumerable.Range(0, rows).Select(i => string.Format(rowTemplate, i)));
            var (root, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 250pt; margin: 20pt } " +
                "body { margin:0; font: 10pt/12pt Arial } table { border-collapse: collapse } " +
                "td { border: 1pt solid #000; padding: 4pt; height: 14pt }</style></head><body>" +
                $"<table id='t'>{head}<tbody>{body}</tbody></table></body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var table = LayoutHarness.FindById(root, "t")!;
            var rowBoxes = Enumerable.Range(0, rows).Select(i => LayoutHarness.FindById(root, $"r{i}")!).ToList();
            return (table, rowBoxes, container.FragmentTree!.Fragmentainers.Count);
        }

        private static List<(double End, double Start)> Gaps(List<CssBox> rows)
        {
            var gaps = new List<(double, double)>();
            for (var i = 0; i + 1 < rows.Count; i++)
            {
                if (rows[i + 1].Location.Y - rows[i].ActualBottom > Tolerance)
                    gaps.Add((rows[i].ActualBottom, rows[i + 1].Location.Y));
            }

            return gaps;
        }

        [Fact]
        public async Task AVerticalLine_IsCutAtTheGapThePageBreakLeaves()
        {
            var (table, rows, pages) = await LayoutAsync(string.Empty, 30, "<tr id='r{0}'><td>Row {0}</td><td>Value</td></tr>");

            Assert.True(pages >= 2, "the table has to run onto a second page, or this asserts nothing");
            var gaps = Gaps(rows);
            Assert.NotEmpty(gaps);

            var vertical = table.CollapsedBorderSegments!.Where(s => !s.IsHorizontal).ToList();

            foreach (var segment in vertical)
            {
                var top = segment.Rect.Y;
                var bottom = segment.Rect.Y + segment.Rect.Height;
                foreach (var (end, start) in gaps)
                    Assert.False(top < end - Tolerance && bottom > start + Tolerance, $"a vertical line {top}..{bottom} runs across the break {end}..{start}");
            }

            // Three vertical lines (left, middle, right), each cut into one run per page.
            Assert.True(vertical.Count >= 3 * (gaps.Count + 1));
        }

        [Fact]
        public async Task TheFirstRowOnTheNextPage_GetsALineAboveIt()
        {
            var (table, rows, _) = await LayoutAsync(string.Empty, 30, "<tr id='r{0}'><td>Row {0}</td><td>Value</td></tr>");

            var (_, start) = Gaps(rows).First();
            var horizontal = table.CollapsedBorderSegments!.Where(s => s.IsHorizontal).ToList();

            Assert.Contains(horizontal, s => System.Math.Abs(s.Rect.Y + s.Rect.Height / 2 - start) <= Tolerance);
        }

        [Fact]
        public async Task ARepeatedHeader_KeepsItsOwnBoundaryLine_SoNoLineIsRepeatedAboveTheFirstBodyRow()
        {
            var (table, rows, pages) = await LayoutAsync(
                "<thead><tr><th>Head</th><th>Head</th></tr></thead>", 30, "<tr id='r{0}'><td>Row {0}</td><td>Value</td></tr>");

            Assert.True(pages >= 2);
            var (end, start) = Gaps(rows).First();

            var vertical = table.CollapsedBorderSegments!.Where(s => !s.IsHorizontal).ToList();
            Assert.All(vertical, s => Assert.False(s.Rect.Y < end - Tolerance && s.Rect.Y + s.Rect.Height > start + Tolerance));
        }

        // The start of the lines was read from the header, which stands where its last repeat put it, so the pages before had none. A row that goes on
        // across a break drew its lines through the footer and the header repeated there.
        [Theory]
        [InlineData("<thead><tr><td colspan='2'>Head</td></tr></thead>", 12)]
        [InlineData("<tfoot><tr><td colspan='2'>Foot</td></tr></tfoot>", 12)]
        [InlineData("<thead><tr><td colspan='2'>Head</td></tr></thead><tfoot><tr><td colspan='2'>Foot</td></tr></tfoot>", 12)]
        [InlineData("<thead><tr><td colspan='2'>Head</td></tr></thead><tfoot><tr><td colspan='2'>Foot</td></tr></tfoot>", 2)]
        public async Task TheVerticalLines_StandBesideTheRowsOfEveryPage_AndNotInTheRepeatedGroups(string groups, int rowCount)
        {
            var lines = string.Concat(Enumerable.Repeat("<div>line</div>", rowCount == 2 ? 40 : 7));
            var (table, rows, pages) = await LayoutAsync(groups, rowCount, "<tr id='r{0}'><td>Row {0}</td><td>" + lines + "</td></tr>");
            Assert.True(pages >= 3, "the table has to run over several pages, or this asserts nothing");

            var middle = table.CollapsedBorderSegments!.Where(s => !s.IsHorizontal).GroupBy(s => Math.Round(s.Rect.X)).OrderBy(line => line.Key).ElementAt(1)
                .Select(s => (Top: s.Rect.Y, Bottom: s.Rect.Y + s.Rect.Height)).ToList();
            var repeated = table.Boxes.OfType<CssProxyBox>().Select(proxy => (Top: proxy.Location.Y, Bottom: proxy.ActualBottom)).ToList();
            // Those a repeated group stands on are only moved from there when the page is drawn.
            var words = rows.SelectMany(WordsUnder).Where(word => !repeated.Any(group => word.Top < group.Bottom && word.Bottom > group.Top)).ToList();
            Assert.True(words.Count > 60, $"{words.Count} words");

            Assert.All(words, word => Assert.Contains(middle, line => line.Top <= word.Top + Tolerance && line.Bottom >= word.Bottom - Tolerance));
            Assert.All(repeated, group => Assert.DoesNotContain(middle, line => line.Top < group.Bottom - Tolerance && line.Bottom > group.Top + Tolerance));
        }

        // The outer line of a repeated header was centred on the top of its page, so half of it closed the row that goes on at the foot of the page before, and later only the
        // other half was drawn. The header now goes down by the first half, as in Chromium: the line is whole and begins at the top of the page.
        [Fact]
        public async Task TheLinesOfARepeatedGroup_StayOnItsPage()
        {
            var lines = string.Concat(Enumerable.Repeat("<div>line</div>", 40));
            var (table, _, _) = await LayoutAsync("<thead><tr><td colspan='2'>Head</td></tr></thead>", 2, "<tr id='r{0}'><td>Row {0}</td><td>" + lines + "</td></tr>");
            var headers = table.Boxes.OfType<CssProxyBox>().ToList();
            Assert.True(headers.Count >= 3, "the header has to be repeated, or this asserts nothing");

            foreach (var header in headers.Skip(1))
            {
                var pageTop = headers[0].Location.Y - 0.5 + 210 * Math.Round((header.Location.Y - headers[0].Location.Y) / 210);
                Assert.Equal(pageTop + 0.5, header.Location.Y, 2);
                Assert.DoesNotContain(header.SourceBox.CollapsedBorderSegments!, s => s.Rect.Y < pageTop - 0.01 && s.Rect.Y + s.Rect.Height > pageTop + 0.01);
                Assert.Contains(header.SourceBox.CollapsedBorderSegments!, s => s.IsHorizontal && Math.Abs(s.Rect.Y - pageTop) < 0.01 && Math.Abs(s.Rect.Height - 1) < 0.01);
            }
        }

        private static IEnumerable<CssRect> WordsUnder(CssBox box) => box.Words.Where(word => !word.IsSpaces).Concat(box.Boxes.SelectMany(WordsUnder));

        [Fact]
        public async Task ASpanningFirstRow_DoesNotRemoveTheVerticalLineBelowIt()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<table id='t' style='border-collapse:collapse'><tr><td colspan='2' style='border:1pt solid #000'>Title</td></tr>" +
                "<tr><td style='border:1pt solid #000'>a</td><td style='border:1pt solid #000'>b</td></tr></table>"));

            var table = LayoutHarness.FindById(root, "t")!;

            Assert.Contains(table.CollapsedBorderSegments!, s => !s.IsHorizontal && s.Rect.Y > table.Location.Y + 1);
        }
    }
}

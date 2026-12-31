using PeachBrackets.Html.Dom;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS 2.1 section 17.6.2: the borders of row groups are among those a line of a collapsed table is chosen from. Those of <c>thead</c> and <c>tfoot</c> were left out of the choice, so
    /// the outer ones of the usual style of books (<c>thead { border-top; border-bottom }</c>) were not drawn, and the line under the header was drawn lower by their widths, over the
    /// first row. Places and lines as in Chromium.
    /// </summary>
    public class CollapsedRowGroupBordersTests
    {
        private static async Task<(CssBox Table, CssBox Root)> LayoutAsync(string css, int rows, string size = "200pt 400pt")
        {
            var body = string.Concat(Enumerable.Range(0, rows).Select(i => $"<tr id='r{i}'><td>{i}"));
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(
                $"<!DOCTYPE html><style>@page{{size:{size};margin:10pt}}body{{margin:0;font:10pt/14pt Arial}}td,th{{padding:0}}table{{border-collapse:collapse}}{css}</style>" +
                $"<table id='t'><thead><tr><th>h</thead><tbody>{body}</tbody><tfoot><tr><td>f</tfoot></table>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);
            return (LayoutHarness.FindById(root, "t")!, root);
        }

        private static List<CollapsedBorderSegment> LinesOf(CssBox table) =>
            [.. table.CollapsedBorderSegments!
                .Concat(table.Boxes.OfType<CssProxyBox>().Select(copy => copy.SourceBox).Distinct().SelectMany(group => group.CollapsedBorderSegments!))
                .Where(line => line.IsHorizontal)];

        [Theory]
        [InlineData("thead{border-top:4pt solid red;border-bottom:2pt solid}tfoot{border-bottom:4pt solid red}", "0-4 18-20 62-66")]
        [InlineData("thead,tfoot{border-top:2pt solid}", "0-2 44-46")]
        [InlineData("tbody{border-top:2pt solid;border-bottom:2pt solid}", "14-16 44-46")]
        public async Task TheLinesOfHeaderAndFooter_AreDrawnOnTheirEdges(string css, string expected)
        {
            var (table, _) = await LayoutAsync(css, 2);
            var top = table.Location.Y;
            var lines = LinesOf(table).Select(line => (Top: line.Rect.Y - top, Bottom: line.Rect.Y + line.Rect.Height - top)).Distinct().OrderBy(line => line.Top);

            Assert.Equal(expected, string.Join(" ", lines.Select(line => FormattableString.Invariant($"{line.Top:0.#}-{line.Bottom:0.#}"))));
        }

        [Fact]
        public async Task TheLineUnderTheHeader_IsAboveTheFirstRow()
        {
            var (table, root) = await LayoutAsync("thead{border-top:6pt solid;border-bottom:6pt solid}", 2);
            var word = LayoutHarness.Descendants(LayoutHarness.FindById(root, "r0")!).SelectMany(box => box.Words).First();
            var lines = LinesOf(table);

            Assert.Equal(2, lines.Count);
            Assert.All(lines, line => Assert.True(line.Rect.Y + line.Rect.Height <= word.Top + 0.01, $"{line.Rect} over {word.Top}"));
        }

        // On a further page the outer line of the header is whole as well: half of it was left out above the top of the page.
        [Fact]
        public async Task TheLineOverARepeatedHeader_IsWholeOnEveryPage()
        {
            var (table, _) = await LayoutAsync("thead{border-top:4pt solid;border-bottom:2pt solid}", 40, "200pt 200pt");
            var headers = table.Boxes.OfType<CssProxyBox>().Where(copy => copy.SourceBox.HtmlTag!.Name == "thead").ToList();

            Assert.True(headers.Count >= 3);
            foreach (var header in headers)
                Assert.Equal(4, Assert.Single(LinesOf(table), line => Math.Abs(line.Rect.Y + 2 - header.Location.Y) < 0.01).Rect.Height, 2);
        }

        // In the separated model only a table and its cells have borders (section 17.6.1): one on a repeated header takes no room.
        [Fact]
        public async Task ABorderOfTheHeader_TakesNoRoomInTheSeparatedModel()
        {
            var plain = await LayoutAsync("table{border-collapse:separate}", 40, "200pt 200pt");
            var bordered = await LayoutAsync("table{border-collapse:separate}thead,tfoot{border:9pt solid}", 40, "200pt 200pt");

            Assert.Equal(PlacesIn(plain.Table), PlacesIn(bordered.Table));

            static List<(double, double)> PlacesIn(CssBox table) => [.. table.Boxes.Select(box => (box.Location.Y, box.ActualBottom))];
        }
    }
}

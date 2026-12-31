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
    /// A table that goes on from column to column breaks between its rows and repeats its header and footer in every column
    /// (<see href="https://www.w3.org/TR/css-tables-3/#fragmentation">css-tables-3 §6</see>), as it does from page to page.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, two columns of 120pt, and every row and line is 20pt high: eight to a column.</remarks>
    public class MulticolTableRowsTests
    {
        private const string Head = "<thead><tr><th>H</th><th>h</th></tr></thead>";
        private const string Foot = "<tfoot><tr><td>F</td><td>f</td></tr></tfoot>";

        [Fact]
        public async Task HeaderAndFooter_AreInEveryColumn_OfEveryPage()
        {
            var columns = await ColumnsAsync($"<table>{Head}{Foot}<tbody>{Rows(1, 24)}</tbody></table>");

            Assert.Equal(["H r1 r2 r3 r4 r5 r6 F", "H r7 r8 r9 r10 r11 r12 F", "H r13 r14 r15 r16 r17 r18 F", "H r19 r20 r21 r22 r23 r24 F"], columns);
        }

        [Fact]
        public async Task HeaderWithoutARow_IsNotLeftAtTheFootOfAColumn()
        {
            var columns = await ColumnsAsync($"<p>{Lines("p", 6)}</p><table>{Head}{Foot}<tbody>{Rows(1, 18)}</tbody></table>");

            Assert.Equal(["p1 p2 p3 p4 p5 p6", "H r1 r2 r3 r4 r5 r6 F", "H r7 r8 r9 r10 r11 r12 F", "H r13 r14 r15 r16 r17 r18 F"], columns);
        }

        /// <summary>The caption moves with the table, which the box around it begins with: the break before the table is the one before that box.</summary>
        [Theory]
        [InlineData("", "")]
        [InlineData("<section><div>", "</div></section>")]
        public async Task CaptionWithoutARow_IsNotLeftAtTheFootOfAColumn(string open, string close)
        {
            var columns = await ColumnsAsync($"<p>{Lines("p", 7)}</p>{open}<table><caption>C</caption><tbody>{Rows(1, 23)}</tbody></table>{close}");

            Assert.Equal(["p1 p2 p3 p4 p5 p6 p7", "C r1 r2 r3 r4 r5 r6 r7", "r8 r9 r10 r11 r12 r13 r14 r15", "r16 r17 r18 r19 r20 r21 r22 r23"], columns);
        }

        [Fact]
        public async Task RowHigherThanTheRoomLeft_GoesToTheNextColumnWhole_WhenItAvoidsBreaks()
        {
            var columns = await ColumnsAsync($"<table><tbody>{Rows(1, 6)}<tr style='break-inside: avoid'><td>{Lines("a", 4)}</td><td>x</td></tr>{Rows(7, 26)}</tbody></table>");

            Assert.Equal(["r1 r2 r3 r4 r5 r6", "a1 a2 a3 a4 r7 r8 r9 r10", "r11 r12 r13 r14 r15 r16 r17 r18", "r19 r20 r21 r22 r23 r24 r25 r26"], columns);
        }

        [Fact]
        public async Task RowsKeptWithTheNextOne_GoToTheNextColumnWithIt()
        {
            var columns = await ColumnsAsync(
                $"<table><tbody>{Rows(1, 6)}{Rows(7, 8, "break-after: avoid")}{Rows(9, 30)}</tbody></table>");

            Assert.Equal(["r1 r2 r3 r4 r5 r6", "r7 r8 r9 r10 r11 r12 r13 r14", "r15 r16 r17 r18 r19 r20 r21 r22", "r23 r24 r25 r26 r27 r28 r29 r30"], columns);
        }

        [Theory]
        [InlineData("break-after: column", "")]
        [InlineData("", "break-before: column")]
        public async Task ForcedColumnBreakBesideARow_IsTaken(string ofTheThird, string ofTheFourth)
        {
            var columns = await ColumnsAsync($"<table>{Head}<tbody>{Rows(1, 2)}{Rows(3, 3, ofTheThird)}{Rows(4, 4, ofTheFourth)}{Rows(5, 24)}</tbody></table>");

            Assert.Equal(["H r1 r2 r3", "H r4 r5 r6 r7 r8 r9 r10", "H r11 r12 r13 r14 r15 r16 r17", "H r18 r19 r20 r21 r22 r23 r24"], columns);
        }

        /// <summary>
        /// The cell began in the column before, and its content ended there: the row that ends its span is as high as its own cells, and the box of the cell
        /// goes on beside it.
        /// </summary>
        [Fact]
        public async Task CellOverRowsOfTwoColumns_HasItsBoxInBoth_AndMakesNoRowHigher()
        {
            var (container, columns) = await LayAsync(
                $"<table><tbody>{Rows(1, 7)}<tr><td id='s' rowspan='3'>s</td><td>x</td></tr><tr><td>x</td></tr><tr><td>x</td></tr>{Rows(8, 27)}</tbody></table>");

            Assert.Equal(["r1 r2 r3 r4 r5 r6 r7 s", "r8 r9 r10 r11 r12 r13", "r14 r15 r16 r17 r18 r19 r20", "r21 r22 r23 r24 r25 r26 r27"], columns);

            var boxes = All(container.FragmentTree!.Fragmentainers[0].Root).Where(fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "s").Select(fragment => fragment.Rect).ToList();
            Assert.Equal([(20d, 160d, 20d), (160d, 20d, 40d)], boxes.Select(box => (Math.Round(box.X), Math.Round(box.Y), Math.Round(box.Height))).Distinct().Order());
        }

        /// <summary>
        /// The content of a cell over several rows is in two columns: aligned in the second one, all of its lines were moved, and those of the first column
        /// were drawn on the next page as well. The cell keeps its last two lines together (<c>widows</c>, css-break-3 section 3.3), as Chromium prints it.
        /// </summary>
        [Fact]
        public async Task ContentOfACellOverRows_CutByAColumn_IsNotAligned()
        {
            var columns = await ColumnsAsync(
                $"<table><tbody>{Rows(1, 13)}<tr><td rowspan='2'>{Lines("s", 4)}</td><td>x</td></tr><tr><td>{Lines("y", 8)}</td></tr>{Rows(14, 20)}</tbody></table>");

            Assert.Equal(["r1 r2 r3 r4 r5 r6 r7 r8", "r9 r10 r11 r12 r13 s1 s2", "s3 s4 y1 y2 y3 y4 y5 y6 y7 y8", "r14 r15 r16 r17 r18 r19 r20"], columns);
        }

        /// <summary>
        /// The row that ends a column is as high as what it has there: the lines after the break held the places of the measurement, and the cell beside them was
        /// aligned below the footer.
        /// </summary>
        [Fact]
        public async Task CellBesideOneThatIsCut_IsAlignedInWhatTheRowHasInTheColumn()
        {
            var (container, columns) = await LayAsync(
                $"<table>{Foot}<tbody>{Rows(1, 5)}<tr><td id='s' style='vertical-align: middle'>s</td><td>{Lines("a", 4)}<br><ruby>a5<rt>an</rt></ruby><br>a6</td></tr>{Rows(6, 23)}</tbody></table>");

            Assert.Equal("r1 r2 r3 r4 r5 s F a1 a2", columns[0]);
            // The boxes of a row that goes on reach down to the footer (css-tables-3 section 6.1), as in Chromium: 36pt was where the lines of the longer cell end.
            Assert.Equal((120d, 40d), HeightOf(container, "s", page: 0));
        }

        /// <summary>The content of a cell that spans rows of the next column too may be deeper here than its rows: the last of them ends with it, and the footer is below.</summary>
        [Fact]
        public async Task FooterIsBelowTheContentOfACellThatGoesOn()
        {
            var (container, columns) = await LayAsync(
                $"<table>{Foot}<tbody>{Rows(1, 4)}<tr><td id='s' rowspan='2'>{Lines("s", 3)}</td><td id='x'>x</td></tr><tr style='break-inside: avoid'><td>{Lines("a", 3)}</td></tr>{Rows(5, 20)}</tbody></table>");

            Assert.Equal("r1 r2 r3 r4 s1 s2 s3 F", columns[0]);
            Assert.Equal("r5 r6 r7 r8 F a1 a2 a3", columns[1]);
            Assert.Equal((100d, 60d), HeightOf(container, "s", page: 0));
            Assert.Equal((100d, 60d), HeightOf(container, "x", page: 0));
        }

        private static (double Top, double Height) HeightOf(HtmlContainerInt container, string id, int page) =>
            All(container.FragmentTree!.Fragmentainers[page].Root).Where(fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == id)
                .OrderBy(fragment => fragment.Rect.X).Select(fragment => (Math.Round(fragment.Rect.Y), Math.Round(fragment.Rect.Height))).First();

        /// <summary>
        /// Where a row goes on on the next page, only that page has its lines and the text after the table: the column that ends with the row had them too, below its foot.
        /// </summary>
        [Fact]
        public async Task TextOfTheNextPage_IsNotInTheColumnsOfThePageBefore()
        {
            var columns = await ColumnsAsync(
                $"<section><table><tbody>{Rows(1, 8)}<tr><td rowspan='2'>s</td><td>x</td></tr><tr><td>x</td></tr>{Rows(9, 11)}<tr><td>{Lines("a", 6)}</td><td>x</td></tr></tbody></table><p>{Lines("p", 5)}</p></section>");

            Assert.Equal("r1 r2 r3 r4 r5 r6 r7 r8", columns[0]);
            Assert.Equal("s r9 r10 r11 a1 a2 a3", columns[1]);
            Assert.Equal(["a4", "a5", "a6", "p1", "p2", "p3", "p4", "p5"], columns.Skip(2).SelectMany(column => column.Split(' ')));
        }

        /// <summary>A word that starts in the gap between two columns and reaches the second one overflows the first: both drew it.</summary>
        [Fact]
        public async Task WordFromTheGapBetweenTwoColumns_IsDrawnOnce()
        {
            var (container, _) = await LayAsync(
                "<div style='columns: 3'><table><tbody><tr><td>d</td><td>p</td></tr></tbody></table><table><tbody><tr><td>opdmoq </td><td>q</td></tr>"
                + "<tr><td>o</td><td>ibedz <ruby>xb<rt>vw</rt>yd<rt>u</rt></ruby> wvdyfug </td></tr></tbody></table></div>", "td { border: 1px solid; padding: 2px }", 276, 384, columns: 1, font: "12px/2 serif", spacing: "2px");
            var words = container.FragmentTree!.Fragmentainers.SelectMany(page => All(page.Root)).SelectMany(fragment => fragment.Words).Select(word => word.Word.Text).Where(text => text.Trim().Length > 0).ToList();

            Assert.Contains("vw", words);
            Assert.Equal(words.Distinct().Order(), words.Order());
        }

        /// <summary>
        /// The text of the first row has room above the footer that is repeated, its padding has not: the footer was drawn over the lower edge of the row. The table
        /// begins the next column (css-tables-3 section 6, css-break-3 section 4.4).
        /// </summary>
        [Fact]
        public async Task TableWhoseFirstRowHasNoRoomForItsPadding_BeginsTheNextColumn()
        {
            var (_, columns) = await LayAsync(
                $"<p style='margin-bottom: 5pt'>{Lines("p", 4)}</p><table><thead><tr><th>h</th><th>h</th></tr></thead><tfoot><tr><td>f</td><td>f</td></tr></tfoot><tbody>{Rows(1, 4)}</tbody></table>",
                "td, th { border: 0; padding: 0 0 6pt }");

            Assert.Equal(["p1 p2 p3 p4", "r1 r2 r3 r4"], columns);
        }

        private static string Rows(int from, int to, string style = "") =>
            string.Concat(Enumerable.Range(from, to - from + 1).Select(row => $"<tr style='{style}'><td>r{row}</td><td>x</td></tr>"));

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static async Task<List<string>> ColumnsAsync(string body) => (await LayAsync(body)).Columns;

        /// <summary>The words of every column that has any, from the top, without the <c>x</c> that fills a row's other cell and the second cells of the header and footer.</summary>
        private static async Task<(HtmlContainerInt Container, List<string> Columns)> LayAsync(string body, string css = "td, th { border: 0; padding: 0 }",
            double pageWidth = 300, double pageHeight = 200, int columns = 2, string font = "10pt/20pt serif", string spacing = "0")
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>body {{ margin: 0; font: {font} }} p {{ margin: 0 }} caption {{ text-align: left }} table {{ border-spacing: {spacing}; width: 100% }} {css}</style>"
                + $"<div style='columns: {columns}; column-gap: 20pt'>{body}</div>"), pageWidth: pageWidth, pageHeight: pageHeight, margin: 20);

            var texts = new List<string>();
            foreach (var page in container.FragmentTree!.Fragmentainers)
            {
                texts.AddRange(All(page.Root).SelectMany(fragment => fragment.Words)
                    .Where(word => word.Word.Text.Trim() is { Length: > 0 } and not ("x" or "h" or "f"))
                    .GroupBy(word => word.Rect.X < pageWidth / 2).OrderByDescending(column => column.Key)
                    .Select(column => string.Join(' ', column.OrderBy(word => word.Rect.X is > 60 and < 150 or > 200).ThenBy(word => word.Rect.Y).Select(word => word.Word.Text))));
            }

            return (container, texts);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

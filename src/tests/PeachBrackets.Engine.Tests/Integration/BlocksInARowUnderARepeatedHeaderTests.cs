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
    /// A block in a table cell that goes to the next page whole begins under the header the table repeats there (<see href="https://www.w3.org/TR/css-tables-3/#repeated-headers">css-tables-3 §6.2</see>),
    /// as the lines of a text that goes on do, and its cell and row go on there with it: it was laid out at the top of the page, under the header, and the rows after it began too high.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every line, row of the header and row of the footer is 20pt high.</remarks>
    public class BlocksInARowUnderARepeatedHeaderTests
    {
        private const string Avoiding = "<p style='break-inside: avoid'>b1<br>b2<br>b3</p>";

        [Theory]
        [InlineData(5, Avoiding, "b1@40 b2@60 b3@80")]
        [InlineData(5, "<h2>b1</h2><p>b2<br>b3</p>", "b1@40 b2@60 b3@80")]
        [InlineData(6, "<h2>b1</h2><p>b2<br>b3</p>", "b1@40 b2@60 b3@80")]
        [InlineData(5, "<h2>b1</h2>" + Avoiding, "b1@40 b1@60 b2@80 b3@100")]
        [InlineData(5, "<div><h2>b1</h2><p style='break-inside: avoid'>b2<br>b3</p></div>", "b1@40 b2@60 b3@80")]
        public async Task BlockThatGoesToTheNextPage_IsUnderTheHeader(int linesBefore, string block, string expected)
        {
            var next = expected.Split('@')[^1];

            Assert.Equal([$"H@20 {Lines(linesBefore)}", $"H@20 {expected} last@{int.Parse(next) + 20}"], await PagesAsync(Table($"<p>{Text(linesBefore)}</p>{block}")));
        }

        /// <summary>A heading that ends at the foot of the page is not left there: the paragraph after it begins the next page.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public async Task HeadingAtTheFoot_GoesWithTheParagraphAfterIt(int orphans)
        {
            Assert.Equal([Lines(7, 0), "b1@20 b2@40 b3@60"], await PagesAsync($"<p>{Text(7)}</p><h2>b1</h2><p style='orphans: {orphans}'>b2<br>b3</p>"));
        }

        /// <summary>The page after that one is filled under its own header too, and ends above its own footer.</summary>
        [Fact]
        public async Task TextAfterTheBlock_GoesOnUnderTheHeaderAndAboveTheFooterOfEachPage()
        {
            var pages = await PagesAsync(Table($"<p>{Text(4)}</p>{Avoiding}<p>{string.Join("<br>", Enumerable.Range(1, 8).Select(line => "c" + line))}</p>", "<tfoot><tr><td>F</td></tr></tfoot>"));

            Assert.Equal(
                [$"H@20 {Lines(4)} F@160", "H@20 b1@40 b2@60 b3@80 c1@100 c2@120 c3@140 F@160", "H@20 c4@40 c5@60 c6@80 c7@100 c8@120 last@140 F@160"], pages);
        }

        /// <summary>There is no page such a block would fit under the header, so it is not sent from page to page.</summary>
        [Fact]
        public async Task BlockThatFitsNoPageUnderTheHeader_IsCut()
        {
            var pages = await PagesAsync(Table($"<p>{Text(2)}</p><p style='break-inside: avoid'>{string.Join("<br>", Enumerable.Range(1, 8).Select(line => "b" + line))}</p>"));

            Assert.Equal(Enumerable.Range(1, 8).Select(line => "b" + line), string.Join(' ', pages).Split(' ').Select(word => word.Split('@')[0]).Where(word => word[0] == 'b'));
            Assert.InRange(pages.Count, 2, 3);
        }

        /// <summary>The words of a cell are moved when it is aligned; the pages before the one being filled are not emitted again for it, each time as many as there are.</summary>
        [Fact]
        public async Task CentredCells_DoNotEmitThePagesBeforeThemAgain()
        {
            var rows = string.Concat(Enumerable.Range(0, 60).Select(row => $"<tr><td rowspan='2' style='vertical-align: middle'>a{row}</td><td>{Text(3)}</td></tr><tr><td>{Text(3)}</td></tr>"));
            var (_, container) = await LayoutHarness.LayoutAsync(Document($"<table>{rows}</table>"), pageWidth: 240, pageHeight: 200, margin: 20);

            Assert.InRange(container.FragmentTree!.Fragmentainers.Count, 40, 80);
            Assert.True(container.CatchUpSlotEmits <= 3 * container.FragmentTree.Fragmentainers.Count, $"{container.CatchUpSlotEmits} pages were emitted again");
        }

        /// <summary>The columns a table goes on with are the ones it began with, though only the first page measures its cells.</summary>
        [Fact]
        public async Task ColumnsOfATableThatGoesOn_KeepTheirWidths()
        {
            var rows = string.Concat(Enumerable.Range(1, 30).Select(row => $"<tr><td id='n{row}'>{(row == 30 ? "the widest cell" : row)}</td><td>x</td></tr>"));
            var (root, _) = await LayoutHarness.LayoutAsync(Document($"<table style='width: auto'>{rows}</table>"), pageWidth: 240, pageHeight: 200, margin: 20);

            Assert.Single(Enumerable.Range(1, 30).Select(row => LayoutHarness.FindById(root, "n" + row)!.Size.Width).Distinct());
        }

        private static string Text(int lines) => string.Join("<br>", Enumerable.Range(1, lines).Select(line => "a" + line));

        private static string Lines(int lines, int above = 20) => string.Join(' ', Enumerable.Range(1, lines).Select(line => $"a{line}@{above + 20 * line}"));

        private static string Table(string cell, string foot = "") => $"<table><thead><tr><th>H</th></tr></thead>{foot}<tbody><tr><td>{cell}</td></tr><tr><td>last</td></tr></tbody></table>";

        private static string Document(string body) => LayoutHarness.Wrap(
            "<style>body, p, h2 { margin: 0; font: 10pt/20pt serif; orphans: 2; widows: 2 } table { border-spacing: 0; width: 100% } td, th { padding: 0; font: 10pt/20pt serif } h2 { break-after: avoid }</style>" + body);

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(Document(body), pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => word.Rect.Y).Select(word => $"{word.Word.Text}@{Math.Round(word.Rect.Y + word.Rect.Height / 2 - 10)}")))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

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

        /// <summary>A float goes on page by page as the text does, whether it stands between blocks or among the words of the cell, and the next row is under it. Its last two lines stay together (widows).</summary>
        [Theory]
        [InlineData("<p>{0}</p><div class='float'>{1}</div><p>m1<br>m2</p>")]
        [InlineData("{0}<br><span class='float'>{1}</span>m1<br>m2")]
        public async Task FloatOfACell_GoesOnUnderTheHeaderOfEachPage(string cell)
        {
            var pages = await PagesAsync(Table(string.Format(cell, Text(4), Text(11, "f"))));

            Assert.Equal(
                [$"H@20 {Lines(4)} f1@120 m1@120 f2@140 m2@140 f3@160", "H@20 f4@40 f5@60 f6@80 f7@100 f8@120 f9@140", "H@20 f10@40 f11@60 last@80"], pages);
        }

        /// <summary>A table in a cell with a header of its own: both headers are on every page with rows of it, and the text after it follows once.</summary>
        [Fact]
        public async Task TableOfACellWithAHeader_GoesOnUnderBothHeaders()
        {
            Assert.Equal(
                [$"H@20 {Lines(3)} K@100 b1@120 b2@140 b3@160", "H@20 K@40 b4@60 b5@80 b6@100 b7@120 b8@140 b9@160", "H@20 K@40 b10@60 b11@80 c1@100 last@120"],
                await PagesAsync(Table($"<p>{Text(3)}</p>{Nested(11)}<p>c1</p>")));
        }

        /// <summary>And above both footers, where both tables have one.</summary>
        [Fact]
        public async Task TableOfACellWithAHeaderAndAFooter_EndsAboveBothFooters()
        {
            const string InnerFoot = "<tfoot><tr><td>G</td></tr></tfoot>";

            Assert.Equal(
                [$"H@20 {Lines(2)} K@80 b1@100 b2@120 G@140 F@160", "H@20 K@40 b3@60 b4@80 b5@100 b6@120 G@140 F@160", "H@20 K@40 b7@60 G@80 c1@100 last@120 F@140"],
                await PagesAsync(Table($"<p>{Text(2)}</p>{Nested(7, InnerFoot)}<p>c1</p>", "<tfoot><tr><td>F</td></tr></tfoot>")));
        }

        /// <summary>A table with no room for its header and a first row, or that may not break, begins under the header of the next page, with the heading above it.</summary>
        [Theory]
        [InlineData(3, "style='break-inside: avoid'", "")]
        [InlineData(6, "", "")]
        [InlineData(5, "", "<h2>h</h2>")]
        public async Task TableOfACellWithoutRoom_BeginsUnderTheHeaderOfTheNextPage(int linesBefore, string attributes, string heading)
        {
            var top = heading.Length > 0 ? 60 : 40;

            Assert.Equal(
                [$"H@20 {Lines(linesBefore)}", $"H@20 {(heading.Length > 0 ? "h@40 " : "")}K@{top} b1@{top + 20} b2@{top + 40} b3@{top + 60} b4@{top + 80} c1@{top + 100}{(heading.Length > 0 ? "" : " last@160")}"],
                (await PagesAsync(Table($"<p>{Text(linesBefore)}</p>{heading}{Nested(4, attributes: attributes)}<p>c1</p>")))[..2]);
        }

        /// <summary>A figure whose picture alone is taller than what is left of the page: the pass had stepped on to the next page before the figure was asked to go there.</summary>
        [Fact]
        public async Task FigureWithoutRoom_IsUnderTheHeaderAndAboveTheFooter()
        {
            Assert.Equal(
                [$"H@20 {Lines(4)} F@160", "H@20 b1@100 c1@120 last@140 F@160"],
                await PagesAsync(Table($"<p>{Text(4)}</p><div style='break-inside: avoid'><div style='height: 60pt'></div><p>b1</p></div><p>c1</p>", "<tfoot><tr><td>F</td></tr></tfoot>")));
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

        private static string Text(int lines, string name = "a") => string.Join("<br>", Enumerable.Range(1, lines).Select(line => name + line));

        private static string Nested(int rows, string foot = "", string attributes = "") =>
            $"<table {attributes}><thead><tr><th>K</th></tr></thead>{foot}<tbody>{string.Concat(Enumerable.Range(1, rows).Select(row => $"<tr><td>b{row}</td></tr>"))}</tbody></table>";

        private static string Lines(int lines, int above = 20) => string.Join(' ', Enumerable.Range(1, lines).Select(line => $"a{line}@{above + 20 * line}"));

        private static string Table(string cell, string foot = "") => $"<table><thead><tr><th>H</th></tr></thead>{foot}<tbody><tr><td>{cell}</td></tr><tr><td>last</td></tr></tbody></table>";

        private static string Document(string body) => LayoutHarness.Wrap(
            "<style>body, p, h2 { margin: 0; font: 10pt/20pt serif; orphans: 2; widows: 2 } table { border-spacing: 0; width: 100% } td, th { padding: 0; font: 10pt/20pt serif } h2 { break-after: avoid } .float { float: left; width: 40% }</style>" + body);

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(Document(body), pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => word.Rect.Y).Select(word => $"{word.Word.Text}@{Math.Round(word.Rect.Y + word.Rect.Height / 2 - 10)}")))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

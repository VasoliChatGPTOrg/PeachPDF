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
    /// The footer a table repeats on every page (<see href="https://www.w3.org/TR/css-tables-3/#repeated-headers">css-tables-3 §6.2</see>) closes the rows of that page:
    /// it is under the last of them, and the line that ends the table there has room on the page.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every row is 20pt high without its lines.</remarks>
    public class TableFooterUnderTheRowsTests
    {
        private const string Head = "<thead><tr><th>H</th></tr></thead>";
        private const string Foot = "<tfoot><tr><td>F</td></tr></tfoot>";

        [Fact]
        public async Task Footer_IsUnderTheLastRowOfThePage_WhereTheNextOneDidNotFit()
        {
            var pages = await PagesAsync($"<div style='height: 10pt'></div><table>{Head}{Foot}{Rows(1, 10)}</table>");

            Assert.Equal(["H@30 r1@50 r2@70 r3@90 r4@110 r5@130 F@150", "H@20 r6@40 r7@60 r8@80 r9@100 r10@120 F@140"], pages);
        }

        /// <summary>A row that goes on on the next page fills this one down to the footer, which is at the foot.</summary>
        [Fact]
        public async Task Footer_IsAtTheFoot_WhereARowGoesOn()
        {
            var pages = await PagesAsync($"<table>{Head}{Foot}{Rows(1, 1)}<tr><td>{string.Join("<br>", Enumerable.Range(1, 8).Select(i => "a" + i))}</td></tr></table>");

            Assert.Equal(["H@20 r1@40 a1@60 a2@80 a3@100 a4@120 a5@140 F@160", "H@20 a6@40 a7@60 a8@80 F@100"], pages);
        }

        /// <summary>
        /// The next row is forced to another page while a cell over several rows still has text: the footer is under that text, which reaches lower than the rows
        /// that are here. It was printed over it.
        /// </summary>
        [Fact]
        public async Task Footer_IsUnderTheTextOfACellOverSeveralRows_WhereTheNextRowIsForcedToAnotherPage()
        {
            var text = string.Join("<br>", Enumerable.Range(1, 8).Select(i => "a" + i));
            var pages = await PagesAsync(
                $"<div style='height: 20pt'></div><table>{Head}{Foot}<tr><td rowspan='2'>{text}</td><td>r1</td></tr><tr style='break-before: page'><td>r9</td></tr></table>");

            Assert.Equal(["H@40 a1@60 r1@60 a2@80 a3@100 a4@120 a5@140 F@160", "H@20 a6@40 a7@60 a8@80 F@100", "H@20 r9@40 F@60"], pages);
        }

        /// <summary>The lines are 4pt thick and centred on the edges of the rows: the sixth row of 24pt would end 1pt above the foot, which is no room for the half of the line under it.</summary>
        [Theory]
        [InlineData("", "r1 r2 r3 r4 r5")]
        [InlineData(Foot, "r1 r2 r3 r4 F")]
        public async Task LineBelowTheLastRow_HasRoomOnThePage(string foot, string firstPage)
        {
            var (container, pages) = await LayAsync($"<table>{foot}{Rows(1, 7)}</table>", "td { border: 4pt solid }", pageHeight: 187);

            Assert.Equal(firstPage, string.Join(' ', pages[0].Select(word => word.Text)));
            Assert.Equal(2, container.FragmentTree!.Fragmentainers.Count);

            var lines = All(container.FragmentTree.Fragmentainers[0].Root).SelectMany(fragment => fragment.Box.CollapsedBorderSegments ?? []).Where(line => line.Rect.Y < container.PageBottomOf(0)).ToList();
            Assert.Contains(lines, line => line.Rect.Width > line.Rect.Height && Math.Round(line.Rect.Y) == 140 && Math.Round(line.Rect.Height) == 4);
        }

        /// <summary>A table whose last line would reach over the foot made a page with nothing on it, or one that began with the text behind the table.</summary>
        [Fact]
        public async Task TableThatWouldEndOnTheFoot_TakesItsLastRowToTheNextPage()
        {
            var (container, pages) = await LayAsync($"<table>{Foot}{Rows(1, 5)}</table>", "td { border: 2pt solid }", pageHeight: 173.2);

            Assert.Equal(["r1 r2 r3 r4 F", "r5 F"], pages.Select(page => string.Join(' ', page.Select(word => word.Text))));
            Assert.Equal(2, container.FragmentTree!.Fragmentainers.Count);
        }

        private static string Rows(int from, int to) => string.Concat(Enumerable.Range(from, to - from + 1).Select(row => $"<tr><td>r{row}</td></tr>"));

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, pages) = await LayAsync(body, "td { border: 0 }", 200);
            return [.. pages.Select(page => string.Join(' ', page.Select(word => $"{word.Text}@{Math.Round(word.Top)}")))];
        }

        private static async Task<(HtmlContainerInt Container, List<List<(string Text, double Top)>> Pages)> LayAsync(string body, string css, double pageHeight)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>body {{ margin: 0; font: 10pt/20pt serif }} table {{ border-collapse: collapse; width: 100% }} td, th {{ padding: 0 }} {css}</style>{body}"),
                pageWidth: 300, pageHeight: pageHeight, margin: 20);

            var pages = container.FragmentTree!.Fragmentainers
                .Select(page => All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text.Trim().Length > 0)
                    .OrderBy(word => word.Rect.Y).Select(word => (word.Word.Text, word.Rect.Y + word.Rect.Height / 2 - 10)).ToList())
                .ToList();

            return (container, pages);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

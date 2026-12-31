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
    /// A line stays on a page where its text fits, so the space below it, a margin or a cell's padding can reach over the foot of the page. The rows after such a
    /// row begin the next page under the header the table repeats (<see href="https://www.w3.org/TR/css-tables-3/#repeated-headers">css-tables-3 §6.2</see>). They began
    /// that much below the top of the page, without the header.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every line and row is 20pt high.</remarks>
    public class RowEndingAtThePageFootTests
    {
        [Theory]
        [InlineData(1, "")]
        [InlineData(3, "")]
        [InlineData(3, "padding-bottom: 3pt")]
        [InlineData(0, "padding-bottom: 6pt")]
        public async Task SpaceBelowTheTextReachesOverTheFoot_TheNextRowIsUnderTheHeader(int above, string cell)
        {
            var pages = await PagesAsync($"<div style='height: {above}pt'></div>" + Table($"<td style='{cell}'>{Lines("a", 7)}</td>"));

            Assert.Equal(["H a1 a2 a3 a4 a5 a6 a7", "H@20 b1@40 b2@60"], [string.Join(' ', pages[0].Split(' ').Select(word => word.Split('@')[0])), pages[1]]);
            Assert.Equal(2, pages.Count);
        }

        /// <summary>The margin of a block in the cell, and of one in a flex item, which has the height the container gives it.</summary>
        [Theory]
        [InlineData("<p style='margin-bottom: 6pt'>{0}</p>")]
        [InlineData("<div style='display: flex'><div><p style='margin-bottom: 6pt'>{0}</p></div></div>")]
        [InlineData("<div style='display: grid'><div><p style='margin-bottom: 6pt'>{0}</p></div></div>")]
        public async Task MarginInTheCellReachesOverTheFoot_TheNextRowIsUnderTheHeader(string content)
        {
            Assert.Equal(
                ["H@20 a1@40 a2@60 a3@80 a4@100 a5@120 a6@140 a7@160", "H@20 b1@40 b2@60"],
                await PagesAsync(Table($"<td>{string.Format(content, Lines("a", 7))}</td>")));
        }

        /// <summary>The spacing between two rows (<c>border-spacing</c>) is not a row: the one after it takes its break too.</summary>
        [Fact]
        public async Task SpacingAfterTheRowReachesOverTheFoot_TheNextRowIsUnderTheHeader()
        {
            Assert.Equal(
                ["H@27 a1@54 a2@74 a3@94 a4@114 a5@134 a6@154", "H@20 b1@47 b2@74"],
                await PagesAsync(Table($"<td>{Lines("a", 6)}</td>", style: "border-spacing: 0 7pt")));
        }

        /// <summary>The foot of the rows is the top of the footer the table repeats.</summary>
        [Fact]
        public async Task SpaceReachesIntoTheRepeatedFooter_TheFooterIsAtTheFoot()
        {
            Assert.Equal(
                ["H@20 a1@40 a2@60 a3@80 a4@100 a5@120 a6@140 F@160", "H@20 b1@40 b2@60 F@80"],
                await PagesAsync(Table($"<td style='padding-bottom: 6pt'>{Lines("a", 6)}</td>", "<tfoot><tr><td>F</td></tr></tfoot>")));
        }

        /// <summary>
        /// A border or a background that reaches over the foot is drawn on the next page, under the header, and the last two lines of its text go there with it: there is no
        /// place for a break between a line and the edge of the box around it (css-break-3 section 4.1, class C). The strip of the box used to go on alone.
        /// </summary>
        [Theory]
        [InlineData("background: silver")]
        [InlineData("border-bottom: 1pt solid")]
        public async Task BoxInTheCellReachesOverTheFoot_GoesOnUnderTheHeader(string box)
        {
            var pages = await PagesAsync(Table($"<td><div style='padding-bottom: 6pt; {box}'>{Lines("a", 7)}</div></td>"));

            Assert.EndsWith("a5@120", pages[0], StringComparison.Ordinal);
            Assert.StartsWith("H@20 a6@40 a7@60 b1@8", pages[1], StringComparison.Ordinal);
            Assert.False(pages[1].StartsWith("H@20 a6@40 a7@60 b1@80", StringComparison.Ordinal));
        }

        private static string Table(string row, string foot = "", string style = "") =>
            $"<table style='{style}'><thead><tr><th>H</th></tr></thead><tbody><tr>{row}</tr><tr><td>b1</td></tr><tr><td>b2</td></tr></tbody>{foot}</table>";

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body, p { margin: 0; font: 10pt/20pt serif } table { border-spacing: 0; width: 100% } td, th { padding: 0; font: 10pt/20pt serif }</style>" + body),
                pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X)
                .Select(word => $"{word.Word.Text}@{Math.Round(word.Rect.Y + word.Rect.Height / 2 - 10)}")))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

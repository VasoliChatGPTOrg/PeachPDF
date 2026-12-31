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
    /// What is not divided in the columns of a multi-column box: a box that avoids a break inside it, which balanced columns have to be high enough for, and a
    /// heading with what follows it (<see href="https://www.w3.org/TR/css-break-3/#breaking-rules">css-break-3 §4</see>).
    /// </summary>
    /// <remarks>
    /// The page has 160pt between its margins, two columns of 120pt, and every line is 20pt high: eight to a column. The columns expected are those of
    /// Chromium, which found the differences in random book-like documents (https://github.com/VasoliChatGPTOrg/BookProof/issues/450).
    /// </remarks>
    public class WhatStaysTogetherInColumnsTests
    {
        private const string Picture =
            "<img src='data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==' style='width:60pt;height:60pt;display:block'>";

        private const string Whole = "break-inside: avoid";

        [Theory]
        [InlineData($"<div style='{Whole}'>", "</div>", "a1 a2 a3 a4|q1 q2")]
        [InlineData($"<table><tr style='{Whole}'><td>", "</td></tr></table>", "a1 a2 a3 a4|q1 q2")]
        [InlineData($"<table><tr><td style='{Whole}'>", "</td></tr></table>", "a1 a2 a3 a4|q1 q2")]
        [InlineData($"<section><ul><li style='{Whole}'>", "</li></ul></section>", "a1 a2 a3 a4|q1 q2")]
        [InlineData("<div>", "</div>", "a1 a2 a3|a4 q1 q2")]
        public async Task BalancedColumns_AreHighEnoughForWhatIsNotDivided(string open, string close, string expected)
        {
            var columns = await ColumnsAsync($"{open}{Lines("a", 4)}{close}<p>{Lines("q", 2)}</p>", fill: "balance");

            Assert.Equal(expected.Split('|'), columns);
        }

        /// <summary>A row needs the room of the header above it, too, and that of one header however many columns have repeated it.</summary>
        [Fact]
        public async Task BalancedColumns_AreHighEnoughForARowUnderItsHeader()
        {
            var columns = await ColumnsAsync(
                $"<table><thead><tr><th>H</th></tr></thead>{Row("a", 7)}{Row("b", 7)}{Row("c", 2)}{Row("d", 3)}</table>", fill: "balance");

            Assert.Equal(["H a1 a2 a3 a4 a5 a6 a7", "H b1 b2 b3 b4 b5 b6 b7", "H c1 c2", "H d1 d2 d3"], columns);
        }

        /// <summary>One that no column has room for is divided, and makes no column higher.</summary>
        [Fact]
        public async Task BoxHigherThanThePage_IsDivided()
        {
            var columns = await ColumnsAsync($"<div style='{Whole}'>{Lines("a", 10)}</div>", fill: "balance");

            Assert.Equal(["a1 a2 a3 a4 a5", "a6 a7 a8 a9 a10"], columns);
        }

        [Theory]
        [InlineData($"<figure>{Picture}", "</figure>")]
        [InlineData($"<figure style='{Whole}'>{Picture}", "</figure>")]
        [InlineData($"<div><div>{Picture}", "</div></div>")]
        [InlineData($"<div style='{Whole}'>", "<br>z2<br>z3</div>")]
        [InlineData($"<section style='{Whole}; border: 1pt solid; padding: 2pt'>", "<br>z2<br>z3</section>")]
        [InlineData($"<ul><li style='{Whole}'>", "<br>z2<br>z3</li></ul>")]
        [InlineData($"<div style='display: flex'><div style='{Whole}'>", "<br>z2<br>z3</div></div>")]
        [InlineData($"<section><div style='display: grid'><div style='{Whole}'>", "<br>z2<br>z3</div></div></section>")]
        [InlineData($"<div style='display: flex'><div>{Picture}</div><div>{Picture}", "</div></div>")]
        public async Task Heading_BeginsTheColumnOfWhatFollowsIt(string open, string close)
        {
            var columns = await ColumnsAsync($"<p>{Lines("p", 5)}</p><h2>G</h2><h3>H</h3>{open}z{close}");

            Assert.Equal("p1 p2 p3 p4 p5", columns[0]);
            Assert.StartsWith("G H z", columns[1]);
        }

        /// <summary>The headings that have no room there with it stay, the first of them first.</summary>
        [Theory]
        [InlineData(6, "p1 p2 p3 p4", "G H z1")]
        [InlineData(7, "p1 p2 p3 p4 G", "H z1")]
        [InlineData(8, "p1 p2 p3 p4 G H", "z1")]
        public async Task HeadingWithoutRoomBesideWhatFollowsIt_StaysWhereItIs(int lines, string first, string second)
        {
            var columns = await ColumnsAsync($"<p>{Lines("p", 4)}</p><h2>G</h2><h3>H</h3><div style='{Whole}'>{Lines("z", lines)}</div>");

            Assert.Equal(first, columns[0]);
            Assert.StartsWith(second, columns[1]);
        }

        /// <summary>
        /// The height of columns that end on a later page is looked for between one that was too low and the whole page: the columns were left as high as the page.
        /// </summary>
        [Fact]
        public async Task ColumnsThatEndOnALaterPage_AreBalanced()
        {
            var columns = await ColumnsAsync($"<p style='line-height: 10pt'>{Lines("a", 62)}</p>", fill: "balance");

            Assert.Equal([16, 16, 15, 15], columns.Select(column => column.Split(' ').Length));
        }

        private static string Row(string name, int lines) => $"<tr style='{Whole}'><td>{Lines(name, lines)}</td></tr>";

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(number => name + number));

        /// <summary>The words of every column that holds any, from the first page on.</summary>
        private static async Task<List<string>> ColumnsAsync(string content, string fill = "auto")
        {
            const string Style =
                "p, figure, ul, h2, h3 { margin: 0 } ul { list-style: none; padding: 0 } h2, h3 { font: inherit; break-after: avoid } table { border-spacing: 0 } th, td { padding: 0; font-weight: normal }";
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>{Style}</style><div style='columns: 2; column-gap: 20pt; column-fill: {fill}; font: 10pt/20pt Arial; orphans: 1; widows: 1'>{content}</div>"),
                pageWidth: 300, pageHeight: 200, margin: 20);

            return
            [
                .. container.FragmentTree!.Fragmentainers
                    .SelectMany((page, index) => All(page.Root).SelectMany(fragment => fragment.Words)
                        .Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                        .Select(word => (Page: index, word.Rect, word.Word.Text)))
                    .GroupBy(word => (word.Page, IsRight: word.Rect.X > 150))
                    .OrderBy(column => column.Key.Page).ThenBy(column => column.Key.IsRight)
                    .Select(column => string.Join(' ', column.OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X).Select(word => word.Text)))
            ];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

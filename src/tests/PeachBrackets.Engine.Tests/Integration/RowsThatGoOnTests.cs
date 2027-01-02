using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Paint;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A table row that goes on over the foot of a page (css-tables-3 section 6.1): the box of every cell goes on with it, the shorter ones empty, and what follows the table
    /// stands below the longest. The places are those Chromium prints.
    /// </summary>
    /// <remarks>The pages have room for eight lines of 20pt.</remarks>
    public class RowsThatGoOnTests
    {
        private const double PageHeight = 200;

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static string Table(string first, string second, string row = "", string groups = "") =>
            $"<p>p</p><table>{groups}<tr style='{row}'><td id='a'>{first}</td><td id='b'>{second}</td></tr></table><p>z</p>";

        [Theory]
        [InlineData("top")]
        [InlineData("middle")]
        [InlineData("bottom")]
        [InlineData("baseline")]
        public async Task AShorterCell_BeginsAtItsTop(string align)
        {
            var (_, _, pages) = await LayAsync(Table("s", Lines("b", 9), $"vertical-align:{align}"));

            Assert.Equal(["p@20 s@40 b1@40 b2@60 b3@80 b4@100 b5@120 b6@140 b7@160", "b8@20 b9@40 z@60"], pages);
        }

        /// <summary>In a row that ends on its page it is aligned as ever.</summary>
        [Theory]
        [InlineData("top", 40)]
        [InlineData("middle", 80)]
        [InlineData("bottom", 120)]
        public async Task AShorterCellOfARowOnOnePage_IsAligned(string align, int top)
        {
            var (_, _, pages) = await LayAsync(Table("s", Lines("b", 5), $"vertical-align:{align}"));

            Assert.Equal([$"p@20 s@{top} b1@40 b2@60 b3@80 b4@100 b5@120 z@140"], pages);
        }

        /// <summary>The rows a cell spans are the pieces it would be aligned in: on two pages, at the end of its rows or between them, its content stays at the top.</summary>
        [Theory]
        [InlineData("middle", 1, 9, "p@20 s@40 b1@40 c1@60 c2@80 c3@100 c4@120 c5@140 c6@160 | c7@20 c8@40 c9@60 z@80")]
        [InlineData("bottom", 1, 9, "p@20 s@40 b1@40 c1@60 c2@80 c3@100 c4@120 c5@140 c6@160 | c7@20 c8@40 c9@60 z@80")]
        // Three lines have no place for a break that leaves two on either side (orphans and widows, css-break-3 section 3.3), also where <br> ends them, so the row goes on whole.
        [InlineData("bottom", 5, 3, "p@20 s@40 b1@40 b2@60 b3@80 b4@100 b5@120 | c1@20 c2@40 c3@60 z@80")]
        [InlineData("bottom", 5, 4, "p@20 s@40 b1@40 b2@60 b3@80 b4@100 b5@120 c1@140 c2@160 | c3@20 c4@40 z@60")]
        [InlineData("middle", 1, 4, "p@20 s@80 b1@40 c1@60 c2@80 c3@100 c4@120 z@140")]
        [InlineData("bottom", 1, 4, "p@20 s@120 b1@40 c1@60 c2@80 c3@100 c4@120 z@140")]
        public async Task ACellOverSeveralRows_BeginsAtItsTopWhereTheyAreOnTwoPages(string align, int first, int second, string expected)
        {
            var (_, _, pages) = await LayAsync(
                $"<p>p</p><table><tr><td rowspan='2' style='vertical-align:{align}'>s</td><td>{Lines("b", first)}</td></tr><tr><td>{Lines("c", second)}</td></tr></table><p>z</p>");

            Assert.Equal(expected, string.Join(" | ", pages));
        }

        /// <summary>The cell ends on the first page or on a later one: its borders go down to the foot of every page the row fills, and to the end of the row on the last.</summary>
        [Theory]
        [InlineData(2, "")]
        [InlineData(10, "")]
        [InlineData(10, "border-collapse:collapse")]
        public async Task TheBoxOfAShorterCell_GoesAsFarAsTheRow(int lines, string table)
        {
            var (root, container, pages) = await LayAsync(Table(Lines("a", lines), Lines("b", 18)), $"td{{border-width:0 1pt;border-style:solid}} table{{{table}}}");
            Assert.Equal(3, pages.Count);

            var (shorter, longer) = (LayoutHarness.FindById(root, "a")!, LayoutHarness.FindById(root, "b")!);

            foreach (var page in container.FragmentTree!.Fragmentainers)
            {
                var foot = page.SlotIndex < 2 ? PageHeight - 20 : BottomOf(page, longer);
                Assert.Equal(foot, BottomOf(page, shorter), 1);
            }
        }

        /// <summary>
        /// Only a cell over several rows goes on: the rows after its first stay beside it as long as they have room, and the next page goes on with both. They all
        /// began on that page, below the empty rest of the first row, or after it where the cell fills more pages.
        /// </summary>
        [Theory]
        [InlineData(9, "", 1, "p@20 s1@40 s2@60 s3@80 s4@100 s5@120 s6@140 s7@160 b@40 c1@60 d1@80 | s8@20 s9@40 z@60")]
        [InlineData(17, "", 1, "p@20 s1@40 s2@60 s3@80 s4@100 s5@120 s6@140 s7@160 b@40 c1@60 d1@80 | s8@20 s9@40 s10@60 s11@80 s12@100 s13@120 s14@140 s15@160 | s16@20 s17@40 z@60")]
        [InlineData(9, "", 7, "p@20 s1@40 s2@60 s3@80 s4@100 s5@120 s6@140 s7@160 b@40 c1@60 c2@80 c3@100 c4@120 c5@140 | s8@20 s9@40 c6@20 c7@40 d1@60 z@80")]
        [InlineData(9, "break-before:page", 1, "p@20 s1@40 s2@60 s3@80 s4@100 s5@120 s6@140 s7@160 b@40 c1@60 | s8@20 s9@40 d1@20 z@60")]
        [InlineData(9, "break-inside:avoid", 7, "p@20 s1@40 s2@60 s3@80 s4@100 s5@120 s6@140 s7@160 b@40 | s8@20 s9@40 c1@20 c2@40 c3@60 c4@80 c5@100 c6@120 c7@140 d1@160 | z@20")]
        public async Task TheRowsBesideACellThatGoesOn_StayBesideIt(int lines, string row, int second, string expected)
        {
            foreach (var isLast in new[] { false, true })
            {
                var (span, first) = ($"<td rowspan='3' style='vertical-align:top'>{Lines("s", lines)}</td>", "<td>b</td>");
                var (_, _, pages) = await LayAsync(
                    $"<p>p</p><table><tr>{(isLast ? first + span : span + first)}</tr><tr style='{(second > 1 ? row : "")}'><td>{Lines("c", second)}</td></tr>"
                    + $"<tr style='{(second > 1 ? "" : row)}'><td>d1</td></tr></table><p>z</p>");

                Assert.Equal(expected.Split(' ', '|').Order(), string.Join(" | ", pages).Split(' ', '|').Order());
                Assert.Equal(expected.Count(static c => c == '|'), pages.Count - 1);
            }
        }

        /// <summary>
        /// A cell with forced breaks is laid out over several pages at once, and the other one goes on page by page after it. What follows the table began below the other one, over
        /// the rest of the first.
        /// </summary>
        [Theory]
        [InlineData("<p class='after'>x</p><p class='after'>y</p><p>v</p>")]
        [InlineData("<p class='after'>x</p><div class='after'></div><p>v</p>")]
        public async Task WhatFollowsTheTable_IsBelowACellThatEndsPagesLater(string cell)
        {
            var (_, _, pages) = await LayAsync(Table($"<div style='height:120pt'>a</div><p>{Lines("c", 4)}</p>", cell), ".after{break-after:page}");

            Assert.Equal(3, pages.Count);
            Assert.EndsWith("v@20 z@40", pages[2]);
            Assert.StartsWith("c1@20 c2@40 c3@60 c4@80", pages[1]);
            Assert.DoesNotContain("z", pages[0] + pages[1]);
        }

        /// <summary>
        /// The paragraph would leave too few lines behind and goes to the next page whole. That page is filled again for its note, and the paragraph begins on it a second time:
        /// its last line was printed over the first, the others being counted for the page before.
        /// </summary>
        [Theory]
        [InlineData("display:flex;flex-direction:column")]
        [InlineData("display:flex")]
        [InlineData("display:grid")]
        [InlineData("")]
        public async Task AParagraphOfAnItemThatMovesToAPageWithANote_IsThereOnce(string display)
        {
            var (_, _, pages) = await LayAsync(
                $"<div style='{display}'><div><p>{Lines("a", 6)}</p><p>{Lines("b", 2)}<br><span style='display:inline-block'>i</span></p></div></div><p>z<span style='float:footnote'>n</span></p>");

            Assert.Equal(2, pages.Count);
            Assert.Equal("a1@20 a2@40 a3@60 a4@80 a5@100 a6@120", pages[0]);
            Assert.StartsWith("b1@20 b2@40 i@60 z@80", pages[1]);
        }

        // Cut at the foot of the page, as it is painted.
        private static double BottomOf(FragmentainerFragment page, CssBox box) =>
            Math.Min(PageHeight - 20, All(page.Root).Where(fragment => fragment.Box == box).SelectMany(fragment => fragment.Lines).Max(line => BoxDecorationGeometry.For(box, line).ClipRect.Bottom));

        private static async Task<(CssBox Root, HtmlContainerInt Container, List<string> Pages)> LayAsync(string body, string css = "")
        {
            var (root, container) = await LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap($"<style>body{{margin:0;font:10pt/20pt serif}}p{{margin:0}}table{{border-spacing:0}}td{{padding:0}}{css}</style>{body}"), pageWidth: 240, pageHeight: PageHeight, margin: 20);

            return (root, container,
            [
                .. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root)
                    .SelectMany(fragment => fragment.Words)
                    .Where(word => !string.IsNullOrWhiteSpace(word.Word.Text))
                    .Select(word => $"{word.Word.Text}@{Math.Floor((word.Rect.Y - 20) / 20) * 20 + 20}")))
            ]);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

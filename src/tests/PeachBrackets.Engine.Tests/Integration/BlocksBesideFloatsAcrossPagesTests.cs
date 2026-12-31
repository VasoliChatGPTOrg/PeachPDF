using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A block that keeps clear of floats (CSS 2.1 section 9.5) still does on the page it goes on on, and the rows of a table that moved there are laid out once when its
    /// footnotes make the page be filled again. In all of them words were printed over each other.
    /// </summary>
    public class BlocksBesideFloatsAcrossPagesTests
    {
        private const string Style = "<style>body{margin:0;font:12px/20px serif}p,h2{margin:0}h2{font-size:12px}table{border-spacing:0}td{padding:0}</style>";
        private const string Note = "<span style='float:footnote'>note</span>";

        private static string Words(int count, string prefix) => string.Join(' ', Enumerable.Range(0, count).Select(index => $"{prefix}{index}"));

        /// <summary>The float has no room on its page and begins the next one, and so do the headings the block begins with, together with their text.</summary>
        [Theory]
        [InlineData("overflow:hidden")]
        [InlineData("display:flow-root")]
        [InlineData("display:flex")]
        public Task TheFloatBeginsTheNextPage(string display) => AssertNoWordsOverEachOtherAsync(
            $"<div style='height:170px'>a</div><blockquote><div style='float:left;width:40%'>{Words(12, "f")}</div>"
            + $"<div style='{display}'><div style='flex:1'><h2>{Words(6, "h")}</h2><h2>{Words(5, "i")}</h2>{Words(60, "w")}</div></div></blockquote>");

        /// <summary>A second float stands below the first, on the page the block goes on on.</summary>
        [Fact]
        public Task ALowerFloatStandsOnTheNextPage() => AssertNoWordsOverEachOtherAsync(
            $"<div style='height:100px'>a</div><div style='float:left;width:30%'>{Words(24, "f")}</div><div style='float:left;clear:both;width:45%'>{Words(12, "g")}</div>"
            + $"<div style='overflow:hidden'><p>{Words(150, "w")}</p></div>");

        /// <summary>A table in a cell goes to the next page whole, where the note of another row takes room: that page is filled a second time, with the whole table again.</summary>
        [Theory]
        [InlineData(170)]
        [InlineData(150)]
        [InlineData(130)]
        public Task ATableInACellThatMovesToAPageWithANote(int above) => AssertNoWordsOverEachOtherAsync(
            $"<div style='height:{above}px'>a</div><table style='width:100%'><tr><td style='width:120px'><table><tr><td>c<td>x {Words(30, "w")}</table><td>b"
            + $"<tr><td>b{Note}<td>{Words(20, "z")}</table>");

        /// <summary>
        /// What has no room beside a float that goes on over the foot of the page, or is cleared past it, stands below the end of the float on the next page
        /// (css-break-3 section 4.4). A table began at the top of that page, over the float; as the first in its block it did so too, and other blocks were lost.
        /// </summary>
        [Theory]
        [InlineData("{0}{1}")]
        [InlineData("{0}<div>{1}</div>")]
        [InlineData("{0}<div style='border:2px solid;padding:4px'><div>{1}</div></div>")]
        [InlineData("{0}<ul><li>{1}</li></ul>")]
        [InlineData("<div>{0}<p>p</p></div><div>{1}</div>")]
        [InlineData("<div style='display:flex'><div style='width:100%'>{0}<div>{1}</div></div></div>")]
        public async Task WhatStandsBelowAFloatThatGoesOn(string body)
        {
            foreach (var below in new[]
            {
                $"<table style='width:240px'><tr><td>{Words(12, "w")}</td><td>x</td></tr></table>", $"<table style='width:240px'><thead><tr><th>h</th></tr></thead><tr><td>{Words(12, "w")}</td></tr></table>",
                $"<div style='overflow:hidden;width:240px'>{Words(12, "w")}</div>", $"<p style='clear:left'>{Words(12, "w")}</p>"
            })
            {
                var pages = await AssertNoWordsOverEachOtherAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, body,
                    $"<div style='float:left;width:40%'>{Words(80, "f")}</div>", below) + "<p>z</p>");

                var words = pages.SelectMany((page, index) => All(page.Root).SelectMany(static fragment => fragment.Words).Select(word => (Page: index, word.Rect.Y, word.Word.Text))).ToList();
                var (endPage, endTop, _) = words.Single(static word => word.Text == "f79");
                var (page, top, _) = words.Single(static word => word.Text == "w0");
                Assert.Equal((1, endPage), (endPage, page));
                Assert.InRange(top, endTop + 14, endTop + 40);
                Assert.Single(words, static word => word.Text == "z");
            }
        }

        /// <summary>
        /// The float and the table after it both go to the next page, where the table stands beside the float or, too wide for that, below it. It kept the place it had
        /// beside nothing at the foot and lay over the float, which a picture and a table at the end of a page easily make.
        /// </summary>
        [Theory]
        [InlineData("", "", "h@80,0 r@80,1 f@80,3 z@0,4")]
        [InlineData("border-collapse:collapse", "", "h@80,0 r@80,1 f@80,3 z@0,4")]
        [InlineData("width:300px", "", "h@0,3 r@0,4 f@0,6 z@0,7")]
        [InlineData("width:100px;margin-left:auto", "", "h@247,0 r@247,1 f@247,3 z@0,4")]
        [InlineData("", "<p>p</p>", "h@80,0 r@80,1 f@80,3 z@0,4")]
        public async Task ATableThatGoesToThePageOfTheFloat(string style, string between, string expected)
        {
            var body = $"<div style='height:170px'>a</div><div style='float:left;width:80px'>g0<br>g1<br>g2</div>{between}"
                + $"<table style='{style}'><thead><tr><td>h</td></tr></thead><tr><td>r</td></tr><tr><td>s</td></tr><tfoot><tr><td>f</td></tr></tfoot></table><p>z</p>";
            var pages = await AssertNoWordsOverEachOtherAsync(body);

            Assert.Equal(2, pages.Count);
            Assert.Equal(expected, string.Join(' ', All(pages[1].Root).SelectMany(static fragment => fragment.Words).Where(static word => word.Word.Text is "h" or "r" or "f" or "z")
                .Select(static word => $"{word.Word.Text}@{System.Math.Round((word.Rect.X - 20) / 0.75)},{System.Math.Floor((word.Rect.Y - 20) / 15)}")));
        }

        private static async Task<IReadOnlyList<FragmentainerFragment>> AssertNoWordsOverEachOtherAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(Style + body), pageWidth: 300, pageHeight: 200, margin: 20);
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.True(pages.Count > 1);

            foreach (var page in pages)
            {
                var words = All(page.Root).SelectMany(static fragment => fragment.Words).Where(static word => !string.IsNullOrWhiteSpace(word.Word.Text)).ToList();

                for (var first = 0; first < words.Count; first++)
                {
                    for (var second = first + 1; second < words.Count; second++)
                    {
                        var (a, b) = (words[first].Rect, words[second].Rect);
                        var isOver = a.X + 0.5 < b.X + b.Width && b.X + 0.5 < a.X + a.Width && a.Y + 2 < b.Y + b.Height && b.Y + 2 < a.Y + a.Height;
                        Assert.False(isOver, $"'{words[first].Word.Text}' and '{words[second].Word.Text}' are at the same place");
                    }
                }
            }

            return pages;
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

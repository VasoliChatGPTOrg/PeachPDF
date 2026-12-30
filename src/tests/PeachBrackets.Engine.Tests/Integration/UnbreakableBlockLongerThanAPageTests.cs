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
    /// A <c>break-inside: avoid</c> block that fits no page is broken all the same (<see href="https://www.w3.org/TR/css-break-3/#unforced-breaks">css-break-3 §4.3</see>).
    /// It goes to the next page for that only where it is broken less there: moved from the top of a page to the top of the next, it left a part of a page blank, and
    /// moved with the lines it had on two pages already it had one of them across the page foot, printed on both.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every line is 20pt high.</remarks>
    public class UnbreakableBlockLongerThanAPageTests
    {
        /// <summary>Its first line is at the top of the second page. The margin above it is on the first, so it begins there by its place.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task BlockWhoseContentBeginsThePage_StaysThere(bool inACell)
        {
            var body = $"<p>{Lines("a", 7)}</p><blockquote style='margin-top: 8pt; break-inside: avoid'><div style='break-inside: avoid'><p>{Lines("b", 3)}</p>"
                       + $"<p style='margin-top: 5pt'>{Lines("c", 6)}</p></div></blockquote><p>d1</p>";

            Assert.Equal(
                ["a1@20 a2@40 a3@60 a4@80 a5@100 a6@120 a7@140", "b1@20 b2@40 b3@60 c1@85 c2@105 c3@125 c4@145", "c5@20 c6@40 d1@60"],
                await PagesAsync(inACell ? $"<table><tbody><tr><td>{body}</td></tr></tbody></table>" : body));
        }

        [Fact]
        public async Task BlockAtTheTopOfAPage_StaysThere()
        {
            Assert.Equal(
                ["a1@20", "b1@20 b2@40 b3@60 b4@80 b5@100 b6@120 b7@140 b8@160", "b9@20 b10@40 d1@60"],
                await PagesAsync($"<p>a1</p><div style='break-before: page; break-inside: avoid'><p>{Lines("b", 5)}</p><p>{Lines("b", 5, 6)}</p></div><p>d1</p>"));
        }

        /// <summary>One in the middle of a page goes to the next, where more of it is together.</summary>
        [Fact]
        public async Task BlockInTheMiddleOfAPage_GoesToTheNext()
        {
            Assert.Equal(
                ["a1@20 a2@40", "b1@20 b2@40 b3@60 b4@80 b5@100 b6@120 b7@140 b8@160", "b9@20 b10@40 d1@60"],
                await PagesAsync($"<p>{Lines("a", 2)}</p><div style='break-inside: avoid'><p>{Lines("b", 5)}</p><p>{Lines("b", 5, 6)}</p></div><p>d1</p>"));
        }

        private static string Lines(string name, int count, int from = 1) => string.Join("<br>", Enumerable.Range(from, count).Select(line => name + line));

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body, p, blockquote { margin: 0; font: 10pt/20pt serif } table { border-spacing: 0; width: 100% } td { padding: 0; font: 10pt/20pt serif }</style>" + body),
                pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X)
                .Select(word => $"{word.Word.Text}@{Math.Round(word.Rect.Y + word.Rect.Height / 2 - 10)}")))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An inline-block whose content has a forced line break is an atomic inline with lines of its own (css-display-3 section 2.3): the break ends its line, not the line of the
    /// block it sits in. These guard against its words being flowed into that block's lines, where a <c>&lt;br&gt;</c> broke the outer line.
    /// </summary>
    public class InlineBlockForcedBreakTests
    {
        [Theory]
        [InlineData("aa<br>bb")]
        [InlineData("aa<br>bb<br>cc")]
        [InlineData("<span>aa<br>bb</span>")]
        public async Task ABreakInsideAnInlineBlock_DoesNotEndTheOuterLine(string content)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body{margin:0} #c{display:inline-block;width:100pt;border:2pt solid} #x{font:12pt/12pt sans-serif}</style>"
                + $"<div id='x'>before <div id='c'>{content}</div> after</div>"));

            var outer = LayoutHarness.FindById(root, "x")!;
            var inner = LayoutHarness.FindById(root, "c")!;

            Assert.Single(outer.LineBoxes);
            Assert.True(inner.LineBoxes.Count >= 2, $"the inline-block holds its own lines, had {inner.LineBoxes.Count}");
        }

        [Fact]
        public async Task ABreakInsideAnInlineBlock_KeepsTheBlocksBorderAroundAllItsLines()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body{margin:0} #c{display:inline-block;width:100pt;border:2pt solid;font:12pt/12pt sans-serif}</style><div><div id='c'>aa<br>bb<br>cc</div></div>"));

            var inner = LayoutHarness.FindById(root, "c")!;

            Assert.True(inner.ActualBottom - inner.Location.Y >= 36, "the box is at least three lines tall");
            Assert.Equal(inner.ClientLeft - inner.ActualBorderLeftWidth, inner.Location.X, 0.5);
        }

        /// <summary>
        /// The box does not split across pages (css-break-3 section 4.1): the line it is on goes to the next page with all of it. Its lines were flowed into the lines of the
        /// paragraph where it had no room at the foot, and those after the first were drawn on no page.
        /// </summary>
        [Theory]
        [InlineData(5, "a1 a2 a3 a4 a5 m1 m2 f1 f2 f3 n1", "n2 n3")]
        [InlineData(6, "a1 a2 a3 a4 a5 a6 m1", "m2 f1 f2 f3 n1 n2 n3")]
        [InlineData(7, "a1 a2 a3 a4 a5 a6 a7 m1", "m2 f1 f2 f3 n1 n2 n3")]
        [InlineData(8, "a1 a2 a3 a4 a5 a6 a7 a8 m1", "m2 f1 f2 f3 n1 n2 n3")]
        public async Task TheBoxAtTheFootOfAPage_GoesToTheNextWithItsLine(int linesBefore, params string[] pages)
        {
            Assert.Equal(pages, await PagesAsync($"<p>{Lines("a", linesBefore)}</p><p>m1<br>m2 <span class='b'>{Lines("f", 3)}</span> n1<br>n2<br>n3</p>"));
        }

        /// <summary>In columns the box goes to the next column, or to the first of the next page, the same way.</summary>
        [Theory]
        [InlineData(6, "a1 a2 a3 a4 a5 a6 m1 m2 m3 m4 f1 f2 f3 n1", "n2 n3")]
        [InlineData(7, "a1 a2 a3 a4 a5 a6 a7 m1 m2 m3", "m4 f1 f2 f3 n1 n2 n3")]
        public async Task TheBoxInColumns_GoesToTheNextColumnWithItsLine(int linesBefore, params string[] pages)
        {
            Assert.Equal(pages, await PagesAsync($"<p>{Lines("a", linesBefore)}</p><div style='columns: 2'><p>{Lines("m", 4)} <span class='b'>{Lines("f", 3)}</span> n1<br>n2<br>n3</p></div>"));
        }

        /// <summary>A box taller than a page has nowhere to go: its lines are on both pages, each once.</summary>
        [Fact]
        public async Task TheBoxTallerThanAPage_GoesOnWithItsLines()
        {
            var pages = await PagesAsync($"<p>a1 <span class='b'>{Lines("f", 12)}</span> n1</p>");

            Assert.Equal(["a1", .. Enumerable.Range(1, 12).Select(line => "f" + line), "n1"], string.Join(' ', pages).Split(' '));
            Assert.Equal(2, pages.Count);
        }

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        /// <summary>The words of each page of 150pt between its margins, from the top, where a line is 16pt.</summary>
        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body{margin:0;font:10pt/16pt serif;orphans:1;widows:1}p{margin:0 0 3pt}.b{display:inline-block}</style>" + body), pageWidth: 240, pageHeight: 190, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', WordsOf(page.Root)))];
        }

        private static IEnumerable<string> WordsOf(BoxFragment box) =>
            box.Words.Select(word => word.Word.Text!.Trim()).Where(text => text.Length > 0).Concat(box.Children.SelectMany(WordsOf));
    }
}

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
    /// A table that goes to the next page whole takes rows along that no pass has laid out yet, where a footnote in its first row ended the pass. Moving the box around a
    /// word was taken for placing the word, so the last words of a later row were printed on the page the table left too, as far down as the table was moved.
    /// </summary>
    public class TableMovedWithRowsNotLaidOutTests
    {
        [Fact]
        public async Task WordsOfARowThatIsNotLaidOutYet_AreNotOnThePageTheTableLeft()
        {
            const string row = "<p>y1<br>y2<br>y3<br>y4</p><p>z1<br>z2 <span style='display: inline-block; width: 20pt; height: 15pt'></span>, i</p>";

            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body, p { margin: 0; font: 10pt/20pt serif } table { border-spacing: 0; width: 100% } td, th { padding: 0; font: 10pt/20pt serif }</style>"
                + "<p>a1<br>a2<br>a3<br>a4<br>a5</p><table><caption>C</caption><thead><tr><th>H</th></tr></thead><tbody>"
                + "<tr><td>b1<br>b2<br>b3<br>b4<br>b5 <span style='float: footnote'>N</span></td></tr>"
                + $"<tr><td>v</td></tr><tr><td>{row}</td></tr></tbody><tfoot><tr><td>F</td></tr></tfoot></table>"),
                pageWidth: 240, pageHeight: 200, margin: 20);

            var pages = container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X).Select(word => word.Word.Text))).ToList();

            Assert.Equal("a1 a2 a3 a4 a5", pages[0]);
            Assert.Single(pages, page => page.Contains("z2", StringComparison.Ordinal));
            Assert.EndsWith("y1 y2 y3 y4 z1 z2 , i F", pages[^1], StringComparison.Ordinal);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

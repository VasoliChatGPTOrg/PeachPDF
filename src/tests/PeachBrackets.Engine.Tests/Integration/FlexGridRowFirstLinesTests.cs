using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A grid row or a flex line goes to the next page whole when the page has no room for what one of its items has to begin with: its first <c>orphans</c> lines
    /// (css-break-3 section 3.3), a heading with the lines after it, a picture. The item kept a line alone, or none at all while the text beside it stayed.
    /// </summary>
    public class FlexGridRowFirstLinesTests
    {
        private const string Picture = "<img alt='' style='display:block;width:30pt;height:50pt' src='data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAIAAAACUFjqAAAAEklEQVR4nGP4z8CABzGMSjNgCRYAt8pjnQuW8k0AAAAASUVORK5CYII='>";

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        // Pages of eight lines of 20pt.
        [Theory]
        [InlineData("display:grid;grid-template-columns:60pt 1fr", 7, "M", "<p>{4}</p>", "", "M b1 b2 b3 b4 z")]
        [InlineData("display:grid;grid-template-columns:60pt 1fr", 6, "M", "<p>{4}</p>", "M b1 b2", "b3 b4 z")]
        [InlineData("display:flex", 7, "M", "<p>{4}</p>", "", "M b1 b2 b3 b4 z")]
        [InlineData("display:flex", 6, "M", "<p>{4}</p>", "M b1 b2", "b3 b4 z")]
        [InlineData("display:flex", 6, "M", "<p style='orphans:3'>{5}</p>", "", "M b1 b2 b3 b4 b5 z")]
        [InlineData("display:flex", 6, "M", "<h3>H</h3><p>{5}</p>", "", "M H b1 b2 b3 b4 b5 z")]
        [InlineData("display:flex", 5, "M", "<h3>H</h3><p>{5}</p>", "M H b1 b2", "b3 b4 b5 z")]
        [InlineData("display:grid;grid-template-columns:60pt 1fr", 6, "M", Picture + "<p>{2}</p>", "", "M b1 b2 z")]
        [InlineData("display:flex;flex-direction:column", 6, "M", "<div><p>{4}</p></div>", "M", "b1 b2 b3 b4 z")]
        public async Task ARowWhoseItemsHaveNoRoomForTheirFirstLines_GoesOnWhole(string style, int linesAbove, string first, string second, string onTheFirstPage, string onTheSecondPage)
        {
            for (var count = 2; count <= 5; count++) second = second.Replace("{" + count + "}", Lines("b", count));

            Assert.Equal([Words(linesAbove, onTheFirstPage), onTheSecondPage], await PagesOf(
                $"<p>{Lines("a", linesAbove)}</p><div style='{style}'><div>{first}</div><div>{second}</div></div><p>z</p>"));
        }

        [Fact]
        public async Task ALaterRow_LeavesTheRowsAboveIt()
        {
            Assert.Equal(["a1 a2 K c1 c2 c3 c4 c5", "M b1 b2 b3"], await PagesOf(
                $"<p>{Lines("a", 2)}</p><div style='display:grid;grid-template-columns:60pt 1fr'><b>K</b><p>{Lines("c", 5)}</p><b>M</b><p>{Lines("b", 3)}</p></div>"));
        }

        [Fact]
        public async Task ARowTheNextPageHasNoRoomForEither_StaysWhereItIs()
        {
            var pages = await PagesOf($"<p>{Lines("a", 6)}</p><div style='display:flex'><div>M</div><p style='orphans:9'>{Lines("b", 12)}</p></div>");

            Assert.Contains("M", pages[0]);
            Assert.Equal(Enumerable.Range(1, 12).Select(line => "b" + line), pages.SelectMany(page => page.Split(' ')).Where(word => word.StartsWith('b')));
        }

        private static string Words(int linesAbove, string more) =>
            string.Join(' ', Enumerable.Range(1, linesAbove).Select(line => "a" + line).Concat(more.Length > 0 ? [more] : []));

        private static async Task<List<string>> PagesOf(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>p,h3{{margin:0;font-size:10pt}}h3{{break-after:avoid}}</style><div style='font:10pt/20pt serif'>{body}</div>"), pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page =>
                string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words).Select(word => word.Word.Text).Where(text => !string.IsNullOrWhiteSpace(text))))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

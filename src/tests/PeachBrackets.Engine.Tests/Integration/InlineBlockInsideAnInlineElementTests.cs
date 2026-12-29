using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An inline-block with lines of its own inside an inline element (a link, <c>b</c>, <c>u</c>). Aligning the line moved it twice, once as itself and once with the element around it, and
    /// the element's background, border and underline left it out.
    /// </summary>
    public class InlineBlockInsideAnInlineElementTests
    {
        private const string Block = "<span id=k style='display:inline-block'><b style='display:block'>up</b><b style='display:block'>down</b></span>";

        private static CssRect Word(CssBox root, string text) => Descendants(root).SelectMany(b => b.Words).First(w => w.Text == text);

        [Theory]
        [InlineData("before <a id=e>in {0} out</a> after")]
        [InlineData("before <a id=e>{0} out</a> after")]
        [InlineData("before <i><a id=e>{0} out</a></i> after")]
        public async Task ItsLastLineIsOnTheLineAroundIt(string html)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p>{string.Format(html, Block)}</p>"));

            Assert.Equal(Word(root, "before").Top, Word(root, "down").Top, 2);
            Assert.Equal(Word(root, "before").Top, Word(root, "out").Top, 2);
            Assert.Equal(Word(root, "before").Top, Word(root, "after").Top, 2);
        }

        [Theory]
        [InlineData("<a id=e style='{1}'>{0}</a>")]
        [InlineData("<a id=e style='{1}'>in {0}</a>")]
        [InlineData("<a id=e style='{1}'>{0} out</a>")]
        public async Task TheElementReachesAroundItAtTheHeightOfItsOwnText(string html)
        {
            const string style = "padding:0 6pt;border:1pt solid";
            var (root, _) = await LayoutAsync(Wrap($"<p>x {string.Format(html, Block, style)} y</p>"));
            var (plain, _) = await LayoutAsync(Wrap($"<p>x {string.Format(html, "text", style)} y</p>"));

            var element = FindById(root, "e")!;
            var block = FindById(root, "k")!;
            var rect = Assert.Single(element.Rectangles.Values);
            Assert.True(rect.Left <= block.Location.X - 7 + 0.01);
            Assert.True(rect.Right >= block.ActualRight + 7 - 0.01);
            Assert.Equal(Assert.Single(FindById(plain, "e")!.Rectangles.Values).Height, rect.Height, 1);
            Assert.InRange(Word(root, "down").Top, rect.Top - 0.5, rect.Bottom);
        }
    }
}

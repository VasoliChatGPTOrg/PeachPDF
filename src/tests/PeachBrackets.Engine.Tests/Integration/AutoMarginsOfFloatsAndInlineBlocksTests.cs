using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The <c>auto</c> margins of a float and of an atomic inline box are 0, whatever width it states (CSS 2.1 sections 10.3.5, 10.3.6, 10.3.9 and 10.3.10), and those of a block-level
    /// picture take the room it leaves as an ordinary block's do (sections 10.3.4 and 10.3.3). The places were measured in Chromium. Protects a float or an inline-block with
    /// <c>margin: 0 auto</c> and a width, which stood in the middle of the page, and a picture with one <c>auto</c> margin, which stayed at the left. The page area is 240pt wide.
    /// </summary>
    public class AutoMarginsOfFloatsAndInlineBlocksTests
    {
        private const string Picture = "<img id='a' style='{0}' src='data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2280%22 height=%2240%22/%3E'>";

        private static async Task<double> LeftOf(string body)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<div id='c'>{body}</div>"), pageWidth: 300, pageHeight: 400, margin: 30);
            var box = LayoutHarness.FindById(root, "a")!;
            return (box.IsImage ? box.Words[0].Left : box.Location.X) - LayoutHarness.FindById(root, "c")!.Location.X;
        }

        [Theory]
        [InlineData("float:left;width:60pt;margin:0 auto", 0)]
        [InlineData("float:left;max-width:60pt;margin:0 auto", 0)]
        [InlineData("float:left;width:25%;margin-left:auto", 0)]
        [InlineData("float:right;width:60pt;margin:0 auto", 180)]
        [InlineData("float:right;width:60pt;margin:0 20pt 0 auto", 160)]
        [InlineData("display:inline-block;width:60pt;margin:0 auto", 0)]
        [InlineData("display:inline-block;max-width:60pt;margin:0 auto", 0)]
        [InlineData("display:inline-flex;width:60pt;margin:0 auto", 0)]
        [InlineData("display:inline-grid;width:60pt;margin:0 auto", 0)]
        [InlineData("width:60pt;margin:0 auto", 90)]
        [InlineData("max-width:60pt;margin:0 auto", 90)]
        public async Task OfABox(string style, double left) =>
            Assert.Equal(left, await LeftOf($"<div id='a' style='{style}'><div style='width:60pt;height:20pt'></div></div>"), 1);

        // The picture is 60pt wide: 80 CSS pixels.
        [Theory]
        [InlineData("display:block;margin-left:auto", 180)]
        [InlineData("display:block;margin-right:auto", 0)]
        [InlineData("display:block;margin:0 auto", 90)]
        [InlineData("display:block;margin:0 20pt 0 auto", 160)]
        [InlineData("float:left;margin:0 auto", 0)]
        [InlineData("float:left;width:30pt;margin:0 auto", 0)]
        [InlineData("float:right;width:30pt;margin:0 auto", 210)]
        public async Task OfAPicture(string style, double left) => Assert.Equal(left, await LeftOf(string.Format(Picture, style)), 1);
    }
}

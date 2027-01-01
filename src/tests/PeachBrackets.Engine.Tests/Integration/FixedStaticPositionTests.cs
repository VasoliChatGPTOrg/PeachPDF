using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A positioned box whose two offsets on an axis are <c>auto</c> is at its static position there, where it would be in the flow (CSS 2.1 sections 10.3.7 and
    /// 10.6.4), a fixed one too, and in vertical text where the next block would begin. The places were measured in Chromium.
    /// </summary>
    public class FixedStaticPositionTests
    {
        private static async Task<CssBox> LayOut(string body)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 300, pageHeight: 400, margin: 30);
            return root;
        }

        private static CssBox Box(CssBox root, string id) => LayoutHarness.FindById(root, id)!;

        [Fact]
        public async Task AFixedBoxWithoutOffsetsIsWhereItIsWritten()
        {
            var root = await LayOut("<p id='p' style='margin:0'>text</p><div style='margin-left:40pt'><div id='a' style='position:fixed'>fixed</div></div>");

            Assert.Equal(70, Box(root, "a").Location.X, 1);
            Assert.Equal(Box(root, "p").ActualBottom, Box(root, "a").Location.Y, 1);
        }

        [Fact]
        public async Task AFixedBoxWithOneOffsetKeepsItsPlaceOnTheOtherAxis()
        {
            var root = await LayOut("<p style='margin:0'>text</p><div style='margin-left:40pt'><div id='a' style='position:fixed;top:50pt'>fixed</div></div>");

            Assert.Equal(70, Box(root, "a").Location.X, 1);
            Assert.Equal(80, Box(root, "a").Location.Y, 1);
        }

        [Fact]
        public async Task AFixedBoxOnALaterPageHasThePlaceItHasOnThatPage()
        {
            var root = await LayOut("<div style='height:340pt'></div><p style='margin:0;height:25pt'>text</p><div id='a' style='position:fixed'>fixed</div>");

            Assert.Equal(55, Box(root, "a").Location.Y, 1);
        }

        [Fact]
        public async Task AFixedBoxInALineIsAtItsPlaceOnTheLine()
        {
            var root = await LayOut("<p id='p' style='margin:0'>text <span id='a' style='position:fixed'>fixed</span></p>");

            var word = LayoutHarness.Descendants(Box(root, "p")).SelectMany(box => box.Words).First(word => word.Width > 0);
            Assert.InRange(Box(root, "a").Location.X, word.Right, word.Right + 5);
        }

        [Theory]
        [InlineData("vertical-rl", false, 110, 0)]
        [InlineData("vertical-rl", true, 90, 0)]
        [InlineData("vertical-lr", false, 0, 0)]
        [InlineData("vertical-lr", true, 20, 0)]
        [InlineData("sideways-lr", true, 20, 70)]
        public async Task InVerticalTextABoxWithoutOffsetsIsAfterTheBlockBefore(string mode, bool hasBlockBefore, double x, double y)
        {
            var before = hasBlockBefore ? "<div style='width:20pt'></div>" : "";
            var root = await LayOut(
                $"<div id='r' style='position:relative;width:120pt;height:90pt;writing-mode:{mode}'>{before}<div id='a' style='position:absolute;width:10pt;height:20pt'></div></div>");

            Assert.Equal(Box(root, "r").Location.X + x, Box(root, "a").Location.X, 1);
            Assert.Equal(Box(root, "r").Location.Y + y, Box(root, "a").Location.Y, 1);
        }
    }
}

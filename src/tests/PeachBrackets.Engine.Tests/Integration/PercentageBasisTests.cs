using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a percentage in a margin, a padding or a width refers to: the width of the containing block (CSS 2.1 sections 8.3, 8.4 and 10.2), which is the
    /// column of a table cell, the grid area of a grid item (css-grid-1 section 6.2) and the padding box of the positioned ancestor of an absolutely
    /// positioned box (CSS 2.1 section 10.1). Where a box is sized to its content it refers to nothing (css-sizing-3 section 5.2.1). The places were
    /// measured in Chromium. The page is 300pt wide with margins of 30pt.
    /// </summary>
    public class PercentageBasisTests
    {
        private static async Task<CssBox> LayOut(string body)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 300, pageHeight: 400, margin: 30);
            return root;
        }

        private static CssBox Box(CssBox root, string id) => LayoutHarness.FindById(root, id)!;

        private static double WordLeft(CssBox root, string id) =>
            LayoutHarness.Descendants(Box(root, id)).Prepend(Box(root, id)).SelectMany(box => box.Words).Where(word => word.Width > 0).Min(word => word.Left);

        private static double Width(CssBox box) => box.ActualRight - box.Location.X;

        [Theory]
        [InlineData("div", "")]
        [InlineData("section", "")]
        [InlineData("div", "background:#eee")]
        [InlineData("ul", "margin:0;padding:0")]
        public async Task AMarginAboveTheFirstChildOfABoxCounts(string tag, string style)
        {
            var root = await LayOut($"<p id='before' style='margin:0'>x</p><{tag} style='{style}'><h1 id='a' style='margin:10% 0 0'>title</h1></{tag}>");

            Assert.Equal(Box(root, "before").ActualBottom + 24, Box(root, "a").Location.Y, 1);
        }

        [Fact]
        public async Task AMarginAboveTheFirstChildCountsThroughMoreBoxes_AndTheGreaterWins()
        {
            var root = await LayOut(
                "<p id='before' style='margin:0'>x</p><div style='margin-top:5%'><div><h1 id='a' style='margin:10% 0 0'>title</h1></div></div>");

            Assert.Equal(Box(root, "before").ActualBottom + 24, Box(root, "a").Location.Y, 1);
        }

        [Theory]
        [InlineData("separate", "0")]
        [InlineData("collapse", "1pt")]
        public async Task ThePaddingOfACellIsOfItsTable_AndTheTableStaysInItsWidth(string borders, string line)
        {
            var root = await LayOut(
                $"<table id='t' style='border-collapse:{borders};border-spacing:0;width:100%'><tr><td id='a' style='border:{line} solid;padding-left:10%'>a</td><td style='border:{line} solid;padding:0'>b</td></tr></table>");

            Assert.Equal(240, Width(Box(root, "t")), 1);
            Assert.InRange(WordLeft(root, "a") - Box(root, "t").Location.X, 23.5, 25.5);
        }

        [Fact]
        public async Task APercentageInTheWidthOfAFixedLayoutCellIsOfItsContent()
        {
            var root = await LayOut(
                "<table style='table-layout:fixed;border-spacing:0;width:200pt'><tr><td id='a' style='width:50%;padding:0 15pt'>a</td><td id='b' style='padding:0'>b</td></tr></table>");

            Assert.Equal(130, Width(Box(root, "a")), 1);
            Assert.Equal(70, Width(Box(root, "b")), 1);
        }

        [Theory]
        [InlineData("padding:0 0 0 10%", 8, 120)]
        [InlineData("margin-left:10%", 8, 120)]
        public async Task ThePaddingAndMarginOfAGridItemAreOfItsArea(string style, double inset, double areaLeft)
        {
            var root = await LayOut(
                $"<div style='display:grid;grid-template-columns:120pt 80pt'><div>a</div><div id='b' style='{style}'>b</div></div>");

            Assert.Equal(30 + areaLeft + inset, WordLeft(root, "b"), 1);
        }

        [Fact]
        public async Task APercentageMinimumWidthOfAGridItemDoesNotWidenItsColumn()
        {
            var root = await LayOut(
                "<div style='display:grid;grid-template-columns:auto 100pt;justify-content:start'><div style='min-width:50%'><div style='width:40pt'>a</div></div><div id='b'>b</div></div>");

            Assert.Equal(70, Box(root, "b").Location.X, 1);
        }

        [Theory]
        [InlineData("absolute")]
        [InlineData("fixed")]
        public async Task ThePaddingOfAPositionedBoxIsOfItsContainingBlock_NotOfTheBlockItIsWrittenIn(string position)
        {
            var root = await LayOut($"<div style='width:50pt'><div id='a' style='position:{position};padding-left:10%'>a</div></div>");

            Assert.Equal(30 + 24, WordLeft(root, "a"), 1);
        }

        [Fact]
        public async Task TheMarginOfAPositionedBoxIsOfThePaddingBoxOfItsAncestor()
        {
            var root = await LayOut(
                "<div id='r' style='position:relative;width:100pt;padding:10pt'><div style='width:50pt'><div id='a' style='position:absolute;left:0;top:0;margin-left:10%'>a</div></div></div>");

            Assert.Equal(Box(root, "r").Location.X + 12, Box(root, "a").Location.X, 1);
        }

        [Theory]
        [InlineData("display:inline-block")]
        [InlineData("float:left")]
        [InlineData("display:inline-flex;flex-direction:column")]
        public async Task ABoxSizedToItsContentTakesAWidthWithAPercentageAsAuto(string style)
        {
            var root = await LayOut(
                $"<div><div id='a' style='{style}'><div style='width:calc(10% + 6pt)'><span>one two three four</span></div></div></div><span id='w'>one two three four</span>");

            var text = Box(root, "w");
            var words = LayoutHarness.Descendants(text).Prepend(text).SelectMany(box => box.Words).Where(word => word.Width > 0).ToList();
            Assert.Equal(words.Max(word => word.Right) - words.Min(word => word.Left), Width(Box(root, "a")), 1);
        }

        [Theory]
        [InlineData("inline-block")]
        [InlineData("inline-flex")]
        [InlineData("inline-grid")]
        public async Task AMaximumWidthHoldsABoxSizedToItsContentBelowItsLongestWord(string display)
        {
            var root = await LayOut($"<div><div id='a' style='display:{display};max-width:20pt'>wordwordword</div></div>");

            Assert.Equal(20, Width(Box(root, "a")), 1);
        }

        [Theory]
        [InlineData("min-width:60pt", 60)]
        [InlineData("max-width:30pt", 30)]
        [InlineData("", 40)]
        public async Task AnInlineGridIsAsWideAsItsTracksWithinItsStatedWidths(string style, double width)
        {
            var root = await LayOut($"<div><div id='a' style='display:inline-grid;grid-template-columns:20pt 20pt;{style}'><div>a</div><div>b</div></div></div>");

            Assert.Equal(width, Width(Box(root, "a")), 1);
        }

        [Fact]
        public async Task AnInlineFlexBoxGivesItsItemsTheSpaceOfItsMinimumWidth()
        {
            var root = await LayOut("<div><div id='a' style='display:inline-flex;min-width:90pt'><div id='b' style='flex:1'>a</div></div></div>");

            Assert.Equal(90, Width(Box(root, "b")), 1);
        }

        /// <summary>A percentage anywhere inside a box that is sized to its content adds nothing to its width, and refers to that width afterwards.</summary>
        [Theory]
        [InlineData("float:left", "padding-left:10%")]
        [InlineData("float:left", "margin-left:10%")]
        [InlineData("float:left", "display:inline-block;margin-left:10%")]
        [InlineData("float:left", "display:flex;padding-left:10%")]
        [InlineData("display:inline-block", "padding-left:10%")]
        [InlineData("display:inline-block", "margin-left:10%")]
        [InlineData("display:inline-block", "display:inline-block;margin-left:10%")]
        [InlineData("display:inline-block", "display:flex;padding-left:10%")]
        [InlineData("display:inline-flex", "padding-left:10%")]
        [InlineData("display:inline-flex", "margin-left:10%")]
        [InlineData("display:inline-flex", "display:inline-block;margin-left:10%")]
        [InlineData("display:inline-flex", "display:flex;padding-left:10%")]
        [InlineData("display:flex;width:max-content", "padding-left:10%")]
        [InlineData("display:flex;width:max-content", "margin-left:10%")]
        [InlineData("display:flex;width:max-content", "display:inline-block;margin-left:10%")]
        [InlineData("display:flex;width:max-content", "display:flex;padding-left:10%")]
        public async Task APercentageDeepInABoxSizedToItsContentAddsNothingToItsWidth(string outer, string inner)
        {
            var root = await LayOut($"<div id='c' style='{outer}'><div><div style='{inner}'><div id='a' style='width:100pt;height:10pt'></div></div></div></div>");

            Assert.Equal(100, Width(Box(root, "c")), 1);
            Assert.Equal(10, Box(root, "a").Location.X - Box(root, "c").Location.X, 1);
        }
    }
}

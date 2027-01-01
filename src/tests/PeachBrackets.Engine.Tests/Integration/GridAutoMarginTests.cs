using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// <c>auto</c> margins of a grid item take the room it leaves in its grid area, before its alignment does (css-grid-1 section 10.2): <c>margin: 0 auto</c> centers
    /// it, and it is not stretched. The places were measured in Chromium. Protects items that were stretched, or moved by the room of the whole grid. The grid is
    /// 240pt wide and its area 120pt by 60pt.
    /// </summary>
    public class GridAutoMarginTests
    {
        private static async Task<(CssBox Grid, CssBox Item)> LayOut(string item, string grid = "")
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id='g' style='display:grid;grid-template-columns:120pt 120pt;grid-auto-rows:60pt;{grid}'><div id='a' style='{item}'><div style='width:40pt;height:20pt'></div></div></div>"),
                pageWidth: 300, pageHeight: 400, margin: 30);
            return (LayoutHarness.FindById(root, "g")!, LayoutHarness.FindById(root, "a")!);
        }

        [Theory]
        [InlineData("margin:0 auto", 40, 40)]
        [InlineData("margin-left:auto", 80, 40)]
        [InlineData("margin-right:auto", 0, 40)]
        [InlineData("width:60pt;margin:0 auto", 30, 60)]
        [InlineData("width:50%;margin:0 auto", 30, 60)]
        [InlineData("max-width:30pt;margin:0 auto", 45, 30)]
        [InlineData("margin:0 auto;justify-self:end", 40, 40)]
        [InlineData("width:150pt;margin:0 auto", 0, 150)]
        [InlineData("margin:0 10pt 0 auto", 70, 40)]
        public async Task AcrossTheArea(string style, double left, double width)
        {
            var (grid, item) = await LayOut(style);

            Assert.Equal(left, item.Location.X - grid.Location.X, 1);
            Assert.Equal(width, item.ActualRight - item.Location.X, 1);
        }

        [Theory]
        [InlineData("margin:0 auto", 160)]
        [InlineData("margin-left:auto", 200)]
        [InlineData("margin-right:auto", 120)]
        public async Task AcrossTheArea_FromRightToLeft(string style, double left)
        {
            var (grid, item) = await LayOut(style, "direction:rtl");

            Assert.Equal(left, item.Location.X - grid.Location.X, 1);
        }

        [Theory]
        [InlineData("margin:auto 0", 20)]
        [InlineData("margin-top:auto", 40)]
        [InlineData("margin-bottom:auto", 0)]
        [InlineData("margin:auto 0;align-self:end", 20)]
        [InlineData("height:80pt;margin:auto 0", 0)]
        public async Task DownTheArea(string style, double top)
        {
            var (grid, item) = await LayOut(style);

            Assert.Equal(top, item.Location.Y - grid.Location.Y, 1);
        }
    }
}

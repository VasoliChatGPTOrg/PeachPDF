using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The preferred width of a box that is as wide as its content (CSS 2.1 section 10.3.5) where floats and block-level children stand in it. An independent
    /// formatting context is laid out beside a float (section 9.5), and inline content flows around it, so their widths add up; the box of any other block reaches
    /// below the float. Without that the block found no room beside the float it was measured with and moved below it. The widths are Chromium's, in pixels.
    /// </summary>
    public class BlocksBesideFloatsWidthTests
    {
        private const string Left = "<div style='float:left;width:60px'>f</div>";
        private const string Right = "<div style='float:right;width:40px'>r</div>";
        private const string Content = "<div style='width:50px'>c</div>";
        private const string Inline = "<span style='display:inline-block;width:50px'>c</span>";

        [Theory]
        [InlineData(Left + "<div style='display:flow-root'>" + Content + "</div>", 110)]
        [InlineData(Left + "<div style='overflow:hidden;margin-left:80px'>" + Content + "</div>", 130)]
        [InlineData(Left + "<div style='overflow:hidden;margin-left:20px'>" + Content + "</div>", 110)]
        [InlineData(Left + Right + "<div style='display:flow-root'>" + Content + "</div>", 150)]
        [InlineData(Left + Right + "<div style='display:flow-root;clear:left'>" + Content + "</div>", 100)]
        [InlineData(Left + "<div style='display:flow-root'>" + Content + "</div>" + Right + Content, 110)]
        [InlineData(Left + "<div style='display:flex'>" + Content + "</div>", 110)]
        [InlineData(Left + "<table style='border-collapse:collapse'><tr><td style='padding:0'>" + Content + "</td></tr></table>", 110)]
        [InlineData(Left + "<div style='columns:2;column-gap:10px'>" + Content + "</div>", 170)]
        [InlineData(Left + Inline + "<div>p</div>", 110)]
        [InlineData(Inline + Left + Inline + "<div>p</div>", 160)]
        [InlineData(Left + Content, 60)]
        [InlineData(Left + "<div><div style='display:flow-root'>" + Content + "</div></div>", 60)]
        public async Task WhatStandsBesideAFloatAddsItsWidth(string content, double pixels)
        {
            var (root, _) = await LayoutAsync(Wrap($"<div style='width:600px'><div id='f' style='float:left'>{content}</div></div>"));

            var box = FindById(root, "f")!;
            Assert.Equal(pixels * 0.75, box.ActualRight - box.Location.X, 1);
        }
    }
}

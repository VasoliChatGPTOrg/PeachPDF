using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Blocks of vertical text beside floats, and floats in vertical text. The expected places are those of Chromium.
    /// </summary>
    public class VerticalBlocksAndFloatsTests
    {
        // A formatting context beside a float in vertical text takes the room the float leaves along the lines, or goes on behind it (CSS 2.1 section 9.5, CSS Writing Modes 4 section 7.1).
        [Theory]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><div id='p' style='overflow:hidden;width:20px'></div></div>", 100, 30, 20, 50)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:right;width:20px;height:30px'></div><div id='p' style='overflow:hidden;width:20px'></div></div>", 100, 0, 20, 50)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><div id='p' style='overflow:hidden;width:20px;height:60px'></div></div>", 80, 0, 20, 60)]
        [InlineData("<div style='writing-mode:vertical-lr;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><div id='p' style='overflow:hidden;width:20px;height:60px'></div></div>", 20, 0, 20, 60)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><div id='p' style='display:flex;width:20px'></div></div>", 100, 30, 20, 50)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><div id='p' style='writing-mode:horizontal-tb;width:20px;height:60px'></div></div>", 80, 0, 20, 60)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:120px'><div style='float:left;width:20px;height:30px'></div><table id='p' style='width:20px;height:60px'><tr><td></td></tr></table></div>", 80, 0, 20, 60)]
        public Task AFormattingContextKeepsClearOfFloatsInVerticalText(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);

        // A box of another writing mode is a formatting context of its own (CSS Writing Modes 4 section 7.3), so it keeps clear of the floats around it, and its own floats stay in it.
        [Theory]
        [InlineData("<div style='float:left;width:80px;height:40px'></div><div id='p' style='writing-mode:vertical-rl;width:100px;height:60px'></div>", 80, 0, 100, 60)]
        [InlineData("<div style='float:left;width:80px;height:40px'></div><div id='p' style='writing-mode:vertical-rl;width:200px;height:60px'></div>", 0, 40, 200, 60)]
        [InlineData("<div style='writing-mode:vertical-rl;height:80px;width:20px'><div style='margin-top:10px;float:left;width:40px;height:30px'></div></div><div id='p'>w</div>", 0, 80, 260, 20)]
        public Task AVerticalBlockIsAFormattingContext(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);
    }
}

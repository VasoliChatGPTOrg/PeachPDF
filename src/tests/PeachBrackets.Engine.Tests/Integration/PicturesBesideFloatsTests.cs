using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Pictures with <c>display: block</c> beside and below floats, and their margins. The expected places are those of Chromium.
    /// </summary>
    public class PicturesBesideFloatsTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // A replaced element in normal flow stands beside a float, in the room it leaves (CSS 2.1 section 9.5), and its automatic margins share that room.
        [Theory]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px'>", 80, 0, 60, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px;margin:0 auto'>", 140, 0, 60, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px;margin-left:30px'>", 80, 0, 60, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px;margin-left:100px'>", 100, 0, 60, 20)]
        [InlineData("<div style='float:right;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px;margin-left:auto'>", 120, 0, 60, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:120px;height:20px'>", 80, 0, 120, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:190px;height:20px'>", 0, 60, 190, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><div style='float:right;width:80px;height:30px'></div><img id='p' " + Source + " style='display:block;width:120px;height:20px'>", 80, 30, 120, 20)]
        public Task APictureStandsBesideAFloat(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);

        // The clear property and the margins of a picture are those of a block (CSS 2.1 sections 8.3.1 and 9.5.2).
        [Theory]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><img id='p' " + Source + " style='display:block;width:60px;height:20px;clear:left'>", 0, 60, 60, 20)]
        [InlineData("<div style='float:left;width:80px;height:60px'></div><div>w</div><img id='p' " + Source + " style='display:block;width:60px;height:20px;clear:both;margin:10px 0'>", 0, 60, 60, 20)]
        [InlineData("<div style='margin-bottom:30px'>w</div><img id='p' " + Source + " style='display:block;width:60px;height:20px;margin-top:20px'>", 0, 50, 60, 20)]
        [InlineData("<div>w</div><img " + Source + " style='display:block;margin:20px 0;width:60px;height:20px'><div id='p' style='margin-top:10px'>w</div>", 0, 80, 260, 20)]
        public Task APictureHasTheClearanceAndTheMarginsOfABlock(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);
    }
}

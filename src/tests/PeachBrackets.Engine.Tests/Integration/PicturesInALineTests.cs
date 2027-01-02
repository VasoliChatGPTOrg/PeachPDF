using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// How high a line with a picture is, by the margins of the picture and its <c>vertical-align</c>. The expected places are those of Chromium.
    /// </summary>
    public class PicturesInALineTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // The margin box of a picture counts for the line (CSS 2.1 section 10.8), also where a margin is negative.
        [Theory]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;margin-top:-10px'></div><div id='p'>w</div>", 0, 37, 260, 20)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;margin-bottom:-10px'></div><div id='p'>w</div>", 0, 37, 260, 20)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;margin:-30px 0'></div><div id='p'>w</div>", 0, 20, 260, 20)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;margin:10px 0'></div><div id='p'>w</div>", 0, 67, 260, 20)]
        public Task ALineIsAsHighAsTheMarginBoxOfAPicture(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);

        // text-top and text-bottom are the edges of the font of the parent, and not those of the line (CSS 2.1 section 10.8.1).
        [Theory]
        [InlineData("<div>w <img id='p' " + Source + " style='width:20px;height:40px;vertical-align:text-top'></div>", 10, 4, 20, 40)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;vertical-align:text-top'></div><div id='p'>w</div>", 0, 44, 260, 20)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;vertical-align:text-bottom'></div><div id='p'>w</div>", 0, 45, 260, 20)]
        [InlineData("<div>w <img " + Source + " style='width:20px;height:40px;vertical-align:text-top;margin-top:-12px'></div><div id='p'>w</div>", 0, 32, 260, 20)]
        public Task APictureIsAlignedWithTheEdgesOfTheText(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);
    }
}

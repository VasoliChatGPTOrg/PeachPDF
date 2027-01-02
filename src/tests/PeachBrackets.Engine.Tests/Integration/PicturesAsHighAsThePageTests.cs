using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Lines with a picture or an inline-block that takes nearly the whole page or more. The expected places are those of Chromium.
    /// </summary>
    public class PicturesAsHighAsThePageTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // Such a line begins a page, where the most of it is seen (css-break-3 section 4.4).
        [Theory]
        [InlineData("<p>a1</p><p><span style='display:inline-block;height:210px'>b1</span></p><p>c1</p>", "a1 0,7.1 | b1 0,7.1 | c1 0,14.6")]
        [InlineData("<p>a1</p><p>b1<br><img " + Source + " style='width:60px;height:170px'> c1</p><p>d1</p>", "a1 0,7.1 | b1 0,7.1; c1 47.1,139.9 | d1 0,7.1")]
        [InlineData("<p>a1</p><p>b1<br>c1 <img " + Source + " style='width:60px;height:150px'> d1</p><p>e1</p>", "a1 0,7.1; b1 0,22.1; c1 0,139.9; d1 57.1,139.9 | e1 0,7.1")]
        public Task ALineWithAPageHighBoxBeginsAPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // With the margins of the picture the line is higher than the page. The lines after it follow on the next one and not over each other.
        [Theory]
        [InlineData("<p>a1</p><p><img " + Source + " style='width:60px;height:180px;margin:4px 0'> c1<br>d1</p><p>e1</p>", "a1 0,7.1 | c1 47.1,138.4 | d1 0,7.1; e1 0,22.1")]
        [InlineData("<p>a1</p><p>b1 <img " + Source + " style='width:60px;height:180px;margin:6px 0'> c1<br>d1</p><p>e1</p>", "a1 0,7.1 | b1 0,141.4; c1 57.5,141.4 | d1 0,7.1; e1 0,22.1")]
        [InlineData("<p>a1</p><p>b1 b2 <img " + Source + " style='width:220px;height:178px;margin:4px 0'> c1</p><p>d1</p>", "a1 0,7.1 | b1 0,136.9; b2 10.4,136.9 | c1 0,7.1; d1 0,22.1")]
        public Task LinesFollowAPageHighPictureWithMargins(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

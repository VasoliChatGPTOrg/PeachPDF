using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Margins of pictures, floats and blocks where a page ends. The expected places are those of Chromium.
    /// </summary>
    public class MarginsAtThePageFootTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // The margin box of a picture is part of the line it is in (CSS 2.1 section 10.8), so a line whose margins have no room goes to the next page.
        [Theory]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <img " + Source + " style='width:20px;height:40px;margin-bottom:10px'></p><p>c1</p>", "a1 0,7.1; b1 0,139.9 | c1 0,7.1")]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <img " + Source + " style='width:20px;height:40px;margin-bottom:30px'></p><p>c1</p>", "a1 0,7.1 | b1 0,49.9; c1 0,64.9")]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <img " + Source + " style='width:20px;height:40px;margin-top:30px'></p><p>c1</p>", "a1 0,7.1 | b1 0,49.9; c1 0,64.9")]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <img " + Source + " style='width:20px;height:40px;margin:5px 0'></p><p>c1</p>", "a1 0,7.1; b1 0,139.9 | c1 0,7.1")]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <img " + Source + " style='width:20px;height:40px;margin:15px 0'></p><p>c1</p>", "a1 0,7.1 | b1 0,49.9; c1 0,64.9")]
        public Task ALineGoesOnWhereTheMarginsOfItsPictureDoNotFit(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A float is placed by its margin box (CSS 2.1 section 9.5), so one whose margin below has no room begins the next page.
        [Theory]
        [InlineData("<div style='height:140px'>a1</div><div style='float:left;width:60px;height:40px;margin-bottom:10px'>f1</div><p>b1</p>", "a1 0,7.1; f1 0,112.1; b1 45,112.1")]
        [InlineData("<div style='height:140px'>a1</div><div style='float:left;width:60px;height:40px;margin-bottom:30px'>f1</div><p>b1</p>", "a1 0,7.1; b1 0,112.1 | f1 0,7.1")]
        [InlineData("<div style='height:140px'>a1</div><div style='float:left;width:60px;height:40px;margin-bottom:30px'>f1</div><p>b1<br>b2<br>b3<br>b4</p>", "a1 0,7.1; b1 0,112.1; b2 0,127.1 | f1 0,7.1; b3 45,7.1; b4 45,22.1")]
        [InlineData("<div style='height:140px'>a1</div><p>b1 <span style='float:left;width:60px;height:40px;margin-bottom:30px'>f1</span><br>b2<br>b3<br>b4</p>", "a1 0,7.1; b1 0,112.1; b2 0,127.1 | f1 0,7.1; b3 45,7.1; b4 45,22.1")]
        public Task AFloatGoesOnWhereTheMarginBelowItDoesNotFit(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The border below a block is there once, whatever stands between the block and the next one with text.
        [Theory]
        [InlineData("<div style='border-bottom:12px solid'>a1</div><p></p><p>b1</p>", "a1 0,7.1; b1 0,31.1")]
        [InlineData("<div style='border-bottom:12px solid;margin-bottom:10px'>a1</div><p style='margin:10px 0'></p><p>b1</p>", "a1 0,7.1; b1 0,38.6")]
        [InlineData("<div style='border-bottom:12px solid'>a1</div><div style='float:right;width:60px;height:20px'>f1</div><p>b1</p>", "a1 0,7.1; b1 0,31.1; f1 150,31.1")]
        public Task ABorderIsNotCountedTwiceBeforeAnEmptyBlockOrAFloat(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

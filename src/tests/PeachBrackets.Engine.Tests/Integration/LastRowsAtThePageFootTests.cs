using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a table row and the line below a heading need at the foot of a page. The expected places are those of Chromium.
    /// </summary>
    public class LastRowsAtThePageFootTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // A row is as high as its lines and not as the font (CSS 2.1 section 10.8.1), and an empty cell has no line. One that ends where the page ends stays on it.
        [Theory]
        [InlineData("<table style='line-height:12px;font-size:12px'><tr><td><div style='height:188px'>a1</div></td></tr><tr><td>b1</td></tr></table><p>c1</p>", "a1 0,4.4; b1 0,145.4 | c1 0,7.1")]
        [InlineData("<table style=''><tr><td><div style='height:190px'>a1</div></td></tr><tr><td style='line-height:10px'>b1</td><td style='line-height:30px'></td></tr></table><p>c1</p>", "a1 0,7.1; b1 0,145.9 | c1 0,7.1")]
        [InlineData("<table style=''><tr><td><div style='height:180px'>a1</div></td></tr><tr><td>b1</td></tr></table><p>c1</p>", "a1 0,7.1; b1 0,142.1 | c1 0,7.1")]
        [InlineData("<table style=''><tr><td><div style='height:181px'>a1</div></td></tr><tr><td>b1</td></tr></table><p>c1</p>", "a1 0,7.1 | b1 0,7.1; c1 0,22.1")]
        [InlineData("<table style=''><tr><td><div style='height:170px'>a1</div></td></tr><tr><td style='line-height:30px'>b1</td></tr></table><p>c1</p>", "a1 0,7.1; b1 0,138.4 | c1 0,7.1")]
        public Task ARowThatEndsAtTheFootStays(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A page with only a heading on it is no better than one line before a break (css-break-3 section 4.4), so the line stays below the heading.
        [Theory]
        [InlineData("<h3>a1</h3><p>b1<br><img " + Source + " style='width:60px;height:190px'> e1</p><p>c1</p>", "a1 0,7.1; b1 0,22.1 | e1 47.1,139.9 | c1 0,7.1")]
        [InlineData("<h3>a1</h3><h3>a2</h3><p>b1 b2<br><img " + Source + " style='width:60px;height:190px'> c1</p>", "a1 0,7.1; a2 0,22.1; b1 0,37.1; b2 10.4,37.1 | c1 47.1,139.9")]
        [InlineData("<p>z1</p><h3>a1</h3><p>b1<br><img " + Source + " style='width:60px;height:190px'> e1</p><p>c1</p>", "z1 0,7.1 | a1 0,7.1; b1 0,22.1 | e1 47.1,139.9 | c1 0,7.1")]
        public Task ALineBeforeAPictureAsHighAsThePageStaysWithItsHeading(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

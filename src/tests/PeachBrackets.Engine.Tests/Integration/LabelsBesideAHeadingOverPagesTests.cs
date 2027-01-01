using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An absolutely positioned label stands beside the line it is written at (css-position-3 section 3.5.1), on whichever page that is. The places were measured in Chromium's print.
    /// </summary>
    public class LabelsBesideAHeadingOverPagesTests
    {
        // It stood at the top of the page, or stayed on the page before.
        [Theory]
        [InlineData("<div style='height:140px'>top</div><p>a1<br>a2<br>a3<br>a4<br>a5</p><div><span class=label>x1</span><h3>h1</h3><p>e1<br>e2</p></div>",
            "top 0,7.1; a1-a3 0,112.1 | a4-a5 0,7.1; h1 0,37.1; e1-e2 0,52.1; x1 60,37.1")]
        [InlineData("<div style='height:140px'>top</div><p>a1<br>a2<br>a3<br>a4<br>a5</p><ul><li><span class=label>x1</span><h3>h1</h3><p>e1<br>e2</p></li></ul>",
            "top 0,7.1; a1-a3 0,112.1 | a4-a5 0,7.1; h1 15,37.1; e1-e2 15,52.1; x1 75,37.1")]
        [InlineData("<div style='height:140px'>top</div><p>a1<br>a2<br>a3<br>a4<br>a5</p><ul><li><span class=label style='right:0'>x1</span><h3>h1</h3><p>e1<br>e2</p></li></ul>",
            "top 0,7.1; a1-a3 0,112.1 | a4-a5 0,7.1; h1 15,37.1; e1-e2 15,52.1; x1 187.1,37.1")]
        [InlineData("<ul><li><span class=label>x1</span><h3>h1</h3><p>e1<br>e2</p></li></ul>",
            "h1 15,7.1; e1-e2 15,22.1; x1 75,7.1")]
        [InlineData("<div style='float:left;width:60px;height:50px'></div><p>a1</p><div><span class=label>x1</span><h3>h1</h3><p>e1<br>e2</p></div>",
            "a1 45,7.1; h1 45,22.1; e1 45,37.1; e2 0,52.1; x1 105,22.1")]
        [InlineData("<div style='height:140px'>top</div><p>a1<br>a2<br>a3<br>a4<br>a5</p><div style='float:left;width:60px;height:50px'></div><div><span class=label>x1</span><h3>h1</h3></div>",
            "top 0,7.1; a1-a3 0,112.1 | a4-a5 0,7.1; h1 45,37.1; x1 105,37.1")]
        [InlineData("<div style='height:180px'>top</div><div><span class=label>x1</span><h3>h1</h3><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | h1 0,7.1; e1-e4 0,22.1; x1 60,7.1")]
        [InlineData("<div style='height:160px'>top</div><div><span class=label>x1</span><h3>h1</h3><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | h1 0,7.1; e1-e4 0,22.1; x1 60,7.1")]
        public Task ALabel_StandsBesideItsHeading(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

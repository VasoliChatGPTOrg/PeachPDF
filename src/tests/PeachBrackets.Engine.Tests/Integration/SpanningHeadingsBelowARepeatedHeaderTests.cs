using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Columns in the cell of a table that repeats its header, with a heading that spans them. The places were measured in Chromium's print.
    /// </summary>
    public class SpanningHeadingsBelowARepeatedHeaderTests
    {
        // It began above the foot of the repeated header there, and was not printed.
        [Theory]
        [InlineData("<div style='height:100px'>top</div><table><thead><tr><th style='font-weight:400'>t1</th><th style='font-weight:400'>t2</th></tr></thead><tr><td><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6</p><h3 class=span>h1</h3><p>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7<br>b8</p></div></td><td>i1</td></tr></table><p>n1</p>",
            "top 0,7.1; t1 63.4,82.9; a1-a3 0,98.6; a4-a6 66.6,98.6; t2 160.9,82.9; i1 133.1,98.6 | t1 63.4,7.9; h1 0,23.6; b1-b4 0,38.6; b5-b8 66.6,38.6; n1 0,98.6; t2 160.9,7.9")]
        [InlineData("<div style='height:60px'>top</div><table><thead><tr><th style='font-weight:400'>t1</th><th style='font-weight:400'>t2</th></tr></thead><tr><td><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10</p><h3 class=span>h1</h3><p>b1<br>b2<br>b3<br>b4</p></div></td><td>i1</td></tr></table><p>n1</p>",
            "top 0,7.1; t1 71.3,52.9; a1-a5 0,68.6; a6-a10 74.4,68.6; t2 168.8,52.9; i1 148.9,68.6 | t1 71.3,7.9; h1 0,23.6; b1-b2 0,38.6; b3-b4 74.4,38.6; n1 0,68.6; t2 168.8,7.9")]
        public Task TheHeading_IsPrintedOnThePageItGoesTo(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

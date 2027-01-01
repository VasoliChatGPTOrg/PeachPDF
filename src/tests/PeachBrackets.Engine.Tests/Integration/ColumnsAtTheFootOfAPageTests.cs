using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Columns with too little room at the foot of a page begin on the next one. The places were measured in Chromium's print.
    /// </summary>
    public class ColumnsAtTheFootOfAPageTests
    {
        // A line in the first column and nothing in the others, or an empty strip, was left at the foot.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class='tint cols'><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div>",
            "top 0,7.1 | a1-a5 0,7.1; e1-e5 97.5,7.1; tint 0-75")]
        [InlineData("<div style='height:180px'>top</div><h3>h1</h3><div class='tint cols'><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a5 0,22.1; e1-e5 97.5,22.1; tint 15-90")]
        [InlineData("<div style='height:160px'>top</div><h3>h1</h3><div class='tint cols'><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a5 0,22.1; e1-e5 97.5,22.1; tint 15-90")]
        [InlineData("<div style='height:180px'>top</div><div class='tint cols'><h3>h1</h3><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div>",
            "top 0,7.1 | h1 0,7.1; e1-e5 97.5,7.1; a1-a5 0,22.1; tint 0-90")]
        [InlineData("<div style='height:180px'>top</div><div class=tint><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div></div>",
            "top 0,7.1 | a1-a5 0,7.1; e1-e5 97.5,7.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class=tint><h3>h1</h3><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div></div>",
            "top 0,7.1 | h1 0,7.1; a1-a5 0,22.1; e1-e5 97.5,22.1; tint 0-90")]
        [InlineData("<div style='height:180px'>top</div><ul class=tint><li><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div></li></ul>",
            "top 0,7.1 | a1-a5 15,7.1; e1-e5 105,7.1; tint 0-75")]
        [InlineData("<div style='height:180px'>top</div><div class='tint cols'><p style='padding-top:15px'>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | e1-e4 97.5,7.1; a1-a4 0,18.4; tint 0-71.3")]
        [InlineData("<div style='height:180px'>top</div><div class='tint cols' style='break-inside:avoid'><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div>",
            "top 0,7.1 | a1-a5 0,7.1; e1-e5 97.5,7.1; tint 0-75")]
        [InlineData("<div style='height:180px'>top</div><div class=stack><div class='tint cols'><p>a1<br>a2<br>a3<br>a4<br>a5</p><p>e1<br>e2<br>e3<br>e4<br>e5</p></div></div>",
            "top 0,7.1 | a1-a5 0,7.1; e1-e5 97.5,7.1; tint 0-75")]
        public Task ColumnsWithoutRoom_GoToTheNextPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The text after an item whose columns go on over a page began beside the last line of the longest one.
        [Theory]
        [InlineData("<div style='height:160px'>top</div><div class=stack><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9</p></div></div><p>n1</p>",
            "top 0,7.1; a1-a2 0,127.1; a3-a4 97.5,127.1 | a5-a7 0,7.1; a8-a9 97.5,7.1; n1 0,52.1")]
        [InlineData("<div style='height:160px'>top</div><div class=stack><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11</p></div></div><p>n1</p>",
            "top 0,7.1; a1-a2 0,127.1; a3-a4 97.5,127.1 | a5-a8 0,7.1; a9-a11 97.5,7.1; n1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=stack><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12<br>a13</p></div></div><p>n1</p>",
            "top 0,7.1; a1-a2 0,127.1; a3-a4 97.5,127.1 | a5-a9 0,7.1; a10-a13 97.5,7.1; n1 0,82.1")]
        public Task ColumnsInAnItem_EndBelowTheirLongestColumn(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Where the first column is the longest, the text below began under its letters and not under its line.
        [Theory]
        [InlineData("<div style='line-height:20px'><div class=cols style='widows:1;orphans:1'><p>a1<br>a2<br>a3<br>a4<br>a5</p></div><p>n1</p></div>",
            "a1-a3 0,7.1; a4-a5 97.5,7.1; n1 0,52.1")]
        [InlineData("<div style='line-height:20px'><div class=cols style='widows:1;orphans:1'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7</p></div><p>n1</p></div>",
            "a1-a4 0,7.1; a5-a7 97.5,7.1; n1 0,67.1")]
        [InlineData("<div style='line-height:30px'><div class=cols style='widows:1;orphans:1'><p>a1<br>a2<br>a3<br>a4<br>a5</p></div><p>n1</p></div>",
            "a1 0,10.9; a4 97.5,10.9; a2 0,33.4; a5 97.5,33.4; a3 0,55.9; n1 0,78.4")]
        [InlineData("<div style='line-height:40px'><div class=cols style='widows:1;orphans:1'><p>a1<br>a2<br>a3</p></div><p>n1</p></div>",
            "a1 0,14.6; a2 0,44.6; n1 0,74.6; a3 97.5,14.6")]
        public Task TextBelowColumns_StandsBelowTheirLastLine(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A table with a caption in a list item in columns: the outside marker of the item is not what the item begins with. The places were measured in Chromium's print.
    /// </summary>
    public class CaptionsInListItemsInColumnsTests
    {
        // It was printed at the foot of the column or page before, or a second time.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><ul><li><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2</p></td></tr><tr><td><p>v1<br>v2</p></td></tr><tr><td><p>w1<br>w2</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1 0,142.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u2 15,22.1; v1-v2 15,52.1; w1-w2 15,82.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><table class=whole><caption>x1</caption><tr><td><p>u1</p></td></tr><tr><td><p>v1</p></td></tr></table><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1 0,127.1 | x1 44.8,7.1; e1-e3 97.5,7.1; u1 0,22.1; v1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2</p><ul><li><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2</p></td></tr><tr><td><p>v1<br>v2</p></td></tr><tr><td><p>w1<br>w2</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1-a2 0,127.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u2 15,22.1; v1-v2 15,52.1; w1-w2 15,82.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2<br>a3<br>a4</p><ul><li><table class=><caption>x1</caption><tr><td><p>u1<br>u2<br>u3</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1-a2 0,127.1; a3-a4 97.5,127.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u3 15,22.1")]
        [InlineData("<div style='height:140px'>top</div><div class=cols><p>a1</p><ul><li><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2<br>u3</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1 0,112.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u3 15,22.1")]
        [InlineData("<div style='height:140px'>top</div><div class=cols><p>a1<br>a2</p><ul><li><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2<br>u3</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1-a2 0,112.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u3 15,22.1")]
        [InlineData("<div style='height:140px'>top</div><div class=cols><p>a1<br>a2<br>a3</p><ul><li><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2</p></td></tr><tr><td><p>v1<br>v2</p></td></tr><tr><td><p>w1<br>w2</p></td></tr></table></li></ul><p>e1<br>e2<br>e3</p></div>",
            "top 0,7.1; a1-a3 0,112.1 | x1 52.3,7.1; e1-e3 97.5,7.1; u1-u2 15,22.1; v1-v2 15,52.1; w1-w2 15,82.1")]
        public Task TheCaption_StaysAboveItsTable(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

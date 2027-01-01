using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An item of a column flexbox that begins a page begins it as a box does. The places were measured in Chromium's print.
    /// </summary>
    public class ItemsOfAColumnOverPagesTests
    {
        // It was laid out from the page before, and lost its padding and the margin of its first child.
        [Theory]
        [InlineData("<div style='height:140px'>top</div><div class=stack><div><p>a1<br>a2<br>a3</p></div><div class='tint inset'><p>e1<br>e2<br>e3</p></div></div>",
            "top 0,7.1; a1-a3 0,112.1 | e1-e3 0,13.1; tint 0-51")]
        [InlineData("<div style='height:140px'>top</div><div class=stack><div><p>a1<br>a2<br>a3</p></div><div class=tint><p class=gap>e1<br>e2<br>e3</p></div></div>",
            "top 0,7.1; a1-a3 0,112.1 | e1-e3 0,13.1; tint 0-51")]
        [InlineData("<div style='height:140px'>top</div><div class=stack><div><p>a1<br>a2<br>a3</p></div><div class='tint inset'><h3 class=gap>h1</h3><p>e1<br>e2<br>e3</p></div></div>",
            "top 0,7.1; a1-a3 0,112.1 | h1 0,19.1; e1-e3 0,34.1; tint 0-72")]
        [InlineData("<div style='height:140px'>top</div><div class='stack wrap'><div><p>a1<br>a2<br>a3</p></div><div class='tint inset'><p>e1<br>e2<br>e3</p></div></div>",
            "top 0,7.1; a1-a3 0,112.1 | e1-e3 0,13.1; tint 0-51")]
        [InlineData("<div style='height:140px'>top</div><div class=stack><div><p>a1<br>a2<br>a3</p></div><div class='tint inset'><p>e1<br>e2<br>e3<br>e4<br>e5<br>e6<br>e7<br>e8<br>e9<br>e10<br>e11<br>e12</p></div></div>",
            "top 0,7.1; a1-a3 0,112.1 | e1-e9 0,13.1; tint 0-150 | e10-e12 0,7.1; tint 0-45")]
        public Task AnItemAtTheTopOfAPage_KeepsItsInset(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

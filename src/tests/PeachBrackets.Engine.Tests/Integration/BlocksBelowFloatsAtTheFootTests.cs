using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Blocks that begin below a float near the foot of the page. The expected places are those of Chromium.
    /// </summary>
    public class BlocksBelowFloatsAtTheFootTests
    {
        private const string Source = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        // There is a place for a break between a float and the block that is pushed or cleared below it (css-break-3 section 4.1).
        [Theory]
        [InlineData("<div style='float:left;width:160px;height:120px'>a1</div><div style='display:flow-root;width:200px;height:100px'>b1</div><p>c1</p>", "a1 0,7.1; b1 0,97.1 | c1 0,22.1")]
        [InlineData("<div style='float:left;width:160px;height:120px'>a1</div><div style='clear:left'><div style='height:60px' class='whole'>b1</div><div class='whole' style='height:60px'>c1</div></div>", "a1 0,7.1; b1 0,97.1 | c1 0,7.1")]
        [InlineData("<div style='float:left;width:160px;height:160px'>a1</div><div><div style='clear:left;height:60px' class='whole'>b1</div></div><p>c1</p>", "a1 0,7.1 | b1 0,7.1; c1 0,52.1")]
        [InlineData("<div style='float:left;width:160px;height:160px'>a1</div><div style='clear:left'><div class='whole' style='overflow:hidden;height:60px'>b1</div></div><p>c1</p>", "a1 0,7.1 | b1 0,7.1; c1 0,52.1")]
        public Task ABlockBelowAFloatGoesToTheNextPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A block that asks not to be divided goes on with the float in it, which is higher than its text (css-break-3 section 3.2).
        [Theory]
        [InlineData("<div style='height:120px'>a1</div><div class='whole'><div style='float:left;width:60px;height:90px'></div><p>b1</p></div><p>c1</p>", "a1 0,7.1 | b1 45,7.1; c1 45,22.1")]
        [InlineData("<div style='height:120px'>a1</div><div class='whole'><img " + Source + " style='float:left;width:60px;height:90px'><p>b1</p></div><p>c1</p>", "a1 0,7.1 | b1 45,7.1; c1 45,22.1")]
        public Task ABlockThatIsKeptWholeTakesItsFloatAlong(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

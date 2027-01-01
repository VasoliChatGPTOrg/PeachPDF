using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An absolutely positioned box without offsets stands where it would stand in the flow (CSS 2.1 section 10.6.4), in an <c>inline-block</c> inside its padding and border. The places were measured
    /// in Chromium. Protects such a box that is alone in the inline-block or follows text in one of stated height: it stood at the border or under the whole box.
    /// </summary>
    public class StaticPlacesInInlineBlocksTests
    {
        [Theory]
        [InlineData("<span style='display:inline-block;height:100px;border:4px solid;padding:10px'><div style='position:absolute'>a</div></span>b", "a 13.3,19.9; b 23.8,92.6")]
        [InlineData("<span style='display:inline-block;height:100px;border:4px solid;padding:10px'><span style='position:absolute'>a</span></span>b", "a 13.3,19.9; b 23.8,92.6")]
        [InlineData("<span style='display:inline-block;height:100px;border:4px solid;padding:10px'>c<div style='position:absolute'>a</div></span>b", "c 13,19.9; a 13.3,39.9; b 28.8,19.9")]
        [InlineData("<span style='display:inline-block;height:100px;border:4px solid;padding:10px'><div>c</div><div style='position:absolute'>a</div></span>b", "c 13,19.9; a 13.3,39.9; b 28.8,19.9")]
        [InlineData("<span style='display:inline-block;height:100px;border:4px solid;padding:10px'><img src='{img}' style='position:absolute;width:30px;height:30px'></span>b", "img 10.5,10.5,22.5,22.5; b 23.8,92.6")]
        public Task AtTheContentOfTheBox(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

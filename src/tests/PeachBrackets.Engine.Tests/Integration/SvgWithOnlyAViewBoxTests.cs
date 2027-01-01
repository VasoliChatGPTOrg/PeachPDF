using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An <c>svg</c> with a <c>viewBox</c> and no size has a ratio and nothing else (CSS 2.1 section 10.3.2, css-sizing-3 section 5.2.1). The places were measured in Chromium. Protects the picture whose
    /// width is a percentage in a box that is sized to its content: it was nothing wide, and was not printed.
    /// </summary>
    public class SvgWithOnlyAViewBoxTests
    {
        [Theory]
        [InlineData("<div style='float:left'><svg viewBox='0 0 20 10' width=100% style='display:block'></svg>a</div>b", "a 2.8,121.9; b 227.8,9.4")]
        [InlineData("<div style='float:left'><svg viewBox='0 0 20 10'  style='display:block;width:50%'></svg>a</div>b", "a 2.8,65.6; b 227.8,9.4")]
        [InlineData("<div style='float:left'><svg viewBox='0 0 20 10'  style='display:block;width:100%;max-width:80px'></svg>a</div>b", "a 2.8,39.4; b 62.8,9.4")]
        [InlineData("<span style='display:inline-block'><svg viewBox='0 0 20 10'  style='display:block;width:100%'></svg></span>b", "b 227.8,109.1")]
        [InlineData("<div style='position:absolute'><svg viewBox='0 0 20 10'  style='display:block;width:100%'></svg>a</div>", "a 2.8,121.9")]
        [InlineData("<table style='border-spacing:0'><tr><td style='padding:0'><svg viewBox='0 0 20 10'  style='display:block;width:100%'></svg>a<td style='padding:0'>b</table>c", "a 2.8,121.9; b 227.8,65.6; c 2.5,141.9")]
        [InlineData("<div style='display:flex;width:380px'><div><svg viewBox='0 0 20 10'  style='display:block;width:100%'></svg>a</div><div>b</div></div>c", "a 2.8,121.9; b 227.8,9.4; c 2.5,141.9")]
        [InlineData("<div style='float:left'><svg viewBox='0 0 20 10'  style='display:block;height:40px'></svg>a</div>b", "a 2.8,39.4; b 62.8,9.4")]
        public Task InABoxOfTheSizeOfItsContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='width:200px'><svg viewBox='0 0 20 10'  style='display:block'></svg>a</div>", "a 2.8,84.4")]
        [InlineData("<div style='width:200px'><svg viewBox='0 0 20 10'  style='display:block;width:50%'></svg>a</div>", "a 2.8,46.9")]
        [InlineData("<div style='width:200px'><svg viewBox='0 0 20 10'  style='display:block;max-height:40px'></svg>a</div>", "a 2.8,39.4")]
        [InlineData("<div style='width:200px'><svg viewBox='0 0 20 10'  style='vertical-align:top;height:40px'></svg>a</div>", "a 62.8,9.4")]
        public Task InABlock(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='display:flex;height:60px;width:300px'><svg viewBox='0 0 20 10'  style=''></svg><div>b</div></div>", "b 92.8,9.4")]
        [InlineData("<div style='display:flex;width:300px;align-items:flex-start'><svg viewBox='0 0 20 10'  style='width:50%'></svg><div>b</div></div>c", "b 115.3,9.4; c 2.5,65.6")]
        [InlineData("<div style='display:grid;width:300px;grid-template-columns:120px 100px'><svg viewBox='0 0 20 10'  style=''></svg><div>b</div></div>c", "b 92.8,9.4; c 2.5,54.4")]
        [InlineData("<div style='display:grid;width:300px;grid-template-columns:120px 100px;grid-template-rows:40px'><svg viewBox='0 0 20 10'  style='align-self:stretch'></svg><div>b</div></div>c", "b 92.8,9.4; c 2.5,39.4")]
        public Task InAFlexOrGridContainer(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

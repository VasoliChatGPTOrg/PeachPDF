using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a percentage is of: "the content edge of the nearest block container ancestor box" (CSS 2.1 section 10.1), so the padding and the border of that box are not part of it. The places were
    /// measured in Chromium. Protects the percentage heights of what is in a box with padding or a border and the percentage widths of pictures in a <c>border-box</c> one, which counted them.
    /// </summary>
    public class PercentagesInPaddedBoxesTests
    {
        // CSS 2.1 section 10.5: "The percentage is calculated with respect to the height of the generated box's containing block."
        [Theory]
        [InlineData("<div style='border:4px solid;padding:10px;height:100px'><div style='height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><div style='height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><div style='min-height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><div style='height:200px;max-height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><img src='{img}' style='display:block;width:20px;height:50%'>b</div>c", "img 10.5,10.5,15,37.5; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><img src='{img}' style='display:block;height:40px;max-height:25%'>b</div>c", "img 10.5,10.5,18.8,18.8; b 13.3,38.6; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><table style='height:50%;border-spacing:0'><tr><td style='padding:0'>a</table>b</div>c", "a 13.3,28.6; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px'><span style='display:inline-block;height:50%'>a</span><br>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;height:128px;width:200px'><div style='float:left;height:50%;width:100%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<span style='display:inline-block;border:4px solid;padding:10px;height:100px'><div style='height:50%'>a</div>b</span>c", "a 13.3,19.9; b 13.3,57.4; c 29.1,57.4")]
        [InlineData("<div style='float:left;border:4px solid;padding:10px;height:100px'><div style='height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 29.1,9.4")]
        [InlineData("<div style='position:absolute;border:4px solid;padding:10px;height:100px'><div style='height:50%'>a</div>b</div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,9.4")]
        [InlineData("<div style='display:flex;height:128px'><div style='border:4px solid;padding:10px'><div style='height:50%'>a</div>b</div></div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='display:grid;height:128px'><div style='border:4px solid;padding:10px'><div style='height:50%'>a</div>b</div></div>c", "a 13.3,19.9; b 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='display:flex;border:4px solid;padding:10px;height:100px'><div style='height:50%;align-self:flex-start'><div style='height:100%'></div>a</div></div>c", "a 13.3,57.4; c 2.5,105.4")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;min-height:50%;height:128px'><div style='border:4px solid;padding:10px;height:50%'><div style='height:50%'>a</div>b</div></div>c", "a 23.8,30.4; b 23.8,50.1; c 2.5,109.4")]
        public Task OfTheHeight(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // CSS 2.1 section 10.2: "The percentage is calculated with respect to the width of the generated box's containing block."
        [Theory]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;width:228px'><img src='{img}' style='width:50%;height:20px'>b</div>", "img 10.5,10.5,75,15; b 88.3,22.1")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;width:228px'><img src='{img}' style='width:150px;max-width:50%;height:20px'>b</div>", "img 10.5,10.5,75,15; b 88.3,22.1")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;width:228px'><img src='{img}' style='min-width:50%;height:20px'>b</div>", "img 10.5,10.5,75,15; b 88.3,22.1")]
        [InlineData("<div style='border:4px solid;padding:10px;box-sizing:border-box;width:228px'><span style='display:inline-block;width:50%'>a</span>b</div>", "a 13.3,19.9; b 88.3,19.9")]
        [InlineData("<div style='display:flex;border:4px solid;padding:10px;box-sizing:border-box;width:228px'><img src='{img}' style='width:50%;height:20px'><div>b</div></div>", "img 10.5,10.5,75,15; b 88.3,19.9")]
        [InlineData("<div style='float:left;border:4px solid;padding:10px;box-sizing:border-box;width:228px'><img src='{img}' style='width:50%;height:20px'>b</div>", "img 10.5,10.5,75,15; b 88.3,22.1")]
        public Task OfTheWidth(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // CSS 2.1 section 10.1, point 4: the containing block of such a box is the padding box of the nearest positioned ancestor.
        [Theory]
        [InlineData("<div style='position:relative;width:200px;height:100px'><div style='width:80px'><div style='position:absolute;max-width:50%'>aa bb cc dd ee</div></div></div>", "aa 5.6,9.4; bb 19.5,9.4; cc 32.8,9.4; dd 46.1,9.4; ee 60,9.4")]
        [InlineData("<div style='position:relative;width:200px;height:100px'><div style='width:80px'><div style='position:absolute;left:0;min-width:50%;text-align:right'>aa</div></div></div>", "aa 69.4,9.4")]
        public Task OfAnAbsolutelyPositionedBoxAreOfItsPositionedAncestor(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The size of a picture can be written with a math function wherever a length can (CSS Values and Units 4 section 10), and a percentage of it is of the containing block (CSS 2.1 section 10.3.2). The places were measured in
    /// Chromium. Protects such sizes, which were ignored completely.
    /// </summary>
    public class CalculatedPictureSizesTests
    {
        [Theory]
        [InlineData("aa<img src='{img}' style='width:calc(10pt + 20pt);height:10pt'>bb<div>cc</div>", "aa 5.6,9.4; img 11.1,2.8,30,10; bb 46.7,9.4; cc 5,29.4")]
        [InlineData("aa<img src='{img}' style='width:min(50%,40pt);height:10pt'>bb<div>cc</div>", "aa 5.6,9.4; img 11.1,2.8,40,10; bb 56.7,9.4; cc 5,29.4")]
        [InlineData("aa<img src='{img}' style='width:100pt;max-width:calc(50% - 100pt);height:10pt'>bb<div>cc</div>", "aa 5.6,9.4; img 11.1,2.8,50,10; bb 66.7,9.4; cc 5,29.4")]
        [InlineData("aa<img src='{img}' style='width:clamp(10pt,10%,20pt);height:calc(2*15pt)'>bb<div>cc</div>", "aa 5.6,26.6; img 11.1,0,20,30; bb 36.7,26.6; cc 5,46.6")]
        [InlineData("aa<img src='{img}' style='width:10pt;min-width:max(20pt,5%);height:10pt'>bb<div>cc</div>", "aa 5.6,9.4; img 11.1,2.8,20,10; bb 36.7,9.4; cc 5,29.4")]
        [InlineData("aa<img src='{img}' style='width:100pt;height:50pt;max-height:calc(10pt + 5pt)'>bb<div>cc</div>", "aa 5.6,11.6; img 11.1,0,100,15; bb 116.7,11.6; cc 5,31.6")]
        [InlineData("aa<img src='{img}' style='width:100pt;max-width:0;height:10pt'>bb<div>cc</div>", "aa 5.6,9.4; bb 16.7,9.4; cc 5,29.4")]
        public Task OfAPictureInALine(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='width:200pt;height:100pt'><img src='{img}' style='display:block;width:calc(50% - 20pt);height:50%'></div>bb", "img 0,0,80,50; bb 5.6,109.4")]
        [InlineData("<div style='width:200pt'><img src='{img}' style='display:block;width:25%;height:20pt;margin-left:10%'></div>bb", "img 20,0,50,20; bb 5.6,29.4")]
        public Task OfOneThatIsABlock(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("aa<img src='{img}' style='width:20pt;height:calc(10pt + 10%)'>bb<div>cc</div>", "aa 290.4,5.6; img 280,11.1,20,30; bb 290.4,46.7; cc 270.4,5")]
        [InlineData("aa<img src='{img}' style='width:20pt;height:100pt;max-height:10%'>bb<div>cc</div>", "aa 290.4,5.6; img 280,11.1,20,20; bb 290.4,36.7; cc 270.4,5")]
        public Task OfOneInVerticalText(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A picture in a line of vertical text: its margins, borders and padding take room on all four sides (CSS 2.1 section 10.8.1), a line holding nothing else is still as thick as <c>line-height</c> (the strut of the same
    /// section), and <c>vertical-align</c> moves it across the line. The places were measured in Chromium. Protects pictures drawn beside their own box.
    /// </summary>
    public class PicturesInVerticalLinesTests
    {
        [Theory]
        [InlineData("aa<img src='{img}' style='width:20pt;height:20pt;margin:4pt'>bb<div>cc</div>", "aa 286.4,5.6; img 276,15.1,20,20; bb 286.4,44.7; cc 262.6,5")]
        [InlineData("aa<img src='{img}' style='width:20pt;height:20pt;padding:2pt 4pt 6pt 8pt;border:3pt solid'>bb<div>cc</div>", "aa 281.4,5.6; img 273,16.1,20,20; bb 281.4,50.7; cc 252.6,5")]
        [InlineData("aa<img src='{img}' style='width:40pt;height:20pt;margin:0 6pt'>bb<div>cc</div>", "aa 274.4,5.6; img 254,11.1,40,20; bb 274.4,36.7; cc 238.6,5")]
        public Task ItsEdgesTakeRoom(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("<img src='{img}' style='float:left;width:20pt;height:20pt;padding:6pt;margin:4pt'>bb", "img 270,10,20,20; bb 290.6,45.5")]
        [InlineData("<div style='display:flex'><img src='{img}' style='width:20pt;height:20pt;padding:6pt;margin:4pt'><div>bb</div></div>", "img 270,10,20,20; bb 290.6,45.5")]
        [InlineData("<div style='display:grid;justify-items:start;align-items:start'><img src='{img}' style='width:20pt;height:20pt;padding:6pt;margin:4pt'><div>bb</div></div>", "img 270,10,20,20; bb 250.6,5.6")]
        [InlineData("<div style='position:relative;width:60pt'><img src='{img}' style='position:absolute;right:0;top:0;width:20pt;height:20pt;padding:6pt;margin:4pt'></div>bb", "img 270,10,20,20; bb 230.6,5.6")]
        public Task OneThatIsNoInlineToo(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("<img src='{img}' style='width:4pt;height:4pt'><div>bb</div>", "img 288.3,0,4,4; bb 270.6,5.6")]
        [InlineData("<img src='{img}' style='width:30pt;height:10pt'><div>bb</div>", "img 270,0,30,10; bb 260.6,5.6")]
        [InlineData("<span style='display:inline-block;width:4pt;height:4pt'></span><div>bb</div>", "bb 270.6,5.6")]
        public Task ALineOfOneAloneIsAsThickAsItsText(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("aa<img src='{img}' style='width:40pt;height:10pt;vertical-align:top'>bb<div>cc</div>", "aa 290.6,5.6; img 260,11.1,40,10; bb 290.6,26.7; cc 250.6,5")]
        [InlineData("aa<img src='{img}' style='width:40pt;height:10pt;vertical-align:bottom'>bb<div>cc</div>", "aa 270.6,5.6; img 260,11.1,40,10; bb 270.6,26.7; cc 250.6,5")]
        [InlineData("aa<img src='{img}' style='width:40pt;height:10pt;vertical-align:middle'>bb<div>cc</div>", "aa 277.7,5.6; img 260,11.1,40,10; bb 277.7,26.7; cc 250.6,5")]
        [InlineData("aa<img src='{img}' style='width:10pt;height:10pt;vertical-align:10pt'>bb<div>cc</div>", "aa 285.4,5.6; img 290,11.1,10,10; bb 285.4,26.7; cc 265.4,5")]
        [InlineData("aa<span style='vertical-align:super'>bb</span><div>cc</div>", "aa 286.5,5.6; bb 290.6,16.7; cc 266.5,5")]
        [InlineData("aa<span style='vertical-align:-10pt'>bb</span><div>cc</div>", "aa 290.6,5.6; bb 280.6,16.7; cc 260.6,5")]
        public Task ItIsAlignedAcrossTheLine(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

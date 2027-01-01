using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Columns in a box of vertical text that is as long as its content: a float, an inline-block, a flex item, a cell, an absolutely positioned box (CSS Multi-column Layout 1 section 3.4, CSS Writing
    /// Modes 4 section 7.3). The places were measured in Chromium. Protects the words of such columns, which were lost, and boxes as long as the page.
    /// </summary>
    public class ColumnsInVerticalBoxesTests
    {
        [Theory]
        [InlineData("a<div style='float:left;columns:2;column-gap:10pt'>bb cc<br>dd</div>e", "a 290.6,60.6; bb 290.6,5.6; cc 290.6,18.9; dd 270.6,5.6; e 290.6,66.1")]
        [InlineData("a<div style='display:inline-block;columns:2;column-gap:10pt'>bb cc<br>dd</div>e", "a 270.6,2.8; bb 290.6,11.1; cc 290.6,24.5; dd 270.6,11.1; e 270.6,66.1")]
        [InlineData("<div style='display:flex'><div style='columns:2;column-gap:10pt'><div>bb</div><div>cc</div><div>dd</div></div><div>e</div></div>", "bb 290.6,5.6; cc 270.6,5; dd 290.6,26.7; e 290.6,35")]
        [InlineData("<table style='border-spacing:0'><tr><td style='padding:0;columns:2;column-gap:10pt'>bb<br>cc<td style='padding:0'>e</table>", "bb 290.6,5.6; cc 270.6,5; e 280.6,35")]
        [InlineData("<div style='position:relative;width:60pt'>a<div style='position:absolute;right:20pt;top:10pt;columns:2;column-gap:10pt'>bb<br>cc</div></div>", "a 290.6,2.8; bb 270.6,15.6; cc 250.6,15")]
        public Task TheirBoxIsAsLongAsTheColumns(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // CSS Multi-column Layout 1 section 8.1: content that overflows a column box in the inline direction is not clipped.
        [Theory]
        [InlineData("<div style='height:50pt;columns:2;column-gap:10pt'>aa<ul style='margin:0;padding:0 0 0 0'><li style='margin-top:30pt;list-style:none'>bb cc</ul></div>", "aa 290.6,5.6; bb 290.6,65.6; cc 270.6,65")]
        [InlineData("<div style='height:60pt;columns:3;column-gap:6pt'><div style='margin-top:40pt'>aa</div><div style='margin-top:40pt'>bb</div><div style='margin-top:40pt'>cc</div></div>", "aa 290.6,45.6; bb 290.6,67.6; cc 290.6,89")]
        public Task AWordTooLongForItsColumnIsStillDrawn(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

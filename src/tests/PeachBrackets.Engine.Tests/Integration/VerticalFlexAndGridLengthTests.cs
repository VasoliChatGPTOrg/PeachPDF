using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The length along the lines of a flex or grid container of vertical text is known as that of any block of it is (CSS 2.1 section 10.3.3 turned by CSS Writing Modes 4 section 7.3): what an item grows
    /// into, what is shared between items and what a percentage is of. The places were measured in Chromium. Protects items that did not grow, were not spread, or went to the next page.
    /// </summary>
    public class VerticalFlexAndGridLengthTests
    {
        [Theory]
        [InlineData("<div style='display:flex'><div style='flex:1'>aa</div><div>bb</div></div>", "aa 290.6,5.6; bb 290.6,194.4")]
        [InlineData("<div style='display:flex;justify-content:space-between'><div>aa</div><div>bb</div><div>cc</div></div>", "aa 290.6,5.6; bb 290.6,100.6; cc 290.6,195")]
        [InlineData("<div style='display:flex;justify-content:center'><div>aa</div><div>bb</div></div>", "aa 290.6,94.4; bb 290.6,105.6")]
        [InlineData("<div style='display:grid;grid-template-columns:1fr 2fr'><div>aa</div><div>bb</div></div>", "aa 290.6,5.6; bb 290.6,72.2")]
        [InlineData("<div style='display:grid;grid-template-columns:30pt 1fr;justify-items:end'><div>aa</div><div>bb</div></div>", "aa 290.6,24.4; bb 290.6,194.4")]
        [InlineData("<div style='display:flex'><div style='height:50%'>aa</div><div>bb</div></div>", "aa 290.6,5.6; bb 290.6,105.6")]
        public Task TheRoomIsShared(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("a<div style='float:left;display:flex'><div>bb</div><div>cc</div></div>d", "a 290.6,23.9; bb 290.6,5.6; cc 290.6,16.1; d 290.6,29.5")]
        [InlineData("a<div style='display:inline-flex'><div>bb</div><div>cc</div></div>d", "a 290.6,2.8; bb 290.6,11.1; cc 290.6,21.7; d 290.6,29.5")]
        [InlineData("a<div style='display:inline-grid;grid-template-columns:auto auto'><div>bb</div><div>cc</div></div>d", "a 290.6,2.8; bb 290.6,11.1; cc 290.6,21.7; d 290.6,29.5")]
        [InlineData("<div style='display:flex;float:left;min-height:100pt;justify-content:flex-end'><div>bb</div></div>d", "bb 290.6,94.4; d 290.6,102.8")]
        public Task OneAsLongAsItsContentHoldsIt(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // CSS Flexible Box Layout 1 section 9.4 step 7: an item that is not stretched has its fit-content cross size, which for lines side by side is all of them.
        [Theory]
        [InlineData("<div style='display:flex;align-items:flex-start;height:60pt'><div>aaaa bbbb cccc dddd</div><div>ee</div></div>f", "aaaa 290.6,11.1; bbbb 290.6,36.1; cccc 270.6,10; dddd 270.6,33.9; ee 290.6,54.4; f 250.6,1.4")]
        [InlineData("<div style='display:flex;align-items:center;height:60pt'><div>aaaa bbbb cccc dddd</div><div>ee</div></div>f", "aaaa 290.6,11.1; bbbb 290.6,36.1; cccc 270.6,10; dddd 270.6,33.9; ee 280.6,54.4; f 250.6,1.4")]
        public Task AWrappedItemIsAsWideAsItsLines(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An absolutely positioned box of vertical text without offsets stands where it would stand in the flow (CSS 2.1 section 10.3.7, CSS Flexible Box Layout 1 section 4.1, CSS Grid Layout 2 section 9.2). The
    /// places were measured in Chromium. Protects words that stood at the left edge of the page and were lost.
    /// </summary>
    public class VerticalStaticPlacesTests
    {
        [Theory]
        [InlineData("<div style='display:flex;position:relative;width:60pt'>aa<div style='position:absolute'>bb</div></div>", "aa 290.6,5.6; bb 290.6,5.6")]
        [InlineData("<div style='display:flex;position:relative;width:60pt;justify-content:center'><div style='position:absolute'>bb</div></div>", "bb 290.6,100")]
        [InlineData("<div style='display:flex;position:relative;width:60pt;align-items:flex-end'><div style='position:absolute'>bb</div></div>", "bb 250.6,5.6")]
        [InlineData("<div style='display:flex;position:relative;width:60pt;align-items:center;justify-content:flex-end'><div style='position:absolute'>bb</div></div>", "bb 270.6,194.4")]
        public Task InAFlexContainer(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("aa<div style='position:absolute;display:flex'><div>bb</div><div>cc</div></div>", "aa 290.6,5.6; bb 270.6,5.6; cc 270.6,16.1")]
        [InlineData("<div>aa</div><div style='position:absolute;display:grid'><div>bb</div><div>cc</div></div>", "aa 290.6,5.6; bb 270.6,5.6; cc 250.6,5")]
        [InlineData("<div style='display:grid;position:relative;width:60pt'><div style='position:absolute'>bb</div></div>", "bb 290.6,5.6")]
        public Task AContainerItself(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // It goes along the line with the inline-block it is written in.
        [Theory]
        [InlineData("aa <div style='display:inline-block'>bb<div style='position:absolute'>cc</div></div>", "aa 290.6,5.6; bb 290.6,19.5; cc 270.6,18.9")]
        [InlineData("aa <div style='display:inline-flex'><div>bb</div><div style='position:absolute'>cc</div></div>", "aa 290.6,5.6; bb 290.6,19.5; cc 290.6,18.9")]
        public Task InsideAnAtomicInline(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

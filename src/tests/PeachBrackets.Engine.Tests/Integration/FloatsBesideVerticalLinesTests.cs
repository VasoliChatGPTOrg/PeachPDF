using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Text of a vertical box beside, past and after floats (CSS 2.1 section 9.5.1 turned by CSS Writing Modes 4 section 7.4). The places were measured in Chromium. Protects text that went to the next page
    /// instead of past a float, a float that left the line it is written in, and boxes that were not as long as their floats.
    /// </summary>
    public class FloatsBesideVerticalLinesTests
    {
        [Theory]
        [InlineData("<div style='float:left;height:200pt'>aa</div>bb", "aa 290.6,5.6; bb 270.6,5.6")]
        [InlineData("<div style='float:left;height:190pt'>aa</div>bbbb", "aa 290.6,5.6; bbbb 270.6,11.1")]
        [InlineData("<div style='float:right;height:200pt'>aa</div><div>bb</div>", "aa 290.6,5.6; bb 270.6,5.6")]
        public Task TextGoesPastAFloatThatFillsTheLine(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // Section 9.5: a float is as high as the line it is written in when it fits there.
        [Theory]
        [InlineData("bb<div style='float:left'>aa</div>cc", "bb 290.6,16.7; aa 290.6,5.6; cc 290.6,27.2")]
        [InlineData("bb<div style='float:right'>aa</div>cc", "bb 290.6,5.6; aa 290.6,194.4; cc 290.6,16.1")]
        public Task AFloatAfterTextStandsBesideIt(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("a <div style='display:inline-block'><div style='float:left'>bb</div><div style='float:left'>cc</div></div> d", "a 290.4,2.8; bb 290.6,13.9; cc 290.6,24.5; d 290.4,35")]
        [InlineData("<div style='float:left'><div style='float:left'>bb</div><div>cc</div></div>d", "bb 290.6,5.6; cc 270.6,5; d 290.6,13.9")]
        [InlineData("<div style='position:absolute'><div style='float:left'>bb</div>cc</div>", "bb 290.6,5.6; cc 290.6,16.1")]
        public Task ABoxIsAsLongAsItsFloats(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // CSS Writing Modes 4 section 7.4: left is the line-left side, which is the bottom in sideways-lr.
        [Theory]
        [InlineData("<div style='float:left'>aa</div>bb", "aa 9.4,194.4; bb 9.4,183.3")]
        [InlineData("<div style='float:right'>aa</div>bb", "aa 9.4,5.6; bb 9.4,194.4")]
        [InlineData("<div style='float:left'>aa</div><div style='clear:left'>bb</div>", "aa 9.4,194.4; bb 29.4,194.4")]
        [InlineData("<div style='float:left'>aa</div><div style='clear:right'>bb</div>", "aa 9.4,194.4; bb 9.4,183.3")]
        public Task LeftIsTheEndOfTheLineWhenItRunsUpwards(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:sideways-lr", places);

        // Section 9.5.2: clear is about all the floats before the box in its formatting context; HTML section 15.3.4 gives it to br.
        [Theory]
        [InlineData("<div><div style='float:left;width:60pt'>ff</div>aa</div><div style='clear:left'>bb</div>", "ff 290.6,2.7; aa 290.6,10.9; bb 230.6,5.6")]
        [InlineData("<div><div style='float:right;width:60pt'>ff</div>aa</div><div style='clear:both'>bb</div>", "ff 290.6,197.3; aa 290.6,5.6; bb 230.6,5.6")]
        [InlineData("<div><div style='float:right;width:60pt'>ff</div>aa</div><div style='clear:left'>bb</div>", "ff 290.6,197.3; aa 290.6,5.6; bb 270.6,5.6")]
        [InlineData("<div style='display:flow-root'><div style='float:left;width:60pt'>ff</div>aa</div><div style='clear:left'>bb</div>", "ff 290.6,2.7; aa 290.6,10.9; bb 230.6,5.6")]
        [InlineData("aa<div style='float:left;width:60pt'>ff</div><br clear='all'>bb", "aa 290.6,10.9; ff 290.6,2.7; bb 230.6,5.6")]
        [InlineData("<div><div style='float:right;width:60pt'>ff</div>aa</div><div>bb<br style='clear:right'>cc</div>dd", "ff 290.6,197.3; aa 290.6,5.6; bb 270.6,5.6; cc 230.6,5; dd 210.6,5.6")]
        public Task ClearNamesTheFloatsOfEarlierBlocksToo(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // Section 9.5.1 rule 2: a float is next to an earlier one or below it, whatever block that is in.
        [Theory]
        [InlineData("<div><div style='float:left;width:60pt'>ff</div>aa</div><div><div style='float:left;width:60pt'>gg</div>bb</div>", "ff 290.6,2.7; aa 290.6,10.9; gg 270.6,10.9; bb 270.6,22.1")]
        [InlineData("<div><div style='float:left;width:60pt;height:120pt'>ff</div>aa</div><div><div style='float:right;width:60pt;height:120pt'>gg</div>bb</div>", "ff 290.6,2.7; aa 290.6,125.6; gg 230.6,85.6; bb 270.6,125.6")]
        public Task FloatsOfTwoBlocksStandSideBySide(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        // Section 9.4.1: an absolutely positioned box establishes a block formatting context.
        [Theory]
        [InlineData("<div style='position:relative'><div style='position:absolute;right:40pt;top:0'><div style='float:left;width:50pt'>aa</div></div>bb<br>cc<br>dd<br>ee</div>", "aa 250.6,5.6; bb 290.6,5.6; cc 270.6,5; dd 250.6,5.6; ee 230.6,5.6")]
        public Task FloatsInAnAbsoluteBoxAreItsOwn(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

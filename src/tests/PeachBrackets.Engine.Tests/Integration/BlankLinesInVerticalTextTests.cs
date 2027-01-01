using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A blank line of vertical text takes the room of a line, as in horizontal text (CSS 2.1 section 9.4.2 and 10.8). The places were measured in Chromium. Protects blank lines made with <c>br</c> and those of
    /// preserved white space, which were lost.
    /// </summary>
    public class BlankLinesInVerticalTextTests
    {
        [Theory]
        [InlineData("aa<br><br>bb", "aa 290.6,5.6; bb 250.6,5.6")]
        [InlineData("<br>bb", "bb 270.6,5.6")]
        [InlineData("aa<br><br><br>bb<div>cc</div>", "aa 290.6,5.6; bb 230.6,5.6; cc 210.6,5")]
        [InlineData("aa<br><div>cc</div>", "aa 290.6,5.6; cc 270.6,5")]
        [InlineData("<div><br></div>bb", "bb 270.6,5.6")]
        [InlineData("<pre style='margin:0;font:inherit'>aa\n\nbb</pre>", "aa 290.6,5.6; bb 250.6,5.6")]
        [InlineData("aa<br><span style='font-size:20pt;line-height:40pt'><br></span>bb", "aa 290.6,5.6; bb 230.6,5.6")]
        public Task ItTakesTheRoomOfALine(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("aa<br><br>bb", "aa 10.6,5.6; bb 50.6,5.6")]
        [InlineData("<br>bb", "bb 30.6,5.6")]
        public Task WhenTheBlockRunsToTheRightToo(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-lr", places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A percentage of a margin, a padding or a length along the lines of vertical text is of the length of the lines of the container, and one of a width nothing states is <c>auto</c> (CSS 2.1 sections 8.3, 8.4,
    /// 10.5 turned by CSS Writing Modes 4 section 7.1). In a box as long as its content they are of the length it has in the end. The places were measured in Chromium.
    /// </summary>
    public class VerticalPercentageTests
    {
        [Theory]
        [InlineData("<div style='margin:10%'>aa</div>b", "aa 270.6,25.6; b 230.6,2.8")]
        [InlineData("<div style='padding:10%'>aa</div>b", "aa 270.6,25.6; b 230.6,2.8")]
        [InlineData("<div style='height:50%;text-align:right'>aa</div>b", "aa 290.6,94.4; b 270.6,2.8")]
        [InlineData("<div style='width:50%'>aa</div>b", "aa 290.6,5.6; b 140.6,2.8")]
        [InlineData("<div style='text-indent:10%'>aa</div>b", "aa 290.6,25.6; b 270.6,2.8")]
        public Task OfTheLengthOfTheLines(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("a<div style='display:inline-block'><div>bbbbbbbb</div><div style='margin-top:50%'>cc</div></div>d", "a 270.6,2.8; bbbbbbbb 290.6,27.8; cc 270.6,32.8; d 270.6,52.8")]
        [InlineData("a<div style='display:inline-block'><div>bbbbbbbb</div><div style='padding-top:25%'>cc</div></div>d", "a 270.6,2.8; bbbbbbbb 290.6,27.8; cc 270.6,21.7; d 270.6,52.8")]
        [InlineData("a<div style='float:left'><div>bbbbbbbb</div><div style='height:50%;text-align:right'>cc</div></div>d", "a 290.6,47.3; bbbbbbbb 290.6,22.2; cc 270.6,17.2; d 290.6,52.8")]
        [InlineData("a<div style='display:inline-block'><div>bbbbbbbb</div><div style='text-indent:25%'>cc</div></div>d", "a 270.6,2.8; bbbbbbbb 290.6,27.8; cc 270.6,21.7; d 270.6,52.8")]
        public Task OfABoxAsLongAsItsContent(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

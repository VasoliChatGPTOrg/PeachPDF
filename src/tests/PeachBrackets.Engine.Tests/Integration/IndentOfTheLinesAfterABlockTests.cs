using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS Text 3 section 8.1: "the first line of an anonymous block box is only affected if it is the first child of its parent block container." The places were measured in Chromium. Protects
    /// text after a block, a list or a table in the same element, which was indented again.
    /// </summary>
    public class IndentOfTheLinesAfterABlockTests
    {
        [Theory]
        [InlineData("<div style='text-indent:40px'>aa<div>bb</div>cc</div>", "aa 35.6,9.4; bb 35.6,29.4; cc 5,49.4")]
        [InlineData("<div style='text-indent:40px'><div>bb</div>cc</div>", "bb 35.6,9.4; cc 5,29.4")]
        [InlineData("<div style='text-indent:40px'><table style='border-spacing:0'><tr><td style='padding:0'>aa</table>cc</div>", "aa 5.6,9.4; cc 5,29.4")]
        [InlineData("<div style='text-indent:40px'><div></div><b>cc</b></div>", "cc 5,9.4")]
        [InlineData("<div style='text-indent:40px'><div>aa</div><span>bb<div>cc</div>dd</span></div>", "aa 35.6,9.4; bb 5.6,29.4; cc 35,49.4; dd 5.6,69.4")]
        [InlineData("<div style='text-indent:40px hanging'>aa<div>bb</div>cc<br>dd</div>", "aa 5.6,9.4; bb 5.6,29.4; cc 35,49.4; dd 35.6,69.4")]
        [InlineData("<div style='text-indent:40px each-line'>aa<div>bb</div>cc<br>dd</div>", "aa 35.6,9.4; bb 35.6,29.4; cc 5,49.4; dd 35.6,69.4")]
        [InlineData("<div style='text-indent:40px;text-align:center;width:200px'><div>aa</div>bb</div>", "aa 90,9.4; bb 75,29.4")]
        [InlineData("<div style='text-indent:40px'><div style='float:left'>aa</div>bb</div>", "aa 35.6,9.4; bb 76.7,9.4")]
        [InlineData("<div style='text-indent:40px'><div style='position:absolute;top:100px'>aa</div>bb</div>", "aa 35.6,84.4; bb 35.6,9.4")]
        [InlineData("<div style='text-indent:40px;display:flex'><div>aa</div>bb</div>", "aa 35.6,9.4; bb 76.7,9.4")]
        [InlineData("<div style='text-indent:40px'><details open><summary style='list-style:none'>aa</summary>bb</details></div>", "aa 35.6,9.4; bb 35.6,29.4")]
        [InlineData("<div style='text-indent:40px;float:left'><div>aa</div>bbb ccc ddd</div>e", "aa 35.6,9.4; bbb 8.3,29.4; ccc 27,29.4; ddd 45.6,29.4; e 56.7,9.4")]
        public Task ItIsOnTheFirstLineOfTheElementOnly(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='text-indent:40px'>aa<div>bb</div>cc</div>", "aa 290.6,35.6; bb 270.6,35.6; cc 250.6,5")]
        public Task ItIsInVerticalText(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

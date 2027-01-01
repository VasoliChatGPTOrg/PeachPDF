using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS Box Alignment 3 section 5.1.1: <c>align-content</c> aligns what is in a block container along its block axis as one piece. The places were measured in Chromium. Protects the property on
    /// blocks and table cells, where it had no effect.
    /// </summary>
    public class AlignedBlockContentTests
    {
        [Theory]
        [InlineData("<div style='height:120px;align-content:center'>a</div>b", "a 2.8,44.4; b 2.8,99.4")]
        [InlineData("<div style='height:120px;align-content:end'>a<div>b</div></div>c", "a 2.8,59.4; b 2.8,79.4; c 2.5,99.4")]
        [InlineData("<div style='height:120px;align-content:start'>a</div>b", "a 2.8,9.4; b 2.8,99.4")]
        [InlineData("<div style='height:120px;align-content:space-around'>a</div>b", "a 2.8,44.4; b 2.8,99.4")]
        [InlineData("<div style='height:120px;align-content:space-between'>a</div>b", "a 2.8,9.4; b 2.8,99.4")]
        [InlineData("<div style='min-height:120px;align-content:center;padding:10px;border:4px solid'>a</div>b", "a 13.3,54.9; b 2.8,120.4")]
        [InlineData("<div style='display:inline-block;height:120px;align-content:center'>a</div>b", "a 2.8,44.4; b 8.3,44.4")]
        [InlineData("<div style='float:left;height:120px;align-content:end'>a</div>b", "a 2.8,79.4; b 8.3,9.4")]
        [InlineData("<div style='height:120px;align-content:center'><div style='float:left'>a<br>b</div>c</div>d", "a 2.8,34.4; b 2.8,54.4; c 8.1,34.4; d 2.8,99.4")]
        public Task ABlock(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // CSS Box Alignment 3 section 5.1.1: the default overflow alignment of a block container is safe; only <c>unsafe</c> moves the content out at its start.
        [Theory]
        [InlineData("<div style='margin-top:60px;height:20px;align-content:center'>a<br>b<br>c</div>", "a 2.8,54.4; b 2.8,74.4; c 2.5,94.4")]
        [InlineData("<div style='margin-top:60px;height:20px;align-content:unsafe center'>a<br>b<br>c</div>", "a 2.8,31.9; b 2.8,51.9; c 2.5,71.9")]
        [InlineData("<div style='margin-top:60px;height:20px;align-content:unsafe end'>a<br>b<br>c</div>", "a 2.8,9.4; b 2.8,29.4; c 2.5,49.4")]
        public Task ContentWithoutRoomStaysAtTheStart(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // CSS Box Alignment 3 section 5.1.1: a block container whose <c>align-content</c> is not <c>normal</c> establishes an independent formatting context.
        [Theory]
        [InlineData("a<div style='align-content:start'><p style='margin:10px 0'>b</p></div>c", "a 2.8,9.4; b 2.8,36.9; c 2.5,64.4")]
        [InlineData("a<div style='align-content:start'><div style='float:left'>b<br>c</div></div>d", "a 2.8,9.4; b 2.8,29.4; c 2.5,49.4; d 2.8,69.4")]
        public Task ItKeepsTheMarginsAndFloatsOfItsContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // CSS Box Alignment 3 section 5.1.1: in a table cell <c>align-content</c> other than <c>normal</c> takes the place of <c>vertical-align</c>.
        [Theory]
        [InlineData("<table style='border-spacing:0'><tr><td style='padding:0;height:120px'>a<td style='padding:0;align-content:end'>b<td style='padding:0;align-content:start'>c</table>", "a 2.8,44.4; b 8.3,79.4; c 13.6,9.4")]
        [InlineData("<table style='border-spacing:0'><tr><td style='padding:0;height:120px;vertical-align:top;align-content:center'>a<td style='padding:0;vertical-align:bottom;align-content:start'>b</table>", "a 2.8,44.4; b 8.3,9.4")]
        public Task ACell(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

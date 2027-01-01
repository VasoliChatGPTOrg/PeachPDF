using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The user agent style sheet of HTML section 15.3. The places were measured in Chromium.
    /// </summary>
    public class DefaultStylesOfElementsTests
    {
        // HTML section 15.3.3: "dialog:not([open]) { display: none; }"; section 15.3.1: "[popover]:not(:popover-open):not(dialog[open]) { display: none; }". Protects against the text of a closed one in the print.
        [Theory]
        [InlineData("a<dialog>b</dialog>c", "a 2.8,9.4; c 8.1,9.4")]
        [InlineData("a<div popover>b</div>c", "a 2.8,9.4; c 8.1,9.4")]
        [InlineData("a<div popover=manual>b</div>c", "a 2.8,9.4; c 8.1,9.4")]
        [InlineData("a<dialog open style='border:0;padding:0;margin:0'>b</dialog>c", "a 2.8,9.4; b 2.8,29.4; c 8.1,9.4")]
        public Task ADialogThatIsNotOpenIsNotThere(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // HTML section 15.3.8: "table { ... text-indent: initial; }".
        [Theory]
        [InlineData("<div style='text-indent:40px'><table style='border-spacing:0'><tr><td style='padding:0'>a</table>b</div>", "a 2.8,9.4; b 2.8,29.4")]
        [InlineData("<div style='text-indent:40px'><table style='border-spacing:0;text-indent:20px'><tr><td style='padding:0'>a</table>b</div>", "a 17.8,9.4; b 2.8,29.4")]
        public Task ATableDoesNotInheritTheIndent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // HTML section 15.3.10: "input, select, button, textarea { letter-spacing: initial; ... text-indent: initial; ... }".
        [Theory]
        [InlineData("<div style='letter-spacing:5px;word-spacing:10px;text-indent:20px'>a<button style='border:0;padding:0;font:inherit'>bb cc</button>d</div>", "a 19.7,9.4; bb 29.9,9.4; cc 43.2,9.4; d 52.9,9.4")]
        [InlineData("<div style='text-align:right'><button style='border:0;padding:0;font:inherit;width:100px'>bb</button></div>", "bb 262.5,9.4")]
        public Task AButtonDoesNotInheritTheSpacingOfItsText(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

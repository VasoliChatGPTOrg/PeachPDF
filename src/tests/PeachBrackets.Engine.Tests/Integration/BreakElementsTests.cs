using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Text directly in a flex or grid container is one anonymous item with the <c>br</c> and <c>wbr</c> between its parts (CSS Flexible Box Layout 1 section 4, CSS Grid Layout 2 section 6). The places were measured in Chromium.
    /// A <c>wbr</c> is a place
    /// where a line may end. Protects both, which were lost.
    /// </summary>
    public class BreakElementsTests
    {
        [Theory]
        [InlineData("<div style='display:flex'>aa<br>bb</div>c", "aa 5.6,9.4; bb 5.6,29.4; c 2.5,49.4")]
        [InlineData("<div style='display:flex'>aa<br><br>bb<div>dd</div></div>c", "aa 5.6,9.4; bb 5.6,49.4; dd 16.7,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid'>aa<br>bb<div>dd</div></div>c", "aa 5.6,9.4; bb 5.6,29.4; dd 5.6,49.4; c 2.5,69.4")]
        [InlineData("<div style='display:flex'><div>dd</div><br><div>ee</div></div>c", "dd 5.6,9.4; ee 16.7,9.4; c 2.5,29.4")]
        [InlineData("<div style='display:inline-flex'>aa<br>bb</div>c", "aa 5.6,9.4; bb 5.6,29.4; c 13.6,9.4")]
        [InlineData("<div style='display:flex;width:30pt'>aaaa<wbr>bbbb</div>c", "aaaa 11.1,9.4; bbbb 11.1,29.4; c 2.5,49.4")]
        public Task TheBreakIsOfTheText(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // HTML section 15.3.4 gives wbr a break opportunity, also where white-space allows none, and nobr none of its own.
        [Theory]
        [InlineData("<div style='width:30pt'>aaaa<wbr>bbbb</div>c", "aaaa 11.1,9.4; bbbb 11.1,29.4; c 2.5,49.4")]
        [InlineData("<div style='width:30pt'><b>aaaa<wbr></b>bbbb</div>c", "aaaa 11.1,9.4; bbbb 11.1,29.4; c 2.5,49.4")]
        [InlineData("<div style='width:30pt'><nobr>aaaa<wbr>bbbb</nobr></div>c", "aaaa 11.1,9.4; bbbb 11.1,29.4; c 2.5,49.4")]
        [InlineData("<div style='width:30pt'><nobr>aa bb cc</nobr></div>c", "aa 5.6,9.4; bb 19.5,9.4; cc 32.8,9.4; c 2.5,29.4")]
        [InlineData("<div style='float:left;width:min-content'>aaaa<wbr>bbbb</div>c", "aaaa 11.1,9.4; bbbb 11.1,29.4; c 24.7,9.4")]
        public Task AWordBreakIsAPlaceToBreak(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='display:flex'>aa<br>bb</div>c", "aa 290.6,5.6; bb 270.6,5.6; c 250.6,2.5")]
        [InlineData("<div style='display:grid'>aa<br><br>bb<div>dd</div></div>c", "aa 290.6,5.6; bb 250.6,5.6; dd 230.6,5.6; c 210.6,2.5")]
        public Task InVerticalTextToo(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS Grid Layout 2 section 7.2.3.2: rows repeated with <c>auto-fill</c> are as many as fit the definite size or <c>max-height</c> of the container, and as many as fulfil its definite <c>min-height</c> otherwise. The places were measured in Chromium.
    /// </summary>
    public class AutoFillRowsTests
    {
        [Theory]
        [InlineData("<div style='display:grid;min-height:90pt;grid-template-rows:repeat(auto-fill,30pt);grid-auto-flow:column;grid-auto-columns:30pt'><div>aa</div><div>bb</div><div>cc</div><div>dd</div><div>ee</div><div>ff</div><div>gg</div></div>h", "aa 5.6,9.4; bb 5.6,39.4; cc 5,69.4; dd 35.6,9.4; ee 35.6,39.4; ff 32.7,69.4; gg 65.6,9.4; h 2.8,99.4")]
        [InlineData("<div style='display:grid;max-height:90pt;grid-template-rows:repeat(auto-fill,30pt);grid-auto-flow:column;grid-auto-columns:30pt'><div>aa</div><div>bb</div><div>cc</div><div>dd</div><div>ee</div><div>ff</div><div>gg</div></div>h", "aa 5.6,9.4; bb 5.6,39.4; cc 5,69.4; dd 35.6,9.4; ee 35.6,39.4; ff 32.7,69.4; gg 65.6,9.4; h 2.8,99.4")]
        [InlineData("<div style='display:grid;height:90pt;grid-template-rows:repeat(auto-fill,30pt);grid-auto-flow:column;grid-auto-columns:30pt'><div>aa</div><div>bb</div><div>cc</div><div>dd</div><div>ee</div><div>ff</div><div>gg</div></div>h", "aa 5.6,9.4; bb 5.6,39.4; cc 5,69.4; dd 35.6,9.4; ee 35.6,39.4; ff 32.7,69.4; gg 65.6,9.4; h 2.8,99.4")]
        [InlineData("<div style='display:grid;min-height:90pt;max-height:200pt;grid-template-rows:repeat(auto-fill,30pt);grid-auto-flow:column;grid-auto-columns:30pt'><div>aa</div><div>bb</div><div>cc</div><div>dd</div><div>ee</div><div>ff</div><div>gg</div></div>h", "aa 5.6,9.4; bb 5.6,39.4; cc 5,69.4; dd 5.6,99.4; ee 5.6,129.4; ff 2.7,159.4; gg 35.6,9.4; h 2.8,189.4")]
        public Task TheLimitsOfTheHeightCount(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

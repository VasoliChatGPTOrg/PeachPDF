using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The sizes an <c>aspect-ratio</c> gives an item of a flex or grid container (css-sizing-4 section 4.2, css-flexbox-1 sections 4.5, 9.2 and 9.8, css-grid-1 section 6.2). The places were
    /// measured in Chromium: a word at the end of a line shows how wide the item is, and what follows it how high.
    /// </summary>
    public class AspectRatioOfFlexAndGridItemsTests
    {
        // css-flexbox-1 section 9.8: an item stretched by the only line of a container with a definite height has that height.
        [Theory]
        [InlineData("<div style='display:flex;height:60px;width:300px'><div style='text-align:right;aspect-ratio:2;'>a</div><div>b</div></div>", "a 87.2,9.4; b 92.8,9.4")]
        [InlineData("<div style='display:flex;height:60px;width:300px'><div style='text-align:right;aspect-ratio:2;border:4px solid;padding:12px'>a</div><div>b</div></div>", "a 51.2,21.4; b 68.8,9.4")]
        [InlineData("<div style='display:flex;width:300px'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div><div>b</div></div>c", "a 57.2,9.4; b 62.8,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:flex;width:300px'><div style='text-align:right;aspect-ratio:2;flex:1'>a</div><div style='text-align:right;aspect-ratio:2;flex:1'>a</div></div>c", "a 109.7,9.4; a 222.2,9.4; c 2.5,65.6")]
        [InlineData("<div style='display:flex;width:300px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;width:80px'>a</div><div>b</div></div>c", "a 57.2,9.4; b 62.8,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:flex;width:300px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;min-height:40px'>a</div><div>b</div></div>c", "a 57.2,9.4; b 62.8,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:flex;width:300px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;flex:1;max-height:40px'>a</div><div>b</div></div>c", "a 216.7,9.4; b 222.2,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:flex;width:120px'><div style='text-align:right;aspect-ratio:2;height:80px'>a</div><div style='flex:none;width:80px'>b</div></div>c", "a 117.2,9.4; b 122.8,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:flex;width:120px'><div style='text-align:right;aspect-ratio:2;height:80px;min-width:0'>a</div><div style='flex:none;width:80px'>b</div></div>c", "a 27.2,9.4; b 32.8,9.4; c 2.5,69.4")]
        public Task InARow(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-flexbox-1 section 9.9.1: the container is as wide as what its items ask for.
        [Theory]
        [InlineData("<span style='display:inline-flex;height:60px'><div style='text-align:right;aspect-ratio:2;'>a</div></span>b", "a 87.2,9.4; b 92.8,9.4")]
        [InlineData("<span style='display:inline-flex;height:60px'><img src='{img}' style=''></span>b", "img 0,0,45,45; b 47.8,41.6")]
        [InlineData("<span style='display:inline-flex;height:60px'><svg viewBox='0 0 20 10'  style=''></svg></span>b", "b 92.8,41.6")]
        [InlineData("<span style='display:inline-flex;height:60px'><svg viewBox='0 0 20 10'  style='max-width:40px'></svg></span>b", "b 32.8,41.6")]
        [InlineData("<div style='float:left;display:flex;height:60px'><div style='text-align:right;aspect-ratio:2;margin:10px 0'>a</div><div>b</div></div>c", "a 57.2,16.9; b 62.8,9.4; c 68.1,9.4")]
        [InlineData("<span style='display:inline-flex;height:60px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;'>a</div></span>b", "a 2.8,9.4; b 8.3,9.4")]
        [InlineData("<span style='display:inline-flex'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div></span>b", "a 57.2,9.4; b 62.8,9.4")]
        public Task InAContainerOfTheSizeOfItsContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-flexbox-1 section 9.2: the height of an item is what the ratio makes of its width.
        [Theory]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px'><div style='text-align:right;aspect-ratio:2;'>a</div><div>b</div></div>c", "a 87.2,9.4; b 2.8,54.4; c 2.5,74.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;'>a</div><div>b</div></div>c", "a 37.2,9.4; b 2.8,29.4; c 2.5,49.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div><div>b</div></div>c", "a 57.2,9.4; b 2.8,39.4; c 2.5,59.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div><div>b</div></div>c", "a 87.2,9.4; b 2.8,39.4; c 2.5,59.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:200px;align-items:center'><div style='text-align:right;aspect-ratio:2;width:50%'>a</div><div>b</div></div>c", "a 109.7,9.4; b 75,46.9; c 2.5,66.9")]
        [InlineData("<div style='display:flex;flex-direction:column;width:200px;height:160px;align-items:flex-start'><div style='text-align:right;aspect-ratio:2;flex:1'>a</div><div>b</div></div>c", "a 197.2,9.4; b 2.8,109.4; c 2.5,129.4")]
        public Task InAColumn(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-flexbox-1 section 9.2 step 3: the hypothetical size of an item is within its limits; a percentage of a height nobody knows is none.
        [Theory]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px'><div style='height:80px;max-height:40px'>a</div><div>b</div></div>c", "a 2.8,9.4; b 2.8,39.4; c 2.5,59.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px'><div style='max-height:50%'>a</div><div>b</div></div>c", "a 2.8,9.4; b 2.8,29.4; c 2.5,49.4")]
        [InlineData("<div style='display:flex;flex-direction:column;width:120px'><div style='height:50%'>a</div><div>b</div></div>c", "a 2.8,9.4; b 2.8,29.4; c 2.5,49.4")]
        public Task AMaximumHeightInAColumnOfAutomaticHeight(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-sizing-3 section 5.2.2: a picture that can be as narrow as nothing gives way entirely.
        [Theory]
        [InlineData("<div style='display:flex;width:200px;align-items:flex-start'><img src='{img}' style='width:100%'><img src='{img}' style='width:100%'></div>c", "img 0,0,75,75; img 75,0,75,75; c 2.5,84.4")]
        [InlineData("<div style='display:flex;width:200px;align-items:flex-start'><img src='{img}' style='width:100%;height:20px'><img src='{img}' style='width:100%;height:20px'></div>c", "img 0,0,75,15; img 75,0,75,15; c 2.5,24.4")]
        [InlineData("<span style='display:inline-flex;width:200px'><img src='{img}' style='width:50%'></span>c", "img 0,0,75,75; c 152.5,71.6")]
        public Task PicturesSizedByAPercentage(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-grid-1 section 6.2: an item with a ratio is not stretched in both axes.
        [Theory]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px'><div style='text-align:right;aspect-ratio:2;'>a</div></div>c", "a 87.2,9.4; c 2.5,54.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px 80px'><div style='text-align:right;aspect-ratio:2;'>a</div><div style='height:100px'>b</div></div>c", "a 87.2,9.4; b 92.8,9.4; c 2.5,84.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:80px'><div style='text-align:right;aspect-ratio:2;align-self:stretch'>a</div></div>c", "a 117.2,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:40px'><div style='text-align:right;aspect-ratio:2;justify-self:start'>a</div></div>c", "a 57.2,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:80px;place-items:center'><div style='text-align:right;aspect-ratio:2;'>a</div></div>c", "a 45,29.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:80px'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div></div>c", "a 57.2,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:80px'><div style='text-align:right;aspect-ratio:2;height:40px;justify-self:stretch'>a</div></div>c", "a 87.2,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px'><div style='text-align:right;aspect-ratio:2;max-height:40px'>a</div></div>c", "a 57.2,9.4; c 2.5,39.4")]
        [InlineData("<div style='display:grid;width:200px;grid-template-columns:120px;grid-template-rows:80px;align-items:start'><div style='text-align:right;aspect-ratio:2;height:50%'>a</div></div>c", "a 57.2,9.4; c 2.5,69.4")]
        [InlineData("<div style='display:grid;width:300px;grid-template-columns:repeat(3,1fr);gap:12px'><div style='text-align:right;aspect-ratio:2;'>a</div><div style='text-align:right;aspect-ratio:2;'>a</div><div style='text-align:right;aspect-ratio:2;'>a</div><div style='text-align:right;aspect-ratio:2;'>a</div></div>c", "a 66.2,9.4; a 144.2,9.4; a 222.2,9.4; a 66.2,52.9; c 2.5,87.4")]
        public Task InAGrid(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

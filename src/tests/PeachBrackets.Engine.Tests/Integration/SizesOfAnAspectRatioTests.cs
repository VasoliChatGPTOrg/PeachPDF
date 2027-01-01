using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The sizes an <c>aspect-ratio</c> gives: "its automatic sizes are calculated the same as for a replaced element with a natural aspect ratio and no natural size in that axis"
    /// (css-sizing-4 section 4.2). The places were measured in Chromium: a word at the end of a line shows how wide the box is, and what follows it how high. Protects boxes with a height or a limit of it, which
    /// filled the width that was there.
    /// </summary>
    public class SizesOfAnAspectRatioTests
    {
        // css-sizing-4 section 4.2: the axis the ratio works out is definite when the other one is.
        [Theory]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div>b</div>", "a 57.2,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:40px;border:4px solid;padding:12px'>a</div>b</div>", "a 69.2,21.4; b 2.8,63.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:80px;box-sizing:border-box;border:4px solid;padding:12px'>a</div>b</div>", "a 105.2,21.4; b 2.8,69.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:80px;box-sizing:border-box;aspect-ratio:auto 2;border:4px solid;padding:12px'>a</div>b</div>", "a 81.2,21.4; b 2.8,69.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:40px;margin:0 auto'>a</div>b</div>", "a 139.7,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:40px;margin-left:auto'>a</div>b</div>", "a 222.2,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px' dir=rtl><div style='text-align:right;aspect-ratio:2;height:40px'>a</div>b</div>", "a 222.2,9.4; b 222.2,39.4")]
        [InlineData("<div style='width:300px;height:120px'><div style='text-align:right;aspect-ratio:2;height:50%'>a</div>b</div>", "a 87.2,9.4; b 2.8,54.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:60px;max-width:80px'>a</div>b</div>", "a 57.2,9.4; b 2.8,54.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:60px;min-width:180px'>a</div>b</div>", "a 132.2,9.4; b 2.8,54.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:1/4;height:40px'>longer</div>b</div>", "longer 13.9,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:1/4;height:40px;min-width:0'>longer</div>b</div>", "longer 13.9,9.4; b 2.8,39.4")]
        [InlineData("<div style='float:left;text-align:right;aspect-ratio:2;height:40px'>a</div>b", "a 57.2,9.4; b 62.8,9.4")]
        [InlineData("<span style='display:inline-block;text-align:right;aspect-ratio:2;height:40px;vertical-align:top'>a</span>b", "a 57.2,9.4; b 62.8,9.4")]
        [InlineData("<div style='position:absolute;text-align:right;aspect-ratio:2;height:40px'>a</div>", "a 57.2,9.4")]
        [InlineData("<div style='float:left'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div>b</div>c", "a 57.2,9.4; b 2.8,39.4; c 62.5,9.4")]
        [InlineData("<table style='border-spacing:0'><tr><td style='padding:0'><div style='text-align:right;aspect-ratio:2;height:40px'>a</div><td style='padding:0'>b</table>", "a 57.2,9.4; b 62.8,14.4")]
        public Task GiveABlockWithAHeightItsWidth(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-sizing-4 section 4.4: the limits of one axis are limits of the other through the ratio.
        [Theory]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;max-height:40px'>a</div>b</div>", "a 57.2,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;min-height:200px'>a</div>b</div>", "a 297.2,9.4; b 2.8,159.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:80px;max-height:40px'>a</div>b</div>", "a 57.2,9.4; b 2.8,39.4")]
        [InlineData("<div style='width:300px'><div style='text-align:right;aspect-ratio:2;height:20px;min-height:40px'>a</div>b</div>", "a 57.2,9.4; b 2.8,39.4")]
        [InlineData("<div style='float:left;text-align:right;aspect-ratio:2;min-height:40px'>a</div>b", "a 57.2,9.4; b 62.8,9.4")]
        [InlineData("<div style='float:left;text-align:right;aspect-ratio:2;max-height:40px'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq rr ss tt</div>b", "aa 13.9,9.4; bb 27.8,9.4; cc 41.1,9.4; dd 54.4,9.4; ee 11.3,29.4; ff 22.3,29.4; gg 33.3,29.4; hh 47.2,29.4; ii 57.8,29.4; jj 4.5,49.4; kk 14.5,49.4; ll 24.5,49.4; mm 37.8,49.4; nn 54.4,49.4; oo 17.2,69.4; pp 31.1,69.4; qq 45,69.4; rr 56.7,69.4; ss 46.7,89.4; tt 57.2,89.4; b 62.8,9.4")]
        public Task FollowTheLimitsOfTheHeight(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // css-sizing-4 section 4.3: "the automatic minimum size in the ratio-dependent axis [...] is its min-content size".
        [Theory]
        [InlineData("<div style='width:80px'><div style='aspect-ratio:2'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq rr ss tt</div>b</div>", "aa 5.6,9.4; bb 19.5,9.4; cc 32.8,9.4; dd 46.1,9.4; ee 5.6,29.4; ff 16.6,29.4; gg 27.6,29.4; hh 41.5,29.4; ii 52.1,29.4; jj 2.2,49.4; kk 12.2,49.4; ll 22.2,49.4; mm 35.5,49.4; nn 52.2,49.4; oo 5.6,69.4; pp 19.5,69.4; qq 33.4,69.4; rr 45,69.4; ss 5,89.4; tt 15.5,89.4; b 2.8,109.4")]
        [InlineData("<div style='width:80px'><div style='aspect-ratio:2;min-height:0'>aa bb cc dd ee ff gg</div></div>", "aa 5.6,9.4; bb 19.5,9.4; cc 32.8,9.4; dd 46.1,9.4; ee 5.6,29.4; ff 16.6,29.4; gg 27.6,29.4")]
        [InlineData("<div style='width:80px'><div style='aspect-ratio:2;border:4px solid;padding:12px'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq rr ss tt</div>b</div>", "aa 17.6,21.4; bb 31.5,21.4; cc 17,41.4; dd 30.3,41.4; ee 17.6,61.4; ff 28.6,61.4; gg 39.6,61.4; hh 17.6,81.4; ii 28.1,81.4; jj 35.3,81.4; kk 17,101.4; ll 27,101.4; mm 20.3,121.4; nn 37,121.4; oo 17.6,141.4; pp 31.5,141.4; qq 17.6,161.4; rr 29.2,161.4; ss 40.3,161.4; tt 14.8,181.4; b 2.8,213.4")]
        [InlineData("<div style='width:200px'><div style='aspect-ratio:4'><div style='height:80px'>a</div></div>b</div>", "a 2.8,9.4; b 2.8,69.4")]
        public Task LeaveRoomForTheContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // A percentage of the height the ratio gives is definite (css-sizing-4 section 4.2).
        [Theory]
        [InlineData("<div style='width:160px'><div style='aspect-ratio:2'><img src='{img}' style='display:block;height:100%'></div>b</div>", "img 0,0,60,60; b 2.8,69.4")]
        [InlineData("<div style='width:160px'><div style='aspect-ratio:2'><img src='{img}' style='display:block;width:100%;height:100%'></div>b</div>", "img 0,0,120,60; b 2.8,69.4")]
        [InlineData("<div style='width:160px'><div style='aspect-ratio:2;height:40px'><img src='{img}' style='display:block;width:100%;height:100%'></div>b</div>", "img 0,0,60,30; b 2.8,39.4")]
        [InlineData("<div style='width:160px'><div style='aspect-ratio:2;display:flex;align-items:center;justify-content:center'><img src='{img}' style='width:20px'></div>b</div>", "img 52.5,22.5,15,15; b 2.8,69.4")]
        public Task AreThoseOfAPictureInTheBox(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // The width of a box of vertical text is its block size, which the ratio makes of the length of its lines.
        [Theory]
        [InlineData("<div style='aspect-ratio:1/2'>a</div>b", "a 290.6,2.8; b 245.6,2.8")]
        [InlineData("<div style='aspect-ratio:2;height:40px'>a</div>b", "a 290.6,2.8; b 230.6,2.8")]
        [InlineData("<div style='aspect-ratio:2;width:80px;text-align:right;'>a</div>b", "a 290.6,27.2; b 230.6,2.8")]
        [InlineData("<div style='aspect-ratio:1;max-width:60px;text-align:right;'>a</div>b", "a 290.6,42.2; b 245.6,2.8")]
        [InlineData("<div style='aspect-ratio:1/2;border:4px solid;padding:12px'>a</div>b", "a 278.6,14.8; b 233.6,2.8")]
        [InlineData("<div style='aspect-ratio:1/2'><div>a</div><div>b</div></div>c", "a 290.6,2.8; b 270.6,2.8; c 245.6,2.5")]
        [InlineData("<div style='aspect-ratio:1/20'>aa bb cc dd ee ff gg hh ii jj kk</div>c", "aa 290.6,5.6; bb 290.6,19.5; cc 290.6,32.8; dd 290.6,46.1; ee 290.6,60; ff 290.6,71; gg 290.6,82.1; hh 270.6,5.6; ii 270.6,16.1; jj 270.6,23.3; kk 270.6,33.3; c 250.6,2.5")]
        public Task OfVerticalText(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl;height:120px", places);

        [Theory]
        [InlineData("<div style='width:200px'><div style='writing-mode:vertical-rl;aspect-ratio:2;height:40px'>a</div>b</div>", "a 50.6,2.8; b 2.8,39.4")]
        [InlineData("<div style='float:left;writing-mode:vertical-rl;aspect-ratio:2'>aaaa bbbb</div>b", "aaaa 85.1,11.1; bbbb 85.1,36.1; b 97.3,9.4")]
        public Task OfVerticalTextInHorizontalText(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

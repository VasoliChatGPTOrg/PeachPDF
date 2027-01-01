using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a later column of a container begins with that starts low on its page, where the columns of the next page have room for it in one piece (css-break-3 sections 4.3 and 4.4). The places were measured in Chromium's print.
    /// </summary>
    public class BoxesKeptWholeInLowColumnsTests
    {
        // It was divided at the foot of the page because it was the first in its column.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><div class=whole><p>u1<br>u2</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; b1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><div class=whole><p>u1<br>u2<br>u3<br>u4</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><p class=whole>u1<br>u2<br>u3</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u3 0,7.1; b1 0,52.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><p class=whole>u1<br>u2<br>u3</p></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u3 0,7.1; b1 0,52.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><div class=whole><p>u1</p><p>v1</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1 0,7.1; v1 0,22.1; b1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><div class=whole><p>u1</p><p>v1<br>v2<br>v3</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1 0,7.1; v1-v3 0,22.1; b1 0,67.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><table class=whole><caption>x1</caption><tr><td><p>u1</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | x1 44.8,7.1; u1 0,22.1; b1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><table class=whole><caption>x1</caption><tr><td><p>u1<br>u2<br>u3</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | x1 44.8,7.1; u1-u3 0,22.1; b1 0,67.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><ul><li class=whole><p>u1<br>u2</p></li></ul></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 15,7.1; b1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><ul><li class=whole><p>u1<br>u2<br>u3<br>u4</p></li></ul></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u4 15,7.1; b1 0,67.1")]
        public Task ABoxThatAvoidsABreak_GoesToTheNextPageWhole(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Each of them is laid out by an engine of its own, and was divided like a block.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><table class=whole><tr><td><p>u1<br>u2</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; b1 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><table class=whole><tr><td><p>u1<br>u2<br>u3<br>u4</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><div class='row whole'><div><p>u1<br>u2<br>u3<br>u4</p></div></div></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2</p><div class='row whole'><div><p>u1<br>u2<br>u3<br>u4</p></div></div></div><p>b1</p>",
            "top 0,7.1; a1-a2 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1</p><div class='grid whole'><div><p>u1<br>u2<br>u3<br>u4</p></div></div></div><p>b1</p>",
            "top 0,7.1; a1 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2</p><div class='grid whole'><div><p>u1<br>u2<br>u3<br>u4</p></div></div></div><p>b1</p>",
            "top 0,7.1; a1-a2 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        public Task ATableAGridOrAFlexRow_GoesToTheNextPageWhole(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Its column kept fewer lines than <c>orphans</c> asks for.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><p>u1<br>u2</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; b1 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><p>u1<br>u2<br>u3<br>u4</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; u3-u4 97.5,7.1; b1 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><table class=><tr><td><p>u1<br>u2</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; b1 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><table class=><tr><td><p>u1<br>u2<br>u3<br>u4</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u2 0,7.1; u3-u4 97.5,7.1; b1 0,37.1")]
        public Task AParagraphWithoutRoomForItsOrphans_GoesToTheNextPageWhole(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Three columns, columns below a heading that spans them, in another box, list, grid or flex item.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=three><p>a1</p><div class=whole><p>u1<br>u2<br>u3<br>u4</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><h3 class=span>s1</h3><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; s1 0,127.1; a1 0,142.1 | u1-u3 0,7.1; b1 0,52.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><div class=tint><div><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div></div></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1; tint 135-150 | u1-u3 0,7.1; b1 0,52.1; tint 0-45")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><div class=tint><div><div class=whole><p>u1<br>u2<br>u3</p></div></div></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u3 0,7.1; b1 0,52.1; tint 0-45")]
        [InlineData("<div style='height:180px'>top</div><ul><li><div class=cols><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div></div></li></ul><p>b1</p>",
            "top 0,7.1; a1 15,142.1 | u1-u3 15,7.1; b1 0,52.1")]
        [InlineData("<div style='height:180px'>top</div><div class=grid><div><div class=cols><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div></div></div><p>g1</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1; g1 97.5,142.1 | u1-u3 0,7.1; b1 0,52.1")]
        [InlineData("<div style='height:180px'>top</div><div class=row><div><div class=cols><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div></div></div><p>g1</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1; g1 97.5,142.1 | u1-u3 0,7.1; b1 0,52.1")]
        [InlineData("<div style='height:160px'>top</div><div class=three><p>a1<br>a2</p><div class=whole><p>u1<br>u2<br>u3<br>u4</p></div></div><p>b1</p>",
            "top 0,7.1; a1-a2 0,127.1 | u1-u4 0,7.1; b1 0,67.1")]
        [InlineData("<div style='height:140px'>top</div><div class=cols><h3 class=span>s1</h3><p>a1<br>a2</p><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; s1 0,112.1; a1-a2 0,127.1 | u1-u3 0,7.1; b1 0,52.1")]
        public Task ItGoesOn_WhereverTheColumnsAre(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The rest of the content is balanced in the columns of the next page.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><div class=whole><p>u1<br>u2<br>u3</p></div><p>c1<br>c2<br>c3<br>c4<br>c5</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | u1-u3 0,7.1; c3-c5 97.5,7.1; c1-c2 0,52.1; b1 0,82.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2</p><div class=whole><p>u1<br>u2<br>u3</p></div><p>c1<br>c2<br>c3<br>c4<br>c5</p></div><p>b1</p>",
            "top 0,7.1; a1-a2 0,127.1 | u1-u3 0,7.1; c3-c5 97.5,7.1; c1-c2 0,52.1; b1 0,82.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><ul><li class=whole><p>u1<br>u2<br>u3</p></li></ul><p>c1<br>c2<br>c3<br>c4<br>c5</p></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | c1-c2 0,52.1; b1 0,82.1; u1-u3 15,7.1; c3-c5 97.5,7.1")]
        public Task WhatFollowsIt_GoesOnBelowIt(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The heading alone was left in the column, or the box was divided below it.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><h3>h1</h3><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | h1 0,7.1; u1-u3 0,22.1; b1 0,67.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><div><h3>h1</h3></div><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | h1 0,7.1; u1-u3 0,22.1; b1 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=cols><p>a1<br>a2</p><h3>h1</h3><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; a1-a2 0,127.1 | h1 0,7.1; u1-u3 0,22.1; b1 0,67.1")]
        [InlineData("<div style='height:180px'>top</div><div class=cols><p>a1</p><h3>h1</h3><ul><li class=whole><p>u1<br>u2<br>u3</p></li></ul></div><p>b1</p>",
            "top 0,7.1; a1 0,142.1 | h1 0,7.1; u1-u3 15,22.1; b1 0,67.1")]
        public Task AHeadingAboveIt_GoesWithIt(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

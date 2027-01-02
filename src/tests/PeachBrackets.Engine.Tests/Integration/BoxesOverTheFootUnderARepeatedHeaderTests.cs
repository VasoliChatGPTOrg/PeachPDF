using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A box of a stated height that reaches over the foot of the page, in a row of a table that repeats its header or footer: what follows is below its rest. The places were measured in Chromium's print.
    /// </summary>
    public class BoxesOverTheFootUnderARepeatedHeaderTests
    {
        // It was printed over the box, or over the header.
        [Theory]
        [InlineData("<div style='height:90px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,74.6; z1 0,89.6; z2 29.2,89.6; x1 0,104.6; k1 29.2,104.6 | t1 0,7.1; i1-i2 29.2,37.1; y1 0,67.1; c1 0,82.1; y2 29.2,67.1")]
        [InlineData("<div style='height:90px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,74.6; z2 29.2,74.6; x1 0,89.6; k1 29.2,89.6; t1 0,142.1 | i1-i2 29.2,22.1; y1 0,52.1; t1 0,67.1; c1 0,82.1; y2 29.2,52.1")]
        [InlineData("<div style='height:90px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,74.6; z1 0,89.6; z2 29.2,89.6; x1 0,104.6; k1 29.2,104.6 | t1 0,7.1; i1-i2 29.2,37.1; a1 29.2,67.1; y1 0,82.1; c1 0,97.1; y2 29.2,82.1")]
        [InlineData("<div style='height:90px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,74.6; z2 29.2,74.6; x1 0,89.6; k1 29.2,89.6; t1 0,142.1 | i1-i2 29.2,22.1; a1 29.2,52.1; y1 0,67.1; t1 0,82.1; c1 0,97.1; y2 29.2,67.1")]
        [InlineData("<div style='height:110px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,89.6; z1 0,104.6; z2 29.2,104.6; x1 0,119.6; k1 29.2,119.6 | t1 0,7.1; i1-i2 29.2,52.1; y1 0,82.1; c1 0,97.1; y2 29.2,82.1")]
        [InlineData("<div style='height:110px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,89.6; z2 29.2,89.6; x1 0,104.6; k1 29.2,104.6; t1 0,142.1 | i1-i2 29.2,37.1; y1 0,67.1; t1 0,82.1; c1 0,97.1; y2 29.2,67.1")]
        [InlineData("<div style='height:110px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,89.6; z1 0,104.6; z2 29.2,104.6; x1 0,119.6; k1 29.2,119.6 | t1 0,7.1; i1-i2 29.2,52.1; a1 29.2,82.1; y1 0,97.1; c1 0,112.1; y2 29.2,97.1")]
        [InlineData("<div style='height:110px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,89.6; z2 29.2,89.6; x1 0,104.6; k1 29.2,104.6; t1 0,142.1 | i1-i2 29.2,37.1; a1 29.2,67.1; y1 0,82.1; t1 0,97.1; c1 0,112.1; y2 29.2,82.1")]
        [InlineData("<div style='height:130px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,104.6; z1 0,119.6; z2 29.2,119.6; x1 0,134.6; k1 29.2,134.6 | t1 0,7.1; i1-i2 29.2,67.1; y1 0,97.1; c1 0,112.1; y2 29.2,97.1")]
        [InlineData("<div style='height:130px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; t1 0,104.6; z1 0,119.6; z2 29.2,119.6; x1 0,134.6; k1 29.2,134.6 | t1 0,7.1; i1-i2 29.2,67.1; a1 29.2,97.1; y1 0,112.1; c1 0,127.1; y2 29.2,112.1")]
        [InlineData("<div style='height:130px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><p>k1</p><div class=stack><div><div style='width:60px;height:70px;background:#ccc'></div><p>i1<br>i2</p></div><p>a1</p></div></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,104.6; z2 29.2,104.6; x1 0,119.6; k1 29.2,119.6; t1 0,142.1 | i1-i2 29.2,52.1; a1 29.2,82.1; y1 0,97.1; t1 0,112.1; c1 0,127.1; y2 29.2,97.1")]
        public Task WhatFollowsIsBelowTheRest(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

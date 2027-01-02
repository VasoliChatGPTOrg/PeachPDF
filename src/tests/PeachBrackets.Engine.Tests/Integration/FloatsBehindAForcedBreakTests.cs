using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A float behind a page break that the document forces, in a box that holds its floats. The places were measured in Chromium's print.
    /// </summary>
    public class FloatsBehindAForcedBreakTests
    {
        // The next row, or the text behind the box, was printed over it.
        [Theory]
        [InlineData("<p>top</p><div class=row><div><p>h1</p><p style='break-before:page'>h2</p><div style='float:left;width:60px'>f1<br>f2<br>f3</div></div></div><p>c1</p>",
            "top 0,7.1; h1 0,22.1 | h2 0,7.1; f1-f3 0,22.1; c1 0,67.1")]
        [InlineData("<p>top</p><table><tr><td><p>h1</p><div style='float:left;width:60px'>f1<br>f2<br>f3</div><p style='break-before:page'>h2</p></td></tr></table><p>c1</p>",
            "top 0,7.1; h1 0,22.1; f1-f3 0,37.1 | h2 0,7.1; c1 0,22.1")]
        [InlineData("<p>top</p><div class=row><div><p>h1</p><div style='break-before:page'></div><div style='float:left;width:60px'>f1<br>f2<br>f3</div></div></div><p>c1</p>",
            "top 0,7.1; h1 0,22.1 | f1-f3 0,7.1; c1 0,52.1")]
        [InlineData("<p>top</p><div class=row><div><p>h1</p><p style='break-before:page'>h2</p><div style='float:left;width:60px'>f1<br>f2<br>f3</div><p>k1</p></div></div><p>c1</p>",
            "top 0,7.1; h1 0,22.1 | h2 0,7.1; f1-f3 0,22.1; c1 0,67.1; k1 45,22.1")]
        [InlineData("<p>top</p><div class=row><div><p>h1</p><p style='break-after:page'>h2</p><div style='float:left;width:60px'>f1<br>f2<br>f3</div><p>k1</p></div></div><p>c1</p>",
            "top 0,7.1; h1-h2 0,22.1 | f1-f3 0,7.1; c1 0,52.1; k1 45,7.1")]
        [InlineData("<p>top</p><div class=row><div><p>h1</p><p style='break-after:page'>h2</p><p>k1</p><div style='float:left;width:60px'>f1<br>f2<br>f3</div></div></div><p>c1</p>",
            "top 0,7.1; h1-h2 0,22.1 | k1 0,7.1; f1-f3 0,22.1; c1 0,67.1")]
        public Task WhatFollowsIsBelowTheFloat(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The break was taken twice, and the last page of the table had its footer twice.
        [Theory]
        [InlineData("<div style='height:20px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><table style='break-after:page'><tr><td>a1</td></tr><tr><td>a2</td></tr></table><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1-a2 0,22.1; t1 0,142.1; x1 165.8,22.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:20px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><p style='break-after:page'>a1</p><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1 0,22.1; t1 0,142.1; x1 165.8,22.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:60px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><table style='break-after:page'><tr><td>a1</td></tr><tr><td>a2</td></tr></table><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1-a2 0,52.1; t1 0,142.1; x1 165.8,52.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:60px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><p style='break-after:page'>a1</p><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1 0,52.1; t1 0,142.1; x1 165.8,52.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:100px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><table style='break-after:page'><tr><td>a1</td></tr><tr><td>a2</td></tr></table><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1-a2 0,82.1; t1 0,142.1; x1 165.8,82.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:100px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><p style='break-after:page'>a1</p><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1 0,82.1; t1 0,142.1; x1 165.8,82.1 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:130px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><table style='break-after:page'><tr><td>a1</td></tr><tr><td>a2</td></tr></table><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1-a2 0,104.6; t1 0,142.1; x1 165.8,104.6 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        [InlineData("<div style='height:130px'>top</div><table><tfoot><tr><td>t1</td></tr></tfoot><tbody><tr><td><p style='break-after:page'>a1</p><div style='float:left;width:60px'>f1<br>f2</div><p>k1</p></td><td>x1</td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><div class=whole><div style='height:56px;background:#ccc'></div><p>c1</p></div>",
            "top 0,7.1; a1 0,104.6; t1 0,142.1; x1 165.8,104.6 | f1-f2 0,7.1; k1 45,7.1; y1 0,37.1; t1 0,52.1; c1 0,109.1; y2 165.8,37.1")]
        public Task TheFooterIsRepeatedOnce(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The edges of a box whose content goes on or ends at the foot of a page. The places were measured in Chromium's print.
    /// </summary>
    public class EdgesAtTheFootOfAPageTests
    {
        // The box began at the foot of the page with an empty strip.
        [Theory]
        [InlineData("<div style='height:155px'>top</div><div class='tint cols pad'><p>b1<br>b2</p></div><p>e1</p>",
            "top 0,7.1 | b1-b2 3,10.1; e1 0,43.1; tint 0-36")]
        [InlineData("<div style='height:140px'>top</div><div class='tint cols pad'><p>b1<br>b2<br>b3<br>b4<br>b5</p></div><p>e1</p>",
            "top 0,7.1; b1-b2 3,115.1; b3-b4 97.5,115.1; tint 105-150 | b5 3,7.1; e1 0,25.1; tint 0-18")]
        [InlineData("<div style='height:155px'>top</div><div class='tint cols pad'><ul><li>a1<br>a2</li><li>b1</li></ul></div><p>e1</p>",
            "top 0,7.1 | a1-a2 18,10.1; e1 0,43.1; b1 112.5,10.1; tint 0-36")]
        [InlineData("<div style='height:155px'>top</div><div class='tint cols pad'><table><tr><td>a1<br>a2</td><td>b1</td></tr><tr><td>c1</td><td>d1</td></tr></table></div><p>e1</p>",
            "top 0,7.1 | a1-a2 3,10.1; e1 0,43.1; b1 50.2,10.1; c1 97.5,10.1; d1 144.7,10.1; tint 0-36")]
        public Task OfABoxWithColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The same with items and rows.
        [Theory]
        [InlineData("<div style='height:195px'>top</div><div class='tint pad'><table><tr><td>a1<br>a2</td><td>b1</td></tr><tr><td>c1</td><td>d1</td></tr></table></div><p>e1</p>",
            "top 0,7.1 | a1-a2 3,10.1; b1 97.5,10.1; c1 3,40.1; e1 0,58.1; d1 97.5,40.1; tint 0-51")]
        [InlineData("<div style='height:178px'>top</div><div class='tint pad'><table><tr><td>a1<br>a2</td><td>b1</td></tr><tr><td>c1</td><td>d1</td></tr></table></div><p>e1</p>",
            "top 0,7.1 | a1-a2 3,10.1; b1 97.5,10.1; c1 3,40.1; e1 0,58.1; d1 97.5,40.1; tint 0-51")]
        [InlineData("<div style='height:186px'>top</div><div class='tint stack pad'><div style='float:right;width:70px'><div style='width:60px;height:70px;background:#aac'></div>d1</div><p>b1<br>b2<br>b3<br>b4<br>b5<br>b6</p></div><p>e1</p>",
            "top 0,7.1; tint 139.5-150 | d1 3,52.1; b1-b4 3,67.1; tint 0-150 | b5-b6 3,7.1; e1 0,40.1; tint 0-33")]
        [InlineData("<div style='height:140px'>top</div><div class='tint stack pad'><ul><li>a1<br>a2</li><li>b1</li></ul></div><p>e1</p>",
            "top 0,7.1; a1-a2 18,115.1; tint 105-150 | b1 18,7.1; e1 0,25.1; tint 0-18")]
        [InlineData("<div style='height:148px'>top</div><div class='tint stack pad'><table><tr><td>a1<br>a2</td><td>b1</td></tr><tr><td>c1</td><td>d1</td></tr></table></div><p>e1</p>",
            "top 0,7.1; a1-a2 3,121.1; b1 97.5,121.1; tint 111-150 | c1 3,7.1; e1 0,25.1; d1 97.5,7.1; tint 0-18")]
        [InlineData("<div style='height:77px'>top</div><div class='tint stack pad'><h3>a1</h3><p>b1<br>b2<br>b3<br>b4<br>b5</p></div><p>e1</p>",
            "top 0,7.1; a1 3,67.9; b1-b3 3,82.9; tint 57.8-150 | b4-b5 3,7.1; e1 0,40.1; tint 0-33")]
        [InlineData("<div style='height:155px'>top</div><div class='tint stack'><table><tr><td>a1<br>a2</td><td>b1</td></tr><tr><td>c1</td><td>d1</td></tr></table></div><p>e1</p>",
            "top 0,7.1; a1-a2 0,123.4; b1 97.5,123.4; tint 116.3-150 | c1 0,7.1; e1 0,22.1; d1 97.5,7.1; tint 0-15")]
        public Task OfAFlexboxOrATable(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The same in documents with more around the box.
        [Theory]
        [InlineData("<p>top</p><section  style='break-before:page'><h3>a1</h3><p >b1<br>b2<br>b3<br>b4</p></section><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6</p><p>d1</p><h3>e1</h3><p>f1<br>f2<br>f3<br>f4</p><dl><dt style='break-after:avoid'>g1</dt><dd>h1<br>h2</dd></dl><p>i1<br>i2<br>i3<br>i4<br>i5<br>i6<br>i7<br>i8</p>",
            "top 0,7.1 | a1 0,7.1; b1-b4 0,22.1; c1-c4 0,82.1 | c5-c6 0,7.1; d1 0,37.1; e1 0,52.1; f1-f4 0,67.1 | g1 0,7.1; h1-h2 30,22.1; i1-i6 0,59.6 | i7-i8 0,7.1")]
        [InlineData("<p>top</p><div class=stack><div><section  style='break-before:page'><h3>a1</h3><p style=\"widows:3;orphans:3\">b1<br>b2<br>b3<br>b4<br>b5</p></section></div><p>c1<br>c2<br>c3</p></div><p>d1<br>d2<br>d3<br>d4<br>d5<br>d6<br>d7<br>d8</p><h3>e1</h3><p>f1<br>f2<br>f3<br>f4</p>",
            "top 0,7.1 | a1 0,7.1; b1-b5 0,22.1; c1-c3 0,97.1 | d1-d8 0,7.1 | e1 0,7.1; f1-f4 0,22.1")]
        public Task InAPageOfText(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

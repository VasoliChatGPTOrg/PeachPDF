using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A box that is not to be divided goes to the next page, and where it is longer than a page it is divided there (css-break-3 section 4.4). Each word is printed once, and in a place of its own. The places were measured in Chromium's print.
    /// </summary>
    public class BoxesKeptWholeOverPagesTests
    {
        // Some of its first paragraph, which has to keep two lines together, stayed on the page before, or under the words after it.
        [Theory]
        [InlineData("<div style='height:160px'>top</div><div class=whole><p>a1<br>a2<br>a3</p><h3>h1</h3><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6<br>c7</p></div>",
            "top 0,7.1 | a1-a3 0,7.1; h1 0,52.1; c1-c5 0,67.1 | c6-c7 0,7.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole><p>a1<br>a2<br>a3</p><div class=whole><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6<br>c7<br>c8<br>c9<br>c10<br>c11<br>c12<br>c13</p></div></div>",
            "top 0,7.1 | a1-a3 0,7.1 | c1-c10 0,7.1 | c11-c13 0,7.1")]
        [InlineData("<div style='height:160px'>top</div><div class='whole tint'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div>",
            "top 0,7.1 | a1-a10 0,7.1; tint 0-150 | a11-a12 0,7.1; tint 0-30")]
        [InlineData("<div style='height:160px'>top</div><div class='whole tint'><p>e1<br>e2<br>e3</p><div class=whole><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div>",
            "top 0,7.1 | e1-e3 0,7.1; tint 0-150 | a1-a10 0,7.1; tint 0-150 | a11-a12 0,7.1; tint 0-30")]
        [InlineData("<div style='height:160px'>top</div><div class='whole tint'><h3>h1</h3><div class=whole><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div>",
            "top 0,7.1 | h1 0,7.1; a1-a9 0,22.1; tint 0-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:160px'>top</div><div class='whole tint'><p>e1<br>e2<br>e3</p><div class=whole><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6</p></div><p>i1<br>i2<br>i3<br>i4<br>i5<br>i6</p></div>",
            "top 0,7.1 | e1-e3 0,7.1; a1-a6 0,52.1; tint 0-150 | i1-i6 0,7.1; tint 0-90")]
        [InlineData("<div style='height:160px'>top</div><div class='whole tint'><div class=whole><p>e1<br>e2<br>e3</p><div class=whole><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div></div>",
            "top 0,7.1 | e1-e3 0,7.1; tint 0-150 | a1-a10 0,7.1; tint 0-150 | a11-a12 0,7.1; tint 0-30")]
        [InlineData("<div style='height:140px'>top</div><table class=whole><tr><td>t1</td></tr><tr><td>t2</td></tr><tr><td>t3</td></tr><tr><td>t4</td></tr><tr><td>t5</td></tr><tr><td>t6</td></tr></table>",
            "top 0,7.1 | t1-t6 0,7.1")]
        public Task ABoxLongerThanAPage_IsDividedFromTheTopOfThePage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The page before held nothing but the empty item or cell.
        [Theory]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=stack><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=stack><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div><div><p>e1<br>e2</p></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; tint 6-150 | a10-a12 0,7.1; e1-e2 0,52.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=row><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=row><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div><div><p>e1<br>e2</p></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; e1-e2 97.5,7.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=grid><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><div style='break-before:page' class=grid><div><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></div><div><p>e1<br>e2</p></div></div>",
            "top 0,7.1 | a1-a9 0,13.1; e1-e2 97.5,7.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><table style='break-before:page'><tr><td><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></td><td>e1</td></tr></table>",
            "top 0,7.1 | a1-a9 0,13.1; e1 117,7.1; tint 6-150 | a10-a12 0,7.1; tint 0-45")]
        [InlineData("<div style='height:120px'>top</div><table style='break-before:page'><tr><td>e1</td><td><div class='whole tint gap'><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12</p></div></td></tr></table>",
            "top 0,7.1 | e1 0,7.1; a1-a9 78,13.1; tint 6-150 | a10-a12 78,7.1; tint 0-45")]
        public Task ABoxLongerThanAPage_BeginsTheOneItIsIn(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Words were lost, printed twice or over each other, where the page was laid out again for a box within or after one that had moved already.
        [Theory]
        [InlineData("<div style='height:157px'>top</div><div class=whole><p>o1<br>o2<br>o3</p><div class=whole><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7</p></div></div>",
            "top 0,7.1 | o1-o3 0,7.1; u1-u7 0,52.1")]
        [InlineData("<div style='height:151px'>top</div><div class=whole><p>o1<br>o2<br>o3</p><div class=whole><h3>k2</h3><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7</p></div></div>",
            "top 0,7.1 | o1-o3 0,7.1 | k2 0,7.1; u1-u7 0,22.1")]
        [InlineData("<div style='height:156px'>top</div><div class=whole><p>o1<br>o2<br>o3</p><div class=whole><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6</p></div><p>w1<br>w2<br>w3</p></div>",
            "top 0,7.1 | o1-o3 0,7.1; u1-u6 0,52.1 | w1-w3 0,7.1")]
        [InlineData("<div style='height:145px'>top</div><div class=whole><p>o1<br>o2<br>o3</p><div class=whole><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7<br>u8<br>u9<br>u10<br>u11</p></div></div>",
            "top 0,7.1 | o1-o3 0,7.1 | u1-u9 0,7.1 | u10-u11 0,7.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole><div class=whole><table><tr><td><p>a1<br>a2<br>a3<br>a4<br>a5</p></td><td>b1<br>b2<br>b3<br>b4<br>b5<br>b6</td></tr></table></div><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6</p></div>",
            "top 0,7.1 | a1-a5 0,7.1; b1-b6 97.5,7.1; c1-c4 0,97.1 | c5-c6 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=whole><div class=whole><div style='float:left;width:60px;height:40px;background:#ccc'></div><p>a1<br>a2<br>a3<br>a4</p><p>b1<br>b2<br>b3<br>b4<br>b5</p></div><p>c1<br>c2<br>c3<br>c4</p></div>",
            "top 0,7.1 | a1-a2 45,7.1; a3-a4 0,37.1; b1-b5 0,67.1 | c1-c4 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><div class=whole><div class=whole><div class=stack><div><p>a1<br>a2<br>a3<br>a4</p></div><p>b1<br>b2<br>b3<br>b4</p></div><div class=cols><h3>c1</h3><p>d1<br>d2<br>d3<br>d4</p></div></div></div><div class=cols><p>e1<br>e2<br>e3<br>e4<br>e5<br>e6<br>e7<br>e8</p></div>",
            "top 0,7.1 | a1-a4 0,7.1; b1-b4 0,67.1 | c1 0,7.1; d3-d4 97.5,7.1; d1-d2 0,22.1; e1-e4 0,52.1; e5-e8 97.5,52.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole><table><tr><td><p>a1<br>a2<br>a3<br>a4</p></td><td>b1<br>b2<br>b3<br>b4<br>b5</td></tr></table><div style='float:left;width:60px;height:40px;background:#ccc'></div><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6</p></div><ul><li><p>d1<br>d2</p></li><li><p>e1</p></li></ul>",
            "top 0,7.1 | a1-a4 0,7.1; b1-b5 97.5,7.1; c1-c2 45,82.1; c3-c4 0,112.1 | c5-c6 0,7.1; d1-d2 15,37.1; e1 15,67.1")]
        [InlineData("<div style='height:100px'>top</div><div class=whole><table class=whole><tr><td><p>a1</p></td><td>b1<br>b2<br>b3<br>b4<br>b5<br>b6</td></tr><tr><td><p>c1</p></td><td>d1<br>d2<br>d3</td></tr></table><table class=whole><tr><td><p>e1<br>e2<br>e3<br>e4<br>e5</p></td><td>f1<br>f2<br>f3<br>f4<br>f5<br>f6</td></tr></table></div>",
            "top 0,7.1 | a1 0,7.1; b1-b6 97.5,7.1; c1 0,97.1; d1-d3 97.5,97.1 | e1-e5 0,7.1; f1-f6 111.4,7.1")]
        [InlineData("<div style='height:100px'>top</div><div class=whole><div class=whole><div style='float:left;width:60px;height:40px;background:#ccc'></div><p>a1<br>a2<br>a3<br>a4</p><ul><li><h3>b1</h3><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6</p></li><li><p>d1<br>d2<br>d3</p></li></ul></div></div><p>e1<br>e2<br>e3<br>e4</p><h3>f1</h3><p>g1<br>g2</p>",
            "top 0,7.1 | a1-a2 45,7.1; a3-a4 0,37.1; b1 15,67.1; c1-c4 15,82.1 | c5-c6 15,7.1; d1-d3 15,37.1; e1-e4 0,82.1 | f1 0,7.1; g1-g2 0,22.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole><table><tr><td><p>a1<br>a2<br>a3</p></td><td>b1<br>b2</td></tr></table><div class=row><p>c1<br>c2<br>c3<br>c4<br>c5</p><p>d1<br>d2<br>d3<br>d4<br>d5</p></div></div><div class=whole><div class=stack><div><p>e1<br>e2<br>e3</p></div><p>f1</p></div><div class=whole><p>g1<br>g2<br>g3<br>g4<br>g5</p></div></div>",
            "top 0,7.1 | a1-a3 0,7.1; b1-b2 97.5,7.1; c1-c5 0,52.1; d1-d5 97.5,52.1 | e1-e3 0,7.1; f1 0,52.1; g1-g5 0,67.1")]
        [InlineData("<div style='height:100px'>top</div><div class=whole><div class=whole><p>a1</p><ul><li><table><tr><td><p>b1<br>b2<br>b3<br>b4<br>b5</p></td><td>c1<br>c2</td></tr><tr><td><p>d1<br>d2<br>d3<br>d4</p></td><td>e1<br>e2</td></tr><tr><td><p>f1<br>f2<br>f3</p></td><td>g1<br>g2<br>g3<br>g4<br>g5<br>g6</td></tr></table></li><li><p>h1<br>h2<br>h3</p></li></ul></div><div class=whole><div class=grid><div><div class=row><p>i1<br>i2</p><p>j1<br>j2<br>j3</p></div></div><div><p>k1</p></div></div><p>l1</p></div></div><table><tr><td><p>m1</p></td><td>n1<br>n2<br>n3<br>n4<br>n5<br>n6</td></tr><tr><td><p>o1<br>o2<br>o3</p></td><td>p1<br>p2<br>p3<br>p4<br>p5<br>p6<br>p7</td></tr></table>",
            "top 0,7.1 | a1 0,7.1; b1-b5 15,22.1; c1-c2 105,22.1; d1-d4 15,97.1; e1-e2 105,97.1 | f1-f3 15,7.1; g1-g6 105,7.1; h1-h3 15,97.1 | i1-i2 0,7.1; j1-j3 48.7,7.1; k1 97.5,7.1; l1 0,52.1; m1 0,67.1; n1-n6 108.3,67.1 | o1-o3 0,7.1; p1-p7 108.3,7.1")]
        [InlineData("<div style='height:120px'>top</div><ul><li><div class=whole><table class=whole><tr><td><p>a1<br>a2<br>a3</p></td><td>b1<br>b2<br>b3<br>b4<br>b5</td></tr></table><div class=stack><div><p>c1<br>c2<br>c3<br>c4<br>c5<br>c6</p></div><p>d1<br>d2<br>d3</p></div></div></li><li><p>e1<br>e2<br>e3</p></li></ul><div class=stack><div><p>f1<br>f2<br>f3<br>f4<br>f5<br>f6</p></div><p>g1<br>g2<br>g3</p></div>",
            "top 0,7.1 | a1-a3 15,7.1; b1-b5 105,7.1; c1-c4 15,82.1 | c5-c6 15,7.1; d1-d3 15,37.1; e1-e3 15,82.1; f1-f2 0,127.1 | f3-f6 0,7.1; g1-g3 0,67.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole><div class=grid><div><div class=grid><div><p>a1<br>a2</p></div><div><p>b1<br>b2<br>b3</p></div></div></div><div><p>c1<br>c2<br>c3<br>c4<br>c5</p></div></div></div><table class=whole><tr><td><p>d1<br>d2<br>d3<br>d4<br>d5</p></td><td>e1<br>e2<br>e3<br>e4<br>e5</td></tr><tr><td><p>f1<br>f2<br>f3<br>f4<br>f5</p></td><td>g1<br>g2<br>g3<br>g4<br>g5<br>g6</td></tr><tr><td><p>h1<br>h2<br>h3<br>h4<br>h5</p></td><td>i1<br>i2<br>i3<br>i4<br>i5<br>i6</td></tr></table>",
            "top 0,7.1 | a1-a2 0,7.1; b1-b3 48.7,7.1; c1-c5 97.5,7.1 | d1-d5 0,7.1; e1-e5 97.5,7.1; f1-f5 0,82.1; g1-g4 97.5,82.1 | g5-g6 97.5,7.1; h1-h5 0,37.1; i1-i6 97.5,37.1")]
        [InlineData("<div style='height:120px'>top</div><div class=whole><div class=whole><table><thead><tr><th>a1</th></tr></thead><tr><td><p>b1</p></td></tr><tr><td><p>c1<br>c2<br>c3</p></td></tr><tr><td><p>d1<br>d2<br>d3<br>d4</p></td></tr></table><div class=cols><h3>e1</h3><p>f1<br>f2<br>f3<br>f4</p></div></div></div><div class=cols><h3>g1</h3><p>h1<br>h2<br>h3<br>h4<br>h5<br>h6<br>h7<br>h8<br>h9</p></div>",
            "top 0,7.1 | a1 93.3,7.9; b1 0,23.6; c1-c3 0,38.6; d1-d4 0,83.6 | e1 0,7.1; f3-f4 97.5,7.1; f1-f2 0,22.1; g1 0,52.1; h5-h9 97.5,52.1; h1-h4 0,67.1")]
        public Task BoxesAroundAndAfterOne_KeepTheirPlaces(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

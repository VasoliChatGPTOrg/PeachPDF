using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A heading goes to the next page with what it is the heading of (css-break-3 section 3.1), and with the boxes that begin with it. The places were measured in Chromium's print.
    /// </summary>
    public class HeadingsAtTheFootOfAPageTests
    {
        // The box it begins would leave an empty strip of its background at the foot of the page.
        [Theory]
        [InlineData("<div style='height:160px'>top</div><div class=tint><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class=tint><span class=label>x1</span><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; x1 60,7.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class='tint pad'><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1 3,10.1; a1-a4 3,25.1; tint 0-81")]
        [InlineData("<div style='height:160px'>top</div><div class='tint stack'><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class='tint stack'><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class='tint stack'><div><span class=label>x1</span><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; x1 60,7.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class=tint><div><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1; tint 0-90")]
        [InlineData("<div style='height:160px'>top</div><div class=tint><h3>h1</h3><table><tr><td>t1</td></tr><tr><td>t2</td></tr><tr><td>t3</td></tr><tr><td>t4</td></tr></table></div>",
            "top 0,7.1; h1 0,127.1; t1 0,142.1; tint 120-150 | t2-t4 0,7.1; tint 0-45")]
        [InlineData("<div style='height:140px'>top</div><h3>h0</h3><div class=tint><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h0-h1 0,7.1; a1-a4 0,37.1; tint 15-90")]
        [InlineData("<div style='height:160px'>top</div><div class='tint row'><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div><div><p>e1<br>e2<br>e3<br>e4</p></div></div>",
            "top 0,7.1 | h1 0,7.1; e1-e4 97.5,7.1; a1-a4 0,22.1; tint 0-75")]
        [InlineData("<div style='height:160px'>top</div><div class='tint grid'><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div><div><p>e1<br>e2<br>e3<br>e4</p></div></div>",
            "top 0,7.1 | h1 0,7.1; e1-e4 97.5,7.1; a1-a4 0,22.1; tint 0-75")]
        public Task AHeading_TakesTheBoxesItBeginsAlong(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // An avoided break after the last child of a box is an avoided break after the box (css-break-3 section 4.1).
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:180px'>top</div><section><header><h3>h1</h3><h3>h2</h3></header></section><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3><p>i1</p></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; i1 0,22.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><ul><li><h3>h1</h3><h3>h2</h3></li></ul><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1-h2 15,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div class=stack><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:160px'>top</div><div class=whole style='break-after:avoid'><p>i1<br>i2</p></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | i1-i2 0,7.1; a1-a4 0,37.1")]
        [InlineData("<div style='height:180px'>top</div><div><span class=label>x1</span><h3>h1</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; x1 60,7.1")]
        [InlineData("<div style='height:180px'>top</div><div class=row><h3>h1</h3><p>d1</p></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; d1 97.5,7.1")]
        [InlineData("<div style='height:180px'>top</div><div class=grid><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; h2 97.5,7.1")]
        [InlineData("<div style='height:180px'>top</div><header><div><div><h3>h1</h3></div></div></header><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:180px'>top</div><div class='tint pad'><h3>h1</h3></div><p>a1<br>a2<br>a3<br>a4</p>",
            "top 0,7.1 | h1 3,10.1; a1-a4 0,28.1; tint 0-21")]
        [InlineData("<div style='height:160px'>top</div><div class=tint><div><h3>h1</h3><h3>h2</h3></div><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1-h2 0,7.1; a1-a4 0,37.1; tint 0-90")]
        public Task AHeadingInABoxOfItsOwn_GoesWithTheTextAfterThatBox(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The same before a table, a list, a flexbox, a grid, a box that is not to be divided and columns.
        [Theory]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><table><tr><td>a1<br>a2<br>a3</td><td>e1<br>e2<br>e3</td></tr><tr><td>a4</td><td>e4</td></tr></table>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><table><tr><td>a1<br>a2<br>a3</td><td>e1<br>e2<br>e3</td></tr><tr><td>a4</td><td>e4</td></tr></table>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><table><thead><tr><th style='font-weight:400'>t1</th></tr></thead><tr><td>a1<br>a2<br>a3</td></tr><tr><td>a4</td></tr></table>",
            "top 0,7.1 | h1 0,7.1; t1 94.4,22.9; a1-a4 0,38.6")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><table><thead><tr><th style='font-weight:400'>t1</th></tr></thead><tr><td>a1<br>a2<br>a3</td></tr><tr><td>a4</td></tr></table>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; t1 94.4,22.9; a1-a4 0,38.6")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><ul><li>a1<br>a2<br>a3</li><li>a4</li></ul>",
            "top 0,7.1 | h1 0,7.1; a1-a4 15,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><ul><li>a1<br>a2<br>a3</li><li>a4</li></ul>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 15,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><div class=row><p>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><div class=row><p>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><div class=grid><p>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><div class=grid><p>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><div class=whole><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><div class=whole><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8</p></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1; a5-a8 97.5,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8</p></div>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1; a5-a8 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><div><h3>h1</h3></div><div><div><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.1 | h1 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:160px'>top</div><div><p>i1</p><h3>h2</h3></div><div><div><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.1; i1 0,127.1 | h2 0,7.1; a1-a4 0,22.1")]
        [InlineData("<div style='height:180px'>top</div><div class=row><h3>h1</h3><p>d1</p></div><table><tr><td>a1<br>a2<br>a3</td><td>e1<br>e2<br>e3</td></tr><tr><td>a4</td><td>e4</td></tr></table>",
            "top 0,7.1 | h1 0,7.1; d1 97.5,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><div class=grid><h3>h1</h3><h3>h2</h3></div><div class=row><p>a1<br>a2<br>a3<br>a4</p><p>e1<br>e2<br>e3<br>e4</p></div>",
            "top 0,7.1 | h1 0,7.1; h2 97.5,7.1; a1-a4 0,22.1; e1-e4 97.5,22.1")]
        [InlineData("<div style='height:180px'>top</div><header><div><div><h3>h1</h3></div></div></header><table><thead><tr><th style='font-weight:400'>t1</th></tr></thead><tr><td>a1<br>a2<br>a3</td></tr><tr><td>a4</td></tr></table>",
            "top 0,7.1 | h1 0,7.1; t1 94.4,22.9; a1-a4 0,38.6")]
        [InlineData("<div style='height:180px'>top</div><div class='tint pad'><h3>h1</h3></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8</p></div>",
            "top 0,7.1 | h1 3,10.1; a1-a4 0,28.1; a5-a8 97.5,28.1; tint 0-21")]
        public Task AHeadingInABoxOfItsOwn_GoesWithTheBoxAfterIt(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A heading that begins a cell, an item or a block in columns goes to the next page or column with its text. The places were measured in Chromium's print.
    /// </summary>
    public class HeadingsAtTheStartOfABoxTests
    {
        // The heading stayed in the row, and its text went on alone.
        [Theory]
        [InlineData("<div style='height:140px'>top</div><table><tr><td>z1<td>z2<tr><td><h3>h1</h3><p>a1<br>a2</p><td>b1</table><p>c1</p>",
            "top 0,7.1; z1 0,112.1; z2 97.5,112.1 | h1 0,7.1; a1-a2 0,22.1; c1 0,52.1; b1 97.5,7.1")]
        public Task InACell(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The heading is an item of its own, in a box.
        [Theory]
        [InlineData("<div style='height:160px'>top</div><div class=stack><div class=tint><h3>h1</h3></div><div>a1<br>a2</div></div><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a2 0,22.1; c1 0,52.1; tint 0-15")]
        [InlineData("<div style='height:130px'>top</div><div class=stack><p>z1</p><div><header><h3>p1</h3></header></div><p>q1<br>q2<br>q3<br>q4</p></div>",
            "top 0,7.1; z1 0,104.6 | p1 0,7.1; q1-q4 0,22.1")]
        [InlineData("<div style='height:130px'>top</div><div class=stack><p>z1</p><div><h3>p1</h3></div><p>q1<br>q2<br>q3<br>q4</p></div>",
            "top 0,7.1; z1 0,104.6 | p1 0,7.1; q1-q4 0,22.1")]
        public Task InAnItem(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The heading ended the column above its text.
        [Theory]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4</p><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div><p>c1<br>c2</p></div>",
            "d1-d4 0,7.1; a3-a4 97.5,7.1; c1-c2 97.5,37.1; h1 0,67.1; a1-a2 0,82.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4</p><ul><li><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></ul><p>c1<br>c2</p></div>",
            "d1-d4 0,7.1; a3-a4 112.5,7.1; c1-c2 97.5,37.1; h1 15,67.1; a1-a2 15,82.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4</p><div><div><h3>h1</h3></div><p>a1<br>a2<br>a3</p></div><p>c1<br>c2</p></div>",
            "d1-d4 0,7.1; h1 97.5,7.1; a1-a3 97.5,22.1; c1-c2 97.5,67.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4<br>d5</p><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div><p>c1<br>c2</p></div>",
            "d1-d5 0,7.1; h1 97.5,7.1; a1-a4 97.5,22.1; c1-c2 97.5,82.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4<br>d5</p><ul><li><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></ul><p>c1<br>c2</p></div>",
            "d1-d5 0,7.1; h1 112.5,7.1; a1-a4 112.5,22.1; c1-c2 97.5,82.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4<br>d5</p><div><div><h3>h1</h3></div><p>a1<br>a2<br>a3</p></div><p>c1<br>c2</p></div>",
            "d1-d5 0,7.1; h1 97.5,7.1; a1-a3 97.5,22.1; c1-c2 97.5,67.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4<br>d5<br>d6</p><div><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div><p>c1<br>c2</p></div>",
            "d1-d6 0,7.1; h1 97.5,7.1; a1-a4 97.5,22.1; c1-c2 97.5,82.1")]
        [InlineData("<div class=cols><p>d1<br>d2<br>d3<br>d4<br>d5<br>d6</p><ul><li><h3>h1</h3><p>a1<br>a2<br>a3<br>a4</p></ul><p>c1<br>c2</p></div>",
            "d1-d6 0,7.1; h1 112.5,7.1; a1-a4 112.5,22.1; c1-c2 97.5,82.1")]
        public Task InABlockInColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

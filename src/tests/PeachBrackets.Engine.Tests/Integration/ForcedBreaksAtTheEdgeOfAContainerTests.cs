using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A page break that the document forces at the edge of a flexbox, a grid, a table or a row is the break before or behind the container (css-break-3 section 3.1, css-flexbox-1 section 10, css-grid-2 section 12). The places were measured in Chromium's print.
    /// </summary>
    public class ForcedBreaksAtTheEdgeOfAContainerTests
    {
        // It ended the item alone, or was not taken.
        [Theory]
        [InlineData("<p>top</p><div class=stack><div><p style='break-before:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; b1 0,22.1; c1 0,37.1")]
        [InlineData("<p>top</p><div class=stack><div>a1</div><div><p style='break-after:page'>b1</p></div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 0,37.1 | c1 0,7.1")]
        [InlineData("<p>top</p><div class=stack><div><p style='break-after:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1 | b1 0,7.1; c1 0,22.1")]
        [InlineData("<p>top</p><div class=stack><div>a1</div><div><div><p style='break-before:page'>b1</p><p>b2</p></div></div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1 | b1-b2 0,7.1; c1 0,37.1")]
        [InlineData("<p>top</p><div class=grid><div><p style='break-before:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><div class=grid><div>a1</div><div><p style='break-after:page'>b1</p></div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        [InlineData("<p>top</p><div class=grid><div><p style='break-after:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        [InlineData("<p>top</p><div class=grid><div>a1</div><div><div><p style='break-before:page'>b1</p><p>b2</p></div></div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; b1-b2 97.5,7.1; c1 0,37.1")]
        [InlineData("<p>top</p><div class=row><div><p style='break-before:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><div class=row><div>a1</div><div><p style='break-after:page'>b1</p></div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        [InlineData("<p>top</p><div class=row><div><p style='break-after:page'>a1</p></div><div>b1</div></div><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        [InlineData("<p>top</p><div class=row><div>a1</div><div><div><p style='break-before:page'>b1</p><p>b2</p></div></div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; b1-b2 97.5,7.1; c1 0,37.1")]
        public Task InAnItem_ItIsTheBreakOfTheContainer(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A break in the first or last row of a table is that of the table.
        [Theory]
        [InlineData("<p>top</p><table><tr><td><p style='break-before:page'>a1</p><td>b1</table><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><table><tr><td>a1<td><p style='break-before:page'>b1</p></table><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><table><tr><td>z1<td>z2<tr><td>a1<td><p style='break-before:page'>b1</p></table><p>c1</p>",
            "top 0,7.1; z1 0,22.1; z2 97.5,22.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><table><tr><td><p style='break-before:page'>a1</p><td><p>b1</p><p>b2</p></table><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; b1-b2 97.5,7.1; c1 0,37.1")]
        [InlineData("<p>top</p><table><tr style='break-before:page'><td>a1<td>b1</table><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><table><tbody style='break-before:page'><tr><td>a1<td>b1</table><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><table><caption>h1</caption><tr style='break-before:page'><td>a1<td>b1</table><p>c1</p>",
            "top 0,7.1; h1 93.3,22.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1")]
        [InlineData("<p>top</p><div><div class=tint><table><tr style='break-before:page'><td>a1<td>b1</table></div></div><p>c1</p>",
            "top 0,7.1 | a1 0,7.1; c1 0,22.1; b1 97.5,7.1; tint 0-15")]
        [InlineData("<p>top</p><table><tr><td>a1<td>b1<tr style='break-after:page'><td>d1<td>e1</table><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1; d1 0,37.1; e1 97.5,37.1 | c1 0,7.1")]
        [InlineData("<p>top</p><table><tr><td>a1<td><p style='break-after:page'>b1</p></table><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        [InlineData("<p>top</p><table><tbody style='break-after:page'><tr><td>a1<td>b1</table><p>c1</p>",
            "top 0,7.1; a1 0,22.1; b1 97.5,22.1 | c1 0,7.1")]
        public Task InACell_ItIsTheBreakOfTheRow(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The row of the outer table ends the page with its content, and goes on with it.
        [Theory]
        [InlineData("<p>top</p><table><tr><td>z1</td><td>z2</td></tr><tr><td></td><td><table><tr><td>h1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></table></td></tr></table><p>c1</p>",
            "top 0,7.1; z1 0,22.1; z2 62.8,22.1; h1 62.8,37.1 | c1 0,37.1; a1-a2 62.8,7.1; b1-b2 128.9,7.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tr><td>z1</td><td>z2</td></tr><tr><td></td><td><table><tr><td>h1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></table></td></tr></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 62.8,37.1; h1 62.8,52.1 | c1 0,37.1; a1-a2 62.8,7.1; b1-b2 128.9,7.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><tr><td>h1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></table></td></tr></tbody><tfoot><tr><td>g1</td></tr></tfoot></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 65,37.1; x1 0,52.1; h1 65,52.1; g1 0,142.1 | g1 0,37.1; c1 0,52.1; a1-a2 65,7.1; b1-b2 130,7.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tr><td>z1</td><td>z2</td></tr><tr><td></td><td><table><tbody><tr><td>h1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></tbody><tfoot><tr><td>f1</td></tr></tfoot></table></td></tr></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 62.8,37.1; h1 62.8,52.1; f1 62.8,67.1 | a1-a2 62.8,7.1; b1-b2 128.9,7.1; f1 62.8,37.1; c1 0,52.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><tbody><tr><td>h1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></tbody><tfoot><tr><td>f1</td></tr></tfoot></table></td></tr></tbody><tfoot><tr><td>g1</td></tr></tfoot></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 65,37.1; x1 0,52.1; h1 65,52.1; f1 65,67.1; g1 0,142.1 | a1-a2 65,7.1; b1-b2 130,7.1; f1 65,37.1; g1 0,52.1; c1 0,67.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tr><td>z1</td><td>z2</td></tr><tr><td></td><td><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>d1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></tbody></table></td></tr></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 62.8,37.1; h1 62.8,52.1; d1 62.8,67.1 | h1 62.8,7.1; c1 0,52.1; a1-a2 62.8,22.1; b1-b2 128.9,22.1")]
        [InlineData("<p>top</p><div class=stack><p>z3</p><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>d1</td></tr><tr style='break-before:page'><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr></tbody></table></td></tr></tbody><tfoot><tr><td>g1</td></tr></tfoot></table></div><p>c1</p>",
            "top 0,7.1; z3 0,22.1; z1 0,37.1; z2 65,37.1; x1 0,52.1; h1 65,52.1; d1 65,67.1; g1 0,142.1 | h1 65,7.1; g1 0,52.1; c1 0,67.1; a1-a2 65,22.1; b1-b2 130,22.1")]
        [InlineData("<div style='height:20px'>top</div><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr><tr style='break-before:page'><td>a3</td><td>b3</td></tr></tbody></table></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,22.1; z2 62.8,22.1; x1 0,37.1; h1 62.8,37.1; a1-a2 62.8,52.1; b1-b2 128.9,52.1 | h1 62.8,7.1; a3 62.8,22.1; y1 0,37.1; c1 0,52.1; y2 62.8,37.1; b3 128.9,22.1")]
        [InlineData("<div style='height:60px'>top</div><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr><tr style='break-before:page'><td>a3</td><td>b3</td></tr></tbody></table></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,52.1; z2 62.8,52.1; x1 0,67.1; h1 62.8,67.1; a1-a2 62.8,82.1; b1-b2 128.9,82.1 | h1 62.8,7.1; a3 62.8,22.1; y1 0,37.1; c1 0,52.1; y2 62.8,37.1; b3 128.9,22.1")]
        [InlineData("<div style='height:100px'>top</div><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr><tr style='break-before:page'><td>a3</td><td>b3</td></tr></tbody></table></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,82.1; z2 62.8,82.1; x1 0,97.1; h1 62.8,97.1; a1-a2 62.8,112.1; b1-b2 128.9,112.1 | h1 62.8,7.1; a3 62.8,22.1; y1 0,37.1; c1 0,52.1; y2 62.8,37.1; b3 128.9,22.1")]
        [InlineData("<div style='height:20px'>top</div><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><div style='height:50px'>k1</div><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr><tr style='break-before:page'><td>a3</td><td>b3</td></tr></tbody></table></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,22.1; z2 62.8,22.1; x1 0,37.1; k1 62.8,37.1; h1 62.8,74.6; a1-a2 62.8,89.6; b1-b2 128.9,89.6 | h1 62.8,7.1; a3 62.8,22.1; y1 0,37.1; c1 0,52.1; y2 62.8,37.1; b3 128.9,22.1")]
        [InlineData("<div style='height:60px'>top</div><table><tbody><tr><td>z1</td><td>z2</td></tr><tr><td>x1</td><td><div style='height:50px'>k1</div><table><thead><tr><td>h1</td></tr></thead><tbody><tr><td>a1</td><td>b1</td></tr><tr><td>a2</td><td>b2</td></tr><tr style='break-before:page'><td>a3</td><td>b3</td></tr></tbody></table></td></tr><tr><td>y1</td><td>y2</td></tr></tbody></table><p>c1</p>",
            "top 0,7.1; z1 0,52.1; z2 62.8,52.1; x1 0,67.1; k1 62.8,67.1; h1 62.8,104.6; a1-a2 62.8,119.6; b1-b2 128.9,119.6 | h1 62.8,7.1; a3 62.8,22.1; y1 0,37.1; c1 0,52.1; y2 62.8,37.1; b3 128.9,22.1")]
        public Task InATableInACell_TheRowsGoOn(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

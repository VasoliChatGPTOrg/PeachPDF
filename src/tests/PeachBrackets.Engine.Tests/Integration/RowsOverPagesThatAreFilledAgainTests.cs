using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>Rows that go on over the page, when the page after it is filled again or the table is moved.</summary>
    public class RowsOverPagesThatAreFilledAgainTests
    {
        // The pass before says where the caption is drawn, and only the page with the footnote is filled again: the caption was printed over the repeated header.
        [Fact]
        public Task ForAFootnote_TheRestStaysBelowTheRepeatedHeader() => WordsOnPages.AssertAsync(
            "<div style='height:55px'>top</div><table><thead><tr><td>t1</td></tr></thead><tbody><tr><td><table><caption style='caption-side:bottom'>g1</caption><tbody><tr><td>a1</td></tr><tr><td>a2</td></tr><tr><td>a3</td></tr><tr><td>a4</td></tr></tbody><tfoot><tr><td>f1</td></tr></tfoot></table><hr></td></tr><tr><td>y1<span style='float:footnote'>n1</span></td></tr></tbody><tfoot><tr><td>e1</td></tr></tfoot></table><p>c1</p>",
            "top 0,7.5; t1 0,48.8; a1-a4 0,63.8; f1 0,123.8; e1 0,142.5 | t1 0,7.5; g1 93.3,22.5; y1 0,46.5; 1 7.9,46.5; e1 0,61.5; c1 0,76.5");

        // A table that is higher than a page and asks not to be divided begins the next page with its heading and the box around them, once (css-break-3 section 4.4).
        [Fact]
        public Task ForAHeadingInABoxOfItsOwn_TheTableIsMovedOnce() => WordsOnPages.AssertAsync(
            "<p>top</p><div class='tint pad'><h3>h1</h3><table class=whole style='border-collapse:separate'><thead><tr><td>t1</td></tr></thead><tbody><tr><td>a1<br>a2<br>a3</td></tr><tr><td>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7<br>b8<br>b9<br>b10<br>b11<br>b12</td></tr></tbody><tfoot><tr><td>f1</td></tr></tfoot></table></div><p>c1</p>",
            "top 0,7.5 | h1 3,10.5; t1 4.5,27; a1-a3 4.5,43.5; b1-b3 4.5,90; f1 4.5,142.5; tint 0-150 | t1 4.5,7.5; b4-b10 4.5,24; f1 4.5,142.5; tint 0-150 | t1 4.5,7.5; b11-b12 4.5,24; f1 4.5,55.5; c1 0,75; tint 0-67.5");
    }
}

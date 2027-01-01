using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A float at the end of the text that comes before a heading that spans the columns. The places were measured in Chromium's print.
    /// </summary>
    public class FloatsAtTheEndOfColumnsTests
    {
        // The height of the columns did not include a picture with no text beside it, and the heading stood next to it.
        [Theory]
        [InlineData("<div class=cols><p>p1</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1 0,7.1; s1 0,22.1; e1 0,37.1")]
        [InlineData("<div class=cols><p>p1</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1 0,7.1; s1 0,22.1; r1 0,37.1; e1 0,52.1; r2 97.5,37.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; e1 0,52.1; p3 97.5,7.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1-p2 0,7.1; p3 97.5,7.1; s1 0,37.1; r1 0,52.1; e1 0,67.1; r2 97.5,52.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; s1 0,104.6; e1 0,119.6")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><svg style='float:left' width=40 height=20></svg><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; s1 0,104.6; r1 0,119.6; e1 0,134.6; r2 97.5,119.6")]
        [InlineData("<div class=cols><p>p1</p><svg style='float:left' width=40 height=30></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1 0,7.1; s1 0,29.6; e1 0,44.6")]
        [InlineData("<div class=cols><p>p1</p><svg style='float:left' width=40 height=30></svg><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1 0,7.1; s1 0,29.6; r1 0,44.6; e1 0,59.6; r2 97.5,44.6")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><svg style='float:left' width=40 height=30></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; s1 0,112.1; e1 0,127.1")]
        [InlineData("<div class=cols><p>p1</p><svg style='float:left' width=40 height=40></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1 0,7.1; s1 0,37.1; e1 0,52.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><svg style='float:left' width=40 height=40></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; e1 0,52.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><svg style='float:left' width=40 height=40></svg><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; r1 0,52.1; e1 0,67.1; r2 97.5,52.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><p>p4</p><svg style='float:left' width=40 height=40></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p3 0,7.1; s1 0,52.1; e1 0,67.1; p4 97.5,7.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><svg style='float:left' width=40 height=40></svg><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; s1 0,119.6; e1 0,134.6")]
        public Task TheHeading_IsBelowThePicture(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The same with a box of a stated height.
        [Theory]
        [InlineData("<div class=cols><p>p1</p><div style='float:left;width:40px;height:20px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "p1 0,7.1; s1 0,22.1; e1 0,37.1; tint 0-15")]
        [InlineData("<div class=cols><p>p1</p><div style='float:left;width:40px;height:20px' class=tint></div><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1 0,7.1; s1 0,22.1; r1 0,37.1; e1 0,52.1; r2 97.5,37.1; tint 0-15")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><div style='float:left;width:40px;height:20px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; e1 0,52.1; p3 97.5,7.1; tint 15-30")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><div style='float:left;width:40px;height:20px' class=tint></div><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1-p2 0,7.1; p3 97.5,7.1; s1 0,37.1; r1 0,52.1; e1 0,67.1; r2 97.5,52.1; tint 15-30")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><div style='float:left;width:40px;height:20px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; s1 0,104.6; e1 0,119.6; tint 82.5-97.5")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><p>p2</p><div style='float:left;width:40px;height:30px' class=tint></div><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "top 0,7.1; p1-p2 0,89.6; tint 112.5-135 | s1 0,7.1; r1 0,22.1; e1 0,37.1; r2 97.5,22.1")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><div style='float:left;width:40px;height:40px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; e1 0,52.1; tint 0-30")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><div style='float:left;width:40px;height:40px' class=tint></div><h3 class=span>s1</h3><p>r1</p><p>r2</p></div><p>e1</p>",
            "p1-p2 0,7.1; s1 0,37.1; r1 0,52.1; e1 0,67.1; r2 97.5,52.1; tint 0-30")]
        [InlineData("<div class=cols><p>p1</p><p>p2</p><p>p3</p><p>p4</p><div style='float:left;width:40px;height:40px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "p1-p3 0,7.1; s1 0,52.1; e1 0,67.1; p4 97.5,7.1; tint 15-45")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1</p><p>p2</p><div style='float:left;width:40px;height:40px' class=tint></div><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; p1-p2 0,89.6; s1 0,119.6; e1 0,134.6; tint 82.5-112.5")]
        public Task TheHeading_IsBelowTheBox(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

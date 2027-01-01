using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Headings that span the columns, with a box beside them that has no part in the flow of the columns (css-multicol-1 section 6). The places were measured in Chromium's print.
    /// </summary>
    public class BoxesBesideSpanningHeadingsTests
    {
        // The print stopped with an error when one stood before, between or behind the headings.
        [Theory]
        [InlineData("<div class=cols><div style='display:none'>h1</div><h3 class=span>s1</h3></div><p>e1</p>",
            "s1 0,7.1; e1 0,22.1")]
        [InlineData("<div class=cols><div style='display:none'>h1</div><h3 class=span>s1</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1 0,7.1; p1 0,22.1; q1 0,37.1; e1 0,52.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div style='display:none'>h1</div></div><p>e1</p>",
            "s1 0,7.1; e1 0,22.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div style='display:none'>h1</div><h3 class=span>s2</h3></div><p>e1</p>",
            "s1-s2 0,7.1; e1 0,37.1")]
        [InlineData("<div class=cols><div style='display:none'>h1</div><h3 class=span>s1</h3><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1-s2 0,7.1; p1 0,37.1; q1 0,52.1; e1 0,67.1")]
        [InlineData("<div class=cols><p>p1<br>q1</p><div style='display:none'>h1</div><h3 class=span>s1</h3><div style='display:none'>h2</div><p>p2<br>q2</p><h3 class=span>s2</h3><div style='display:none'>h3</div></div><p>e1</p>",
            "p1 0,7.1; q1 0,22.1; s1 0,37.1; p2 0,52.1; q2 0,67.1; s2 0,82.1; e1 0,97.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div style='display:none'>h1</div><div style='display:none'>h2</div><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1-s2 0,7.1; p1 0,37.1; q1 0,52.1; e1 0,67.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><div style='display:none'>h1</div><h3 class=span>s1</h3></div><p>e1</p>",
            "top 0,7.1; s1 0,89.6; e1 0,104.6")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1<br>q1</p><h3 class=span>s1</h3><div style='display:none'>h1</div></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; q1 0,104.6; s1 0,119.6; e1 0,134.6")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><script></script><p>p1<br>q1</p><h3 class=span>s2</h3></div><p>e1</p>",
            "s1 0,7.1; p1 0,22.1; q1 0,37.1; s2 0,52.1; e1 0,67.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><script></script><script></script><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1-s2 0,7.1; p1 0,37.1; q1 0,52.1; e1 0,67.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><script></script><h3 class=span>s1</h3><p>p1<br>q1</p></div><p>e1</p>",
            "top 0,7.1; s1 0,89.6; p1 0,104.6; q1 0,119.6; e1 0,134.6")]
        public Task AHiddenElement_IsNoRowOfColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // It is beside the columns, and counts neither as what comes before a heading nor as what follows it.
        [Theory]
        [InlineData("<div class=cols><div class=label>a1</div><h3 class=span>s1</h3></div><p>e1</p>",
            "s1 0,7.1; e1 0,22.1; a1 60,7.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div class=label>a1</div></div><p>e1</p>",
            "s1 0,7.1; e1 0,22.1; a1 60,22.1")]
        [InlineData("<div class=cols><div class=label>a1</div><h3 class=span>s1</h3><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1-s2 0,7.1; p1 0,37.1; q1 0,52.1; e1 0,67.1; a1 60,7.1")]
        [InlineData("<div class=cols><p>p1<br>q1</p><div class=label>a1</div><h3 class=span>s1</h3><div class=label>a2</div><p>p2<br>q2</p><h3 class=span>s2</h3><div class=label>a3</div></div><p>e1</p>",
            "p1 0,7.1; q1 0,22.1; s1 0,37.1; a1-a2 60,37.1; p2 0,52.1; q2 0,67.1; s2 0,82.1; e1 0,97.1; a3 60,97.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div class=label>a1</div><div class=label>a2</div><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1-s2 0,7.1; p1 0,37.1; q1 0,52.1; e1 0,67.1; a2 60,22.1; a1 60,22.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><div class=label>a1</div><h3 class=span>s1</h3><p>p1<br>q1</p></div><p>e1</p>",
            "top 0,7.1; s1 0,89.6; p1 0,104.6; q1 0,119.6; e1 0,134.6; a1 60,89.6")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1<br>q1</p><h3 class=span>s1</h3><div class=label>a1</div></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; q1 0,104.6; s1 0,119.6; e1 0,134.6; a1 60,134.6")]
        public Task AnAbsolutelyPlacedBox_IsNoRowOfColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // It was lost, or stopped the print.
        [Theory]
        [InlineData("<div class=cols><div style='float:left;width:40px'>f1</div><h3 class=span>s1</h3></div><p>e1</p>",
            "f1 0,7.1; s1 0,22.1; e1 0,37.1")]
        [InlineData("<div class=cols><div style='float:left;width:40px'>f1</div><h3 class=span>s1</h3><p>p1<br>q1</p></div><p>e1</p>",
            "f1 0,7.1; s1 0,22.1; p1 0,37.1; q1 0,52.1; e1 0,67.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div style='float:left;width:40px'>f1</div><p>p1<br>q1</p><h3 class=span>s2</h3></div><p>e1</p>",
            "s1 0,7.1; f1 0,22.1; q1 0,37.1; s2 0,52.1; e1 0,67.1; p1 30,22.1")]
        [InlineData("<div class=cols><div style='float:left;width:40px'>f1</div><h3 class=span>s1</h3><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "f1 0,7.1; s1-s2 0,22.1; p1 0,52.1; q1 0,67.1; e1 0,82.1")]
        [InlineData("<div class=cols><h3 class=span>s1</h3><div style='float:left;width:40px'>f1</div><div style='float:left;width:40px'>f2</div><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "s1 0,7.1; f1 0,22.1; s2 0,37.1; p1 0,52.1; q1 0,67.1; e1 0,82.1; f2 30,22.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><div style='float:left;width:40px'>f1</div><h3 class=span>s1</h3><p>p1<br>q1</p></div><p>e1</p>",
            "top 0,7.1; f1 0,89.6; s1 0,104.6; p1 0,119.6; q1 0,134.6 | e1 0,7.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><p>p1<br>q1</p><h3 class=span>s1</h3><div style='float:left;width:40px'>f1</div></div><p>e1</p>",
            "top 0,7.1; p1 0,89.6; q1 0,104.6; s1 0,119.6; f1 0,134.6 | e1 0,7.1")]
        [InlineData("<div style='height:110px'>top</div><div class=cols><h3 class=span>s1</h3><div style='float:left;width:40px'>f1</div><div style='float:left;width:40px'>f2</div><h3 class=span>s2</h3><p>p1<br>q1</p></div><p>e1</p>",
            "top 0,7.1 | s1 0,7.1; f1 0,22.1; s2 0,37.1; p1 0,52.1; q1 0,67.1; e1 0,82.1; f2 30,22.1")]
        public Task AFloatWithNothingBesideIt_IsARowOfColumnsOfItsOwn(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

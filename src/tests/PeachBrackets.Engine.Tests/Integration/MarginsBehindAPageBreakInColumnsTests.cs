using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A page break the document forces before a box in columns: the margin of the box stays at the top of the new page (css-break-3 section 5.2). The places were measured in Chromium's print.
    /// </summary>
    public class MarginsBehindAPageBreakInColumnsTests
    {
        // The first line stood at the top edge of the page.
        [Theory]
        [InlineData("<div class=cols><div class=span><p>t1</p></div><div class=span style='break-before:page'><p style='margin-top:20px'>c1</p><p>c2</p></div><p>d1</p></div><p>e1</p>",
            "t1 0,7.1 | c1-c2 0,22.1; d1 0,52.1; e1 0,67.1")]
        [InlineData("<div style='height:60px'>top</div><div class=cols><div class=span><p>t1</p></div><div class=span style='break-before:page'><p style='margin-top:20px'>c1</p><p>c2</p></div><p>d1</p></div><p>e1</p>",
            "top 0,7.1; t1 0,52.1 | c1-c2 0,22.1; d1 0,52.1; e1 0,67.1")]
        public Task BeforeABoxThatSpansTheColumns_TheMarginIsKept(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The columns begin the page below the same margin.
        [Theory]
        [InlineData("<div class=cols><div class=><p>t1</p></div><div class=span style='break-before:page'><p style='margin-top:20px'>c1</p><p>c2</p></div><p>d1</p></div><p>e1</p>",
            "t1 0,7.1 | c1-c2 0,22.1; d1 0,52.1; e1 0,67.1")]
        [InlineData("<div style='height:60px'>top</div><div class=cols><div class=><p>t1</p></div><div class=span style='break-before:page'><p style='margin-top:20px'>c1</p><p>c2</p></div><p>d1</p></div><p>e1</p>",
            "top 0,7.1; t1 0,52.1 | c1-c2 0,22.1; d1 0,52.1; e1 0,67.1")]
        public Task BehindABoxThatSpansTheColumns_TheMarginIsKept(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The margins of blocks with nothing in them at the end of another block, at the top of a page and below floats. The expected places are those of Chromium.
    /// </summary>
    public class MarginsOfEmptyBlocksTests
    {
        // All the margins of an empty last child and the one of the child before it adjoin the bottom margin of the parent (CSS 2.1 section 8.3.1), and the parent ends above them (section 10.6.3).
        [Theory]
        [InlineData("<div>a1<div style='margin:16px 0'></div></div><p>b1</p>", "a1 0,7.1; b1 0,34.1")]
        [InlineData("<div>a1<div style='margin:16px 0'></div><div style='margin:8px 0'></div></div><p>b1</p>", "a1 0,7.1; b1 0,34.1")]
        [InlineData("<div><div style='margin-bottom:24px'>a1</div><div style='margin:16px 0'></div></div><p>b1</p>", "a1 0,7.1; b1 0,40.1")]
        [InlineData("<div style='border-bottom:1px solid'>a1<div style='margin:16px 0'></div></div><p>b1</p>", "a1 0,7.1; b1 0,34.9")]
        [InlineData("<div class='tint'>a1<div style='margin:16px 0'></div></div><p>b1</p>", "a1 0,7.1; tint 0-15; b1 0,34.1")]
        public Task MarginsOfAnEmptyLastChildAreCollapsed(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // After a forced break the top margin is kept (css-break-3 section 5.2), and the bottom one of an empty block adjoins it.
        [Theory]
        [InlineData("<p>a1</p><div style='break-before:page;margin:16px 0'></div><p>b1</p>", "a1 0,7.1 | b1 0,19.1")]
        [InlineData("<p>a1</p><div style='break-before:page;margin:16px 0'></div><p style='margin-top:30px'>b1</p>", "a1 0,7.1 | b1 0,29.6")]
        [InlineData("<p>a1</p><div style='break-before:page;margin:4px 0 16px'></div><p>b1</p>", "a1 0,7.1 | b1 0,19.1")]
        public Task MarginsOfAnEmptyBlockThatBeginsAPageAreCollapsed(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The margins of an empty block with clearance adjoin those after it, but not the bottom margin of the parent (CSS 2.1 section 8.3.1).
        [Theory]
        [InlineData("<div style='float:left;width:60px;height:60px'></div><p>a1</p><div style='clear:both;margin:16px 0'></div><p>b1</p>", "a1 45,7.1; b1 0,52.1")]
        [InlineData("<div style='float:left;width:60px;height:60px'></div><div style='margin-bottom:20px'>a1<div style='clear:both;margin:4px 0 16px'></div></div><p>b1</p>", "a1 45,7.1; b1 0,76.1")]
        [InlineData("<div style='float:left;width:60px;height:60px'></div><div style='border:1px solid'>a1<div style='clear:both;margin:16px 0'></div></div><p>b1</p>", "a1 45,7.9; b1 0,52.9")]
        public Task MarginsOfAnEmptyBlockWithClearanceAreCollapsed(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

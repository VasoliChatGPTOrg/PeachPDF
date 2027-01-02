using PeachBrackets.Html.Dom;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The baseline of an inline-block and of a flex item whose content is not plain lines: a table, a scrolling block, a flex container, a picture. The mark is an
    /// empty inline-block, which stands on the baseline by its bottom edge. The expected edges are the ones Chromium aligns to.
    /// </summary>
    public class BaselinesThroughBlocksTests
    {
        private const string Mark = "<span id='n' style='display:inline-block;width:5px;height:5px'></span>";

        private static async Task<(CssBox Mark, CssBox Box, CssBox Child)> LayOutAsync(string body)
        {
            var (root, _) = await LayoutAsync(Wrap(body));
            return (FindById(root, "n")!, FindById(root, "b")!, FindById(root, "c")!);
        }

        [Fact]
        public async Task AnInlineBlockAroundATableStandsOnItsBottomEdge()
        {
            var (mark, box, _) = await LayOutAsync(
                $"<div>{Mark}<span id='b' style='display:inline-block;padding-bottom:5px'><table id='c'><tr><td>cell</td></tr></table></span></div>");

            Assert.Equal(box.ActualBottom, mark.ActualBottom, 1);
        }

        [Fact]
        public async Task TheLineBeforeATableIsTheLastOneOfAnInlineBlock()
        {
            var (mark, _, before) = await LayOutAsync(
                $"<div>{Mark}<span id='b' style='display:inline-block'><div><span id='c' style='display:inline-block;width:5px;height:5px'></span></div>"
                + "<table><tr><td>cell</td></tr></table></span></div>");

            Assert.Equal(before.ActualBottom, mark.ActualBottom, 1);
        }

        [Theory]
        [InlineData("hidden")]
        [InlineData("auto")]
        public async Task AScrollingBlockGivesAnInlineBlockItsBottomMarginEdge(string overflow)
        {
            var (mark, _, child) = await LayOutAsync(
                $"<div>{Mark}<span id='b' style='display:inline-block;padding-bottom:5px'><div id='c' style='overflow:{overflow};padding:4px;margin-bottom:6px'>text</div></span></div>");

            Assert.Equal(child.ActualBottom + 6 * 0.75, mark.ActualBottom, 1);
        }

        [Fact]
        public async Task AFlexContainerGivesAnInlineBlockTheBaselineOfItsFirstItem()
        {
            var (mark, _, first) = await LayOutAsync(
                $"<div>{Mark}<span id='b' style='display:inline-block'><div style='display:flex;flex-direction:column'>"
                + "<div><span id='c' style='display:inline-block;width:5px;height:5px'></span></div><div>two</div></div></span></div>");

            Assert.Equal(first.ActualBottom, mark.ActualBottom, 1);
        }

        // The cell is centred, so the row's baseline is the bottom content edge of it (CSS 2.1 section 17.5.3).
        [Fact]
        public async Task AFlexItemWithATableIsAlignedByTheTablesFirstRow()
        {
            var (mark, _, content) = await LayOutAsync(
                $"<div style='display:flex;align-items:baseline'><div>{Mark}</div><div id='b'><table><tr><td style='padding:0'><div id='c'>cell<br>two</div></td></tr></table></div></div>");

            Assert.Equal(content.ActualBottom, mark.ActualBottom, 1);
        }

        // A picture on a block of its own is no line, so the item is aligned by the bottom of its border box (css-flexbox-1 section 8.5), its padding included.
        [Fact]
        public async Task AFlexItemWithABlockPictureIsAlignedByItsOwnBottomEdge()
        {
            var (mark, item, _) = await LayOutAsync(
                $"<div style='display:flex;align-items:baseline'><div>{Mark}</div><div id='b' style='padding-bottom:4px'>"
                + "<img id='c' alt='' style='display:block;width:50px;height:10px' src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'></div></div>");

            Assert.Equal(item.ActualBottom, mark.ActualBottom, 1);
        }
    }
}

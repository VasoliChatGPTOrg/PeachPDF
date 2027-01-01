using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The items of an <c>inline-flex</c> or <c>inline-grid</c> container hold text and blocks side by side as any block does, and the container is on the baseline of its first item
    /// (css-flexbox-1 section 8.5, css-grid-2 section 11.6). The places were measured in Chromium. Protects the text beside a block in such an item, which was not printed, and containers
    /// that stood on the line by another item or by their bottom edge.
    /// </summary>
    public class ContentOfInlineFlexAndGridTests
    {
        private static async Task<CssBox> LayOut(string body) =>
            (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 400, pageHeight: 600, margin: 30)).Root;

        private static CssRect Word(CssBox root, string text) => LayoutHarness.Descendants(root).SelectMany(box => box.Words).Single(word => word.Text == text);

        [Theory]
        [InlineData("inline-flex")]
        [InlineData("inline-grid")]
        [InlineData("inline-block")]
        public async Task TextBesideABlockInAnItemIsLaidOut(string display)
        {
            var root = await LayOut($"<div>x <span style='display:{display}'><span style='display:block'>ab<div>BL</div>cd</span></span> y</div>");
            CssRect before = Word(root, "ab"), block = Word(root, "BL"), after = Word(root, "cd");

            Assert.True(before.Width > 0 && after.Width > 0);
            Assert.True(before.Top < block.Top && block.Top < after.Top);
            Assert.Equal(before.Left, after.Left, 1);
            Assert.True(Word(root, "y").Left > block.Right);
        }

        [Theory]
        [InlineData("inline-flex", "", "", "one")]
        [InlineData("inline-flex", "", "order:-1", "two")]
        [InlineData("inline-flex", "", "align-self:baseline", "two")]
        [InlineData("inline-flex;flex-direction:column", "", "", "one")]
        [InlineData("inline-flex;flex-direction:column", "order:1", "", "two")]
        [InlineData("inline-grid;grid-template-columns:auto auto", "", "", "one")]
        [InlineData("inline-grid;grid-template-columns:auto auto", "", "align-self:baseline", "two")]
        [InlineData("inline-grid;grid-template-columns:auto auto", "grid-column:2", "grid-column:1;grid-row:1", "two")]
        public async Task TheContainerIsOnTheBaselineOfItsFirstItem(string display, string first, string second, string word)
        {
            var root = await LayOut($"<div>x <span style='display:{display}'><span style='{first}'>one</span><span style='padding-top:20pt;{second}'>two</span></span></div>");

            Assert.Equal(Word(root, "x").Top, Word(root, word).Top, 1);
        }

        // An item without text has its baseline at its bottom edge.
        [Theory]
        [InlineData("inline-flex")]
        [InlineData("inline-grid;grid-template-columns:auto auto")]
        public async Task AnItemWithoutTextStandsOnTheLine(string display)
        {
            var root = await LayOut($"<div>x<span style='display:{display}'><span id='i' style='width:10pt;height:20pt'></span><span>two</span></span></div>");
            var x = Word(root, "x");

            Assert.Equal(x.Top + x.OwnerBox.ActualFont.Ascent, LayoutHarness.FindById(root, "i")!.ActualBottom, 1);
        }
    }
}

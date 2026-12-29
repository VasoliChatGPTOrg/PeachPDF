using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What stands on one line of a vertical box shares a baseline (CSS Writing Modes 4 section 4.2): the central one, or the alphabetic one where all text lies on
    /// its side. Every word used to be put against the block-start edge of the line, so smaller text in a column hung on its right side and the
    /// <c>line-height</c> was all on the left.
    /// </summary>
    public class VerticalLineBaselineTests
    {
        private static CssRect Word(CssBox root, string text) =>
            LayoutHarness.Descendants(root).SelectMany(b => b.Words).First(w => w.Text?.Trim() == text);

        private static double CenterOf(CssRect word) => word.Left + word.Width / 2;

        private static async Task<CssBox> LayoutAsync(string style, string body = "big<span style='font-size: 8pt'>small</span>") =>
            (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>body {{ margin: 0 }} #c {{ {style}; font-size: 16pt; line-height: 30pt; height: 300pt; width: 100pt }}</style><div id='c'>{body}</div>"))).Root;

        [Theory]
        [InlineData("writing-mode: vertical-rl")]
        [InlineData("writing-mode: vertical-lr")]
        [InlineData("writing-mode: vertical-rl; text-orientation: upright")]
        public async Task TextOfTwoSizes_HasOneCenterLine_InTheMiddleOfItsLine(string style)
        {
            var root = await LayoutAsync(style);
            var c = LayoutHarness.FindById(root, "c")!;
            var middle = style.Contains("vertical-rl") ? c.ClientRight - 15 : c.ClientLeft + 15;

            Assert.Equal(middle, CenterOf(Word(root, "big")), 0.01);
            Assert.Equal(middle, CenterOf(Word(root, "small")), 0.01);
        }

        // On its side the text has its feet on one line, as it has in a horizontal box: to the left, or to the right in sideways-lr.
        [Theory]
        [InlineData("writing-mode: vertical-rl; text-orientation: sideways", false)]
        [InlineData("writing-mode: vertical-lr; text-orientation: sideways", false)]
        [InlineData("writing-mode: sideways-rl", false)]
        [InlineData("writing-mode: sideways-lr", true)]
        public async Task TextOnItsSide_StandsOnItsAlphabeticBaseline(string style, bool feetAreRight)
        {
            var root = await LayoutAsync(style);

            double BaselineOf(CssRect word) => feetAreRight ? word.Left + word.OwnerBox.ActualFont.Ascent : word.Right - word.OwnerBox.ActualFont.Ascent;

            Assert.Equal(BaselineOf(Word(root, "big")), BaselineOf(Word(root, "small")), 0.01);
        }

        // vertical-align moves to the line-over side for a positive amount, which is the right one; in sideways-lr it is the left one.
        [Theory]
        [InlineData("writing-mode: vertical-rl", 1)]
        [InlineData("writing-mode: vertical-lr", 1)]
        [InlineData("writing-mode: sideways-lr", -1)]
        public async Task VerticalAlign_MovesAcrossTheColumn(string style, int direction)
        {
            var root = await LayoutAsync(style, "big<span style='vertical-align: 5pt'>up</span><span style='vertical-align: -4pt'>down</span>");
            var big = CenterOf(Word(root, "big"));

            Assert.Equal(big + direction * 5, CenterOf(Word(root, "up")), 0.01);
            Assert.Equal(big - direction * 4, CenterOf(Word(root, "down")), 0.01);
        }

        [Fact]
        public async Task TheNextLine_StartsWhereTheFirstOneEnds()
        {
            var root = await LayoutAsync("writing-mode: vertical-rl", "one<br><span style='vertical-align: 6pt'>raised</span><br>three");
            var c = LayoutHarness.FindById(root, "c")!;

            // The raised word makes the second line 6pt wider.
            Assert.Equal(c.ClientRight - 15, CenterOf(Word(root, "one")), 0.01);
            Assert.Equal(c.ClientRight - 30 - 15, CenterOf(Word(root, "raised")), 0.01);
            Assert.Equal(c.ClientRight - 30 - 36 - 15, CenterOf(Word(root, "three")), 0.01);
        }
    }
}

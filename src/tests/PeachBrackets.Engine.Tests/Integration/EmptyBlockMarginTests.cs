using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The margins of a block with nothing in it adjoin each other and those around it, also where it is the first child of a box whose own margin they reach
    /// through (CSS 2.1 section 8.3.1: "zero or 'auto' computed 'height'"). The places were measured in Chromium.
    /// </summary>
    public class EmptyBlockMarginTests
    {
        private static async Task<double> Gap(string between)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap($"<p id='a' style='margin:0'>a</p>{between}"), pageWidth: 300, pageHeight: 400, margin: 30);

            return LayoutHarness.FindById(root, "b")!.Location.Y - LayoutHarness.FindById(root, "a")!.ActualBottom;
        }

        private const string Empty = "<div style='margin:10pt 0 20pt'></div>";
        private const string Next = "<div id='b' style='height:10pt'></div>";

        [Theory]
        [InlineData($"{Empty}{Next}", 20)]
        [InlineData($"<div>{Empty}{Next}</div>", 20)]
        [InlineData($"<div>{Empty}{Empty}{Next}</div>", 20)]
        [InlineData($"<div><div>{Empty}</div>{Next}</div>", 20)]
        [InlineData($"<div>{Empty}<div>{Empty}{Next}</div></div>", 20)]
        [InlineData($"<div>{Empty}</div>{Next}", 20)]
        [InlineData("<div>" + Empty + "<div id='b' style='height:10pt;margin-top:30pt'></div></div>", 30)]
        [InlineData($"<div>{Empty}<div style='margin:-5pt 0 -12pt'></div>{Next}</div>", 8)]
        [InlineData($"<div style='height:0;margin:10pt 0 20pt'></div>{Next}", 20)]
        [InlineData($"<div><div style='height:0;margin:10pt 0 20pt'></div>{Next}</div>", 20)]
        [InlineData($"<div><div style='margin:5% 0 10%'></div>{Next}</div>", 24)]
        public async Task TheMarginsOfAnEmptyBlockAreOneWithThoseAroundIt(string between, double gap) => Assert.Equal(gap, await Gap(between), 1);

        [Theory]
        [InlineData($"<div style='border-top:1pt solid'>{Empty}{Next}</div>", 21)]
        [InlineData($"<div style='padding-top:5pt'>{Empty}{Next}</div>", 25)]
        [InlineData($"<div style='overflow:hidden'>{Empty}{Next}</div>", 20)]
        [InlineData($"<div><div style='height:1pt;margin:10pt 0 20pt'></div>{Next}</div>", 31)]
        public async Task ABoxThatKeepsItsMarginsInHoldsThoseOfTheEmptyBlock(string between, double gap) => Assert.Equal(gap, await Gap(between), 1);

        [Theory]
        [InlineData("", 20)]
        [InlineData("border-top:1pt solid", 21)]
        public async Task AFloatAfterAnEmptyBlockBeginsBelowItsMarginsOnce(string style, double gap) =>
            Assert.Equal(gap, await Gap($"<div style='{style}'>{Empty}<div id='b' style='float:left;width:10pt;height:10pt'></div><p>text</p></div>"), 1);

        // HTML Standard section 15.3.2 states `overflow: hidden` for the element: a formatting context of its own, whose margins do not meet through it.
        [Fact]
        public async Task ARuleWithoutALineKeepsItsTwoMargins() =>
            Assert.Equal(30, await Gap($"<hr style='border:0;margin:10pt 0 20pt'>{Next}"), 1);
    }
}

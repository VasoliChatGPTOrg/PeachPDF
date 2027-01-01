using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An outside mark stands outside the principal block of its item (CSS 2.1 section 12.5.1, css-lists-3 section 3.1): beyond its border, not beside its text, and
    /// beyond a float that takes the start of its lines. The places were measured in Chromium.
    /// </summary>
    public class ListMarkPlaceTests
    {
        private static async Task<CssBox> LayOut(string item, string list = "", string before = "")
        {
            var (root, _) = await LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap($"{before}<ol style='margin:0;padding:0 40pt;{list}'><li id='a' style='{item}'>text</li></ol>"), pageWidth: 300, pageHeight: 400, margin: 30);
            return root;
        }

        private static (CssBox Item, CssBoxMarker Mark) Of(CssBox root)
        {
            var item = LayoutHarness.FindById(root, "a")!;
            return (item, LayoutHarness.Descendants(item).OfType<CssBoxMarker>().Single());
        }

        [Theory]
        [InlineData("")]
        [InlineData("padding-left:20pt")]
        [InlineData("border-left:5pt solid;padding-left:20pt")]
        public async Task TheMarkIsOutsideTheBorderOfItsItem(string style)
        {
            var (plain, plainMark) = Of(await LayOut(""));
            var (item, mark) = Of(await LayOut(style));

            Assert.Equal(plain.Location.X - plainMark.Words[0].Right, item.Location.X - mark.Words[0].Right, 1);
            Assert.InRange(mark.Words[0].Right, item.Location.X - 8, item.Location.X);
        }

        [Fact]
        public async Task TheMarkOfARightToLeftItemIsOutsideItsRightBorder()
        {
            var (item, mark) = Of(await LayOut("border-right:5pt solid;padding-right:20pt", "direction:rtl"));

            Assert.InRange(mark.Words[0].Left, item.ActualRight, item.ActualRight + 8);
        }

        [Fact]
        public async Task TheMarkOfAVerticalItemIsAboveItsBorder()
        {
            var (item, mark) = Of(await LayOut("border-top:5pt solid;padding-top:20pt", "writing-mode:vertical-rl;padding:40pt 0;height:200pt"));

            Assert.InRange(mark.Words[0].Top + mark.Words[0].Height, item.Location.Y - 12, item.Location.Y + 0.5);
        }

        [Fact]
        public async Task TheMarkBesideAFloatMovesWithTheLine()
        {
            var (item, mark) = Of(await LayOut("", "padding:0", "<div style='float:left;width:60pt;height:40pt'></div>"));

            var text = LayoutHarness.Descendants(item).Where(box => box is not CssBoxMarker).SelectMany(box => box.Words).First(word => word.Width > 0);
            Assert.Equal(90, text.Left, 1);
            Assert.InRange(mark.Words[0].Right, 82, 90);
        }

        // css-flexbox-1 section 9.4: the cross size of an item that is not stretched is its fit-content size, which is never below its min-content size.
        [Fact]
        public async Task AnItemOfAFlexColumnIsNoNarrowerThanItsLongestWord()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<div style='display:flex;flex-direction:column;align-items:center;width:20pt'><div id='a'>wordwordword</div></div>"), pageWidth: 300, pageHeight: 400, margin: 30);

            var box = LayoutHarness.FindById(root, "a")!;
            var word = LayoutHarness.Descendants(box).Prepend(box).SelectMany(b => b.Words).First(w => w.Width > 0);
            Assert.Equal(word.Width, box.ActualRight - box.Location.X, 1);
            Assert.Equal(40, (box.Location.X + box.ActualRight) / 2, 1);
        }

        [Fact]
        public async Task TheLimitsOfABorderBoxItemOfAFlexColumnIncludeItsPadding()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<div style='display:flex;flex-direction:column;align-items:start'><div id='a' style='box-sizing:border-box;min-width:80pt;padding:10pt'>a</div></div>"), pageWidth: 300, pageHeight: 400, margin: 30);

            var box = LayoutHarness.FindById(root, "a")!;
            Assert.Equal(80, box.ActualRight - box.Location.X, 1);
        }
    }
}

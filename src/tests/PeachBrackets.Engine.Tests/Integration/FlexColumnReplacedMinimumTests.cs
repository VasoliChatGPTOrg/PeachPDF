using System.Linq;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// <c>min-height: auto</c> on a replaced item of a column flex container (CSS Flexbox 1 section 4.5): the floor is the height its aspect ratio gives its
    /// width where that is definite, else the picture's natural height. The width an item of a single-line container is stretched to is definite (section 9.8.1),
    /// which these tests first left out: they expected a picture three times as wide as it is by itself to be as tall as it is by itself. The numbers are Chromium's.
    /// </summary>
    public class FlexColumnReplacedMinimumTests
    {
        // 96 x 48 CSS px = 72 x 36 pt, a 2:1 picture.
        private const string Svg = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='96' height='48'%3E%3Crect width='96' height='48' fill='red'/%3E%3C/svg%3E";

        private static string Container(string itemStyle, string containerStyle, int items = 3) =>
            Wrap($"<div style='display:flex;flex-direction:column;width:200pt;{containerStyle}'>"
                 + string.Concat(Enumerable.Range(0, items).Select(n => $"<img id='i{n}' src=\"{Svg}\" style='{itemStyle}' />"))
                 + "</div>");

        [Fact]
        public async Task AStretchedPictureDoesNotShrinkBelowTheHeightOfItsWidth()
        {
            // Three pictures stretched to 200pt wide are 100pt tall each by their 2:1 ratio, and overflow the 60pt column.
            var (root, _) = await LayoutAsync(Container("", "height:60pt"));

            for (var n = 0; n < 3; n++)
            {
                Assert.Equal(100, FindById(root, $"i{n}")!.ActualBoxSizingHeight, 0.5);
                Assert.Equal(200, FindById(root, $"i{n}")!.ActualBoxSizingWidth, 0.5);
            }
        }

        [Fact]
        public async Task AnAuthoredZeroMinHeightLetsThePictureShrinkAsBefore()
        {
            var (root, _) = await LayoutAsync(Container("min-height:0", "height:60pt"));

            Assert.Equal(20, FindById(root, "i0")!.ActualBoxSizingHeight, 0.5);
        }

        [Fact]
        public async Task AFittingColumnLeavesThePicturesAtTheHeightOfTheirWidth()
        {
            var (root, _) = await LayoutAsync(Container("", "height:300pt"));

            Assert.Equal(100, FindById(root, "i0")!.ActualBoxSizingHeight, 0.5);
        }

        [Fact]
        public async Task ThePicturesOfAWrappingColumn_KeepTheirNaturalHeight()
        {
            // The width of a line of a container that may have several is not known before its items are measured (section 9.8.1 is about single-line containers).
            var (root, _) = await LayoutAsync(Container("", "flex-wrap:wrap", items: 2));

            Assert.Equal(36, FindById(root, "i0")!.ActualBoxSizingHeight, 0.5);
            Assert.Equal(200, FindById(root, "i0")!.ActualBoxSizingWidth, 0.5);
        }

        [Theory]
        [InlineData("width:36pt", 18)]
        [InlineData("width:144pt", 72)]
        public async Task TheAuthorsWidthGivesTheFloor_NarrowOrWide(string style, double height)
        {
            var (root, _) = await LayoutAsync(Container(style, "height:20pt"));

            Assert.Equal(height, FindById(root, "i0")!.ActualBoxSizingHeight, 0.5);
        }

        [Fact]
        public async Task ADefiniteWidthGivesTheTransferredFloorWhenItIsSmaller()
        {
            // 36pt wide is 18pt tall by the 2:1 ratio, under the natural 36pt; a 30pt column would shrink the three to 10pt.
            var (root, _) = await LayoutAsync(Container("width:36pt", "height:30pt"));

            for (var n = 0; n < 3; n++)
            {
                Assert.Equal(18, FindById(root, $"i{n}")!.ActualBoxSizingHeight, 0.5);
                Assert.Equal(36, FindById(root, $"i{n}")!.ActualBoxSizingWidth, 0.5);
            }
        }

        [Fact]
        public async Task APaddedPictureFloorsAtItsOuterHeight()
        {
            // 190pt between the paddings make 95pt of height, 105pt with the 2 x 5pt padding; the 60pt column would shrink three of them to 20pt.
            var (root, _) = await LayoutAsync(Container("padding:5pt", "height:60pt"));

            Assert.Equal(105, FindById(root, "i0")!.ActualBoxSizingHeight, 0.5);
        }
    }
}

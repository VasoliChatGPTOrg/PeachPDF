using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS 2.1 section 9.5.1 rule 2 for floats at the right: beside an earlier one a float stands at its left or goes below it, also where a still
    /// earlier float has ended and left room at the edge. The places are those of Chromium.
    /// </summary>
    public class FloatsBesideEarlierFloatsTests
    {
        // Two floats beside each other, 100pt and 50pt wide. The first ends at 30pt and the second at 90pt; what comes next begins at 40pt.
        private const string TwoFloats =
            "<div style='float:{0};width:100pt;height:30pt'></div><div style='float:{0};width:50pt;height:90pt'></div><p style='margin:0;height:40pt'></p>";

        [Theory]
        [InlineData("right", 100, 10, 40)]
        [InlineData("right", 40, 70, 40)]
        [InlineData("right", 190, 70, 90)]
        [InlineData("left", 100, 150, 40)]
        [InlineData("left", 40, 150, 40)]
        [InlineData("left", 190, 0, 90)]
        public async Task AFloatDoesNotGoIntoTheRoomBehindAnEarlierOneOnItsSide(string side, double width, double left, double top)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(string.Format(TwoFloats, side)
                + $"<div id='third' style='float:{side};width:{width}pt;height:40pt'></div>"), pageWidth: 260, pageHeight: 300, margin: 0);

            var third = LayoutHarness.FindById(root, "third")!;

            Assert.Equal(left, third.Location.X, 1);
            Assert.Equal(top, third.Location.Y, 1);
        }

        /// <summary>The words beside the third float end at it, not under it.</summary>
        [Fact]
        public async Task TheTextStaysClearOfAllThreeFloats()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(string.Format(TwoFloats, "right")
                + "<div style='float:right;width:60pt;height:40pt'></div><p id='text' style='margin:0;font:10pt/12pt Arial'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn</p>"),
                pageWidth: 260, pageHeight: 300, margin: 0);

            var text = LayoutHarness.FindById(root, "text")!;

            Assert.True(text.LineBoxes.Count > 3);
            foreach (var line in text.LineBoxes)
            {
                foreach (var word in line.Words)
                {
                    if (word.Top < 80) Assert.InRange(word.Right, 0, 50.1);
                }
            }
        }

        /// <summary>
        /// A table takes the room that is there (CSS 2.1 section 17.5.2.2): its line breaks when it is wider by a little, also beside a float. A table that
        /// was up to 4pt too wide stayed so, and went below the float.
        /// </summary>
        [Theory]
        [InlineData(-1.5)]
        [InlineData(-0.5)]
        [InlineData(0.5)]
        public async Task ATableALittleWiderThanTheRoomIsNarrowed(double more)
        {
            const string table = "<table id='t' border='1' style='border-spacing:0;font:10pt/12pt Arial'><tr><td>aaaa bbbb cccc dddd</table>";
            var (free, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(table), pageWidth: 300, pageHeight: 300, margin: 0);
            var widest = LayoutHarness.FindById(free, "t")!.Size.Width;

            var room = widest + more;
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='width:{room + 50}pt'><div style='float:left;width:50pt;height:60pt'></div>{table}</div>"), pageWidth: 300, pageHeight: 300, margin: 0);

            var placed = LayoutHarness.FindById(root, "t")!;

            Assert.Equal(50, placed.Location.X, 1);
            Assert.Equal(0, placed.Location.Y, 1);
            Assert.InRange(placed.Size.Width, 0, room + 0.02);
        }
    }
}

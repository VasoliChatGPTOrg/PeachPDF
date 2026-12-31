using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The width a box gives to one that is sized to its content (css-sizing-3 section 5.1) when its own width holds its padding and border: with
    /// <c>box-sizing: border-box</c>, and a table. The widths are those of Chromium.
    /// </summary>
    public class ContentWidthOfBorderBoxesTests
    {
        private static async Task<double> WidthAsync(string outerStyle, string inner)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id='outer' style='{outerStyle};font:10pt/12pt Arial'>{inner}</div>"), pageWidth: 400, pageHeight: 300, margin: 0);

            return LayoutHarness.FindById(root, "outer")!.Size.Width;
        }

        [Theory]
        [InlineData("float:left")]
        [InlineData("display:inline-block")]
        [InlineData("position:absolute")]
        [InlineData("display:table-cell")]
        public async Task TheStatedWidthHoldsThePaddingAndTheBorder(string outer)
        {
            Assert.Equal(100, await WidthAsync(outer, "<div style='box-sizing:border-box;width:100pt;padding:10pt;border:2pt solid'>a b c</div>"), 1);
        }

        /// <summary>A box is never narrower than its padding and border.</summary>
        [Fact]
        public async Task APaddingWiderThanTheStatedWidthCounts()
        {
            Assert.Equal(20, await WidthAsync("float:left", "<div style='box-sizing:border-box;width:10pt;padding:0 10pt'>a</div>"), 1);
        }

        /// <summary>A word that is wider than the box it is in runs over its edge and does not widen the box around it.</summary>
        [Theory]
        [InlineData("<div style='width:20pt'>incomprehensible</div>", 20)]
        [InlineData("<div style='width:20pt;padding:5pt'>a incomprehensible word</div>", 30)]
        [InlineData("<div style='width:20pt'><p>incomprehensible</p><p>b</p></div><div style='width:35pt'>c</div>", 35)]
        public async Task AWordWiderThanItsBoxDoesNotCount(string inner, double width)
        {
            Assert.Equal(width, await WidthAsync("float:left", inner), 1);
        }

        [Fact]
        public async Task AStatedWidthWithoutBorderBoxIsThatOfTheContent()
        {
            Assert.Equal(120, await WidthAsync("float:left", "<div style='width:100pt;padding:10pt'>a b c</div>"), 1);
        }

        [Theory]
        [InlineData("border-collapse:separate;border:5pt solid;padding:7pt")]
        [InlineData("border-collapse:collapse;border:5pt solid")]
        public async Task TheWidthOfATableHoldsItsBorder(string style)
        {
            Assert.Equal(150, await WidthAsync("float:left", $"<table style='width:150pt;{style}'><tr><td>aa bb<td>cc</table>"), 1);
        }

        /// <summary>
        /// The lines of a table with collapsed borders count once each, those at the edges whole (CSS 2.1 section 17.6.2): the box around the table is as
        /// wide as the table, and no word is broken off.
        /// </summary>
        [Theory]
        [InlineData("<tr><td style='border:6pt solid;padding:0'>aaaa bbbb<td style='padding:0'>cccc dddd")]
        [InlineData("<tr><td style='border:3pt solid;padding:0'>aaaa bbbb<td style='border:1pt solid;padding:0'>cccc dddd")]
        [InlineData("<tr><td style='padding:0'>aaaa bbbb<td style='border-left:9pt solid;padding:0'>cccc dddd")]
        public async Task ABoxAroundATableWithCollapsedBordersIsAsWideAsTheTable(string row)
        {
            var html = LayoutHarness.Wrap("<div id='outer' style='float:left;font:10pt/12pt Arial'><table id='t' style='border-collapse:collapse;font:10pt/12pt Arial'>"
                + row + "</table></div>");
            var (root, _) = await LayoutHarness.LayoutAsync(html, pageWidth: 400, pageHeight: 300, margin: 0);

            var table = LayoutHarness.FindById(root, "t")!;

            Assert.Equal(table.Size.Width, LayoutHarness.FindById(root, "outer")!.Size.Width, 1);
            Assert.InRange(table.Size.Height, 12, 25);
        }

        /// <summary>The least width of a cell is also the least of its greatest width (css-tables-3 section 4.1), by which the columns share the room.</summary>
        [Fact]
        public async Task ALeastWidthCountsWhereTheColumnsShareTheRoom()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<table style='width:300pt;border-spacing:0;font:10pt/12pt Arial'><tr><td id='a' style='min-width:60pt;padding:0'>x<td style='width:auto;padding:0'>"
                + "<div style='width:20pt'></div></table>"), pageWidth: 400, pageHeight: 300, margin: 0);

            Assert.Equal(225, LayoutHarness.FindById(root, "a")!.Size.Width, 1);
        }
    }
}

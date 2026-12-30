using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What an item over several columns or rows needs beyond them is shared between the ones that are sized by their content (css-grid-2 sections 12.5 and 12.5.1): a
    /// flexible column takes all of it, a stated maximum is not passed, and otherwise the shares are equal. The expected sizes are Chromium's, for the same documents.
    /// </summary>
    public class GridTracksUnderSpanningItemsTests
    {
        private static string Column(string column, int width) => $"<div id='{Name(column)}' style='grid-column:{column}'><div style='width:{width}pt;height:15pt'></div></div>";

        private static string Row(string row, string column, int height) => $"<div id='{Name(row)}' style='grid-row:{row};grid-column:{column}'><div style='height:{height}pt'></div></div>";

        private static string Name(string track) => $"t{track.Replace('/', '-')}";

        /// <summary>An item of 60pt in the first column, one of 20pt in the second, and one of 130pt over both.</summary>
        [Theory]
        [InlineData("auto auto", 85, 45)]
        [InlineData("min-content auto", 85, 45)]
        [InlineData("max-content auto", 85, 45)]
        [InlineData("fit-content(30pt) auto", 85, 45)]
        [InlineData("minmax(auto,40pt) auto", 40, 90)]
        [InlineData("minmax(20pt,40pt) auto", 40, 110)]
        [InlineData("minmax(20pt,auto) auto", 60, 110)]
        [InlineData("auto 1fr", 60, 200)]
        [InlineData("minmax(auto,40pt) 1fr", 40, 220)]
        [InlineData("minmax(40pt,1fr) 1fr", 130, 130)]
        public async Task ColumnsWithItemsOfTheirOwn_ShareWhatTheItemOverBothNeeds(string columns, double first, double second)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='display:grid;width:260pt;justify-content:start;grid-template-columns:{columns}'>{Column("1", 60)}{Column("2", 20)}{Column("1/3", 130)}</div>"), pageWidth: 300, pageHeight: 360);

            Assert.Equal(first, LayoutHarness.FindById(root, "t1")!.ActualBoxSizingWidth, 0.5);
            Assert.Equal(second, LayoutHarness.FindById(root, "t2")!.ActualBoxSizingWidth, 0.5);
        }

        /// <summary>An item of 15pt in the first column and one of 100pt over both: the column nothing else is in takes what is beyond.</summary>
        [Theory]
        [InlineData("auto auto", 15)]
        [InlineData("auto auto auto", 15)]
        [InlineData("min-content auto", 15)]
        [InlineData("max-content auto", 15)]
        [InlineData("fit-content(30pt) auto", 15)]
        [InlineData("minmax(auto,40pt) auto", 40)]
        [InlineData("minmax(20pt,auto) auto", 20)]
        [InlineData("auto 1fr", 15)]
        public async Task AColumnWithoutItemsOfItsOwn_TakesWhatTheItemOverBothNeeds(string columns, double first)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='display:grid;width:260pt;justify-content:start;grid-template-columns:{columns}'>{Column("1", 15)}{Column("1/3", 100)}</div>"), pageWidth: 300, pageHeight: 360);

            Assert.Equal(first, LayoutHarness.FindById(root, "t1")!.ActualBoxSizingWidth, 0.5);
        }

        /// <summary>
        /// A tall picture beside two rows: the rows share its height equally, or the one takes it that has no maximum. A row that has one is as tall as that, and
        /// the content of <c>minmax(auto, 40pt)</c> sticks out of it.
        /// </summary>
        [Theory]
        [InlineData("auto auto", 15, 15, 50, 50)]
        [InlineData("auto auto", 60, 15, 72.5, 27.5)]
        [InlineData("minmax(20pt,40pt) auto", 15, 15, 40, 80)]
        [InlineData("minmax(auto,40pt) auto", 60, 15, 40, 60)]
        [InlineData("minmax(20pt,40pt) minmax(10pt,60pt)", 15, 15, 40, 60)]
        [InlineData("fit-content(30pt) auto", 15, 15, 50, 50)]
        public async Task RowsBesideATallItem_ShareItsHeight(string rows, int firstContent, int secondContent, double first, double second)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='display:grid;grid-template-columns:60pt 60pt;grid-template-rows:{rows}'>{Row("1/3", "1", 100)}{Row("1", "2", firstContent)}{Row("2", "2", secondContent)}</div>"), pageWidth: 300, pageHeight: 360);

            Assert.Equal(first, LayoutHarness.FindById(root, "t1")!.ActualBoxSizingHeight, 0.5);
            Assert.Equal(second, LayoutHarness.FindById(root, "t2")!.ActualBoxSizingHeight, 0.5);
        }

        /// <summary>What cannot wrap holds a <c>fit-content()</c> column open past its limit, which holds only for what can (css-grid-2 section 7.2.1).</summary>
        [Theory]
        [InlineData("<div style='width:200pt;height:10pt'></div>", 200)]
        [InlineData("<div style='overflow:hidden'><div style='width:200pt;height:10pt'></div></div>", 50)]
        [InlineData("<p style='margin:0;font:10pt/20pt serif'>aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq</p>", 50)]
        public async Task FitContentColumn_IsNoNarrowerThanWhatCannotWrap(string item, double expected)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id='grid' style='display:grid;width:400pt;grid-template-columns:fit-content(50pt) 1fr'>{item}<div id='next'></div></div>"), pageWidth: 500, pageHeight: 360);

            Assert.Equal(expected, LayoutHarness.FindById(root, "next")!.Location.X - LayoutHarness.FindById(root, "grid")!.ClientLeft, 0.5);
        }
    }
}

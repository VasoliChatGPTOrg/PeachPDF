using System.Threading.Tasks;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A cell is as wide as its content (CSS 2.1 §17.5.2.2), and a table inside it is as wide as its columns together, each of which has its widest cell in a row of its
    /// own. Measured by its widest row, the table inside was wider than the cell around it, and stood over the text of the next one.
    /// </summary>
    public class NestedTableWidthTests
    {
        private const string Long = "wwwwwwwwwwww";

        [Theory]
        [InlineData("<tr><td>" + Long + "</td><td>i</td></tr><tr><td>i</td><td>" + Long + "</td></tr>")]
        [InlineData("<tr><td>" + Long + " " + Long + "</td><td>i</td></tr><tr><td>i</td><td>" + Long + "</td></tr>")]
        [InlineData("<thead><tr><th>" + Long + "</th><th>i</th></tr></thead><tr><td>i</td><td>" + Long + "</td></tr>")]
        [InlineData("<tr><td colspan='2'>i</td><td>" + Long + "</td></tr><tr><td>" + Long + "</td><td>" + Long + "</td><td>i</td></tr>")]
        [InlineData("<tr><td colspan='2'>" + Long + Long + "</td></tr><tr><td>i</td><td>i</td></tr>")]
        [InlineData("<tr><td rowspan='2'>" + Long + "</td><td>i</td></tr><tr><td>" + Long + "</td></tr>")]
        [InlineData("<col style='width: 60pt'><col><tr><td>i</td><td>i</td></tr><tr><td>i</td><td>" + Long + "</td></tr>")]
        [InlineData("<tr><td style='width: 80pt'>i</td><td>i</td></tr><tr><td>i</td><td>" + Long + "</td></tr>")]
        [InlineData("<caption>one two three</caption><tr><td>" + Long + "</td><td>i</td></tr><tr><td>i</td><td>" + Long + "</td></tr>")]
        public async Task ACell_IsAsWideAsTheTableInIt(string rows)
        {
            foreach (var style in new[] { "border-collapse: collapse", "border-spacing: 3pt", "border-spacing: 0; border: 2pt solid; padding: 4pt" })
            {
                var (root, _) = await LayoutHarness.LayoutAsync(
                    LayoutHarness.Wrap(
                        "<style>table { border-spacing: 0 } td, th { padding: 1pt } #o > tbody > tr > td { padding: 0 }</style>" +
                        $"<table id='o'><tr><td id='c'><table id='t' style='{style}'>{rows}</table></td><td id='n'>next</td></tr></table>"),
                    pageWidth: 700, pageHeight: 500);
                var (cell, table) = (LayoutHarness.FindById(root, "c")!, LayoutHarness.FindById(root, "t")!);

                Assert.True(table.ActualRight - table.Location.X > 50, "the table inside has to be wide, or this asserts nothing");
                Assert.Equal(table.ActualRight, cell.ActualRight, 1);
                Assert.True(LayoutHarness.FindById(root, "n")!.Location.X >= table.ActualRight - 0.1);
            }
        }
    }
}

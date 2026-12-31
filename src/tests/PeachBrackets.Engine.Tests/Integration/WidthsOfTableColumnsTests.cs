using PeachPDF;
using PeachPDF.Tests.TestSupport;
using System;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>How the room of a table with <c>table-layout: auto</c> is divided among its columns.</summary>
    /// <remarks>
    /// CSS 2.1 section 17.5.2.2 leaves the division open and css-tables-3 sections 4.2 to 4.4 write down what browsers do. The numbers are the widths of the cells in points, as Chromium lays the same markup out
    /// on a screen as wide as the page area here.
    /// </remarks>
    public class WidthsOfTableColumnsTests
    {
        private const string Words = "many words that wrap in the column again and again";

        public static TheoryData<string, string, double[]> Tables => new()
        {
            { "a percentage beside a column without a width", "<table style='width:200pt'><tr><td style='width:30%'>a<td>b</table>", [60, 140] },
            { "a percentage makes a table without a width so wide that the rest has room", $"<table><tr><td style='width:25%'>a<td>{Block(60)}</table>", [20, 60] },
            { "a percentage narrower than the content", $"<table style='width:200pt'><tr><td style='width:10%'>{Block(50)}<td style='width:90%'>a</table>", [50, 150] },
            { "percentages of more than the table", $"<table style='width:300pt'><tr><td style='width:60%'>{Words}<td style='width:80%'>{Words}</table>", [180, 120] },
            { "lengths without room shrink in proportion", $"<table style='width:150pt'><tr><td style='width:100pt'>{Block(30)}<td style='width:200pt'>{Block(30)}</table>", [56.2, 93.8] },
            { "what is left goes to the columns without a width", $"<table style='width:250pt'><tr><td style='width:50pt'>a<td>{Block(40)}<td>{Block(10)}</table>", [50, 160, 40] },
            { "what is left goes to the lengths where all state one", "<table style='width:240pt'><tr><td style='width:50pt'>a<td style='width:70pt'>b</table>", [100, 140] },
            { "empty columns share alike", "<table style='width:240pt'><tr><td style='width:50pt'>a<td><td></table>", [50, 95, 95] },
            { "a cell over columns with spacing between them", $"<table style='border-spacing:7.5pt'><tr><td colspan='2' style='width:120pt'>a<tr><td>{Block(20)}<td>{Block(30)}</table>", [120, 45, 67.5] },
            { "a cell over a column that states a length", $"<table><tr><td colspan='2'>{Block(120)}<tr><td style='width:40pt'>b<td>c</table>", [120, 40, 80] },
            { "the widest cell of each column in a table sized by its content", $"<div style='float:left'><table><tr><td style='width:40pt'><div>a</div><td>{Block(80)}<tr><td>{Block(90)}<td>d</table></div>", [90, 80, 90, 80] },
            { "a table in a cell as wide as it", "<table><tr><td width='80'><table><tr><td width='80'><div style='width:20px'>a</div></table></table>", [60, 60] },
            { "a percentage in a flex item", $"<div style='display:flex'><table><tr><td style='width:50%'>{Block(30)}<td>{Block(60)}</table></div>", [30, 60] },
        };

        /// <param name="what">what the table shows</param>
        /// <param name="table">the markup</param>
        /// <param name="widths">the widths of its cells in the order of the document</param>
        [Theory]
        [MemberData(nameof(Tables))]
        public async Task TheColumns_AreAsWideAsInABrowser(string what, string table, double[] widths)
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync($$"""
                <!DOCTYPE html><style>
                @page { size: 360pt 400pt; margin: 30pt }
                body { margin: 0; font: 10pt/12pt Arial }
                table { border-spacing: 0 } td { padding: 0 }
                </style>{{table}}
                """, new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var cells = LayoutHarness.Descendants(root).Where(box => box.HtmlTag?.Name == "td").Select(cell => cell.ActualRight - cell.Location.X).ToArray();

            Assert.True(widths.Length == cells.Length && widths.Zip(cells).All(pair => Math.Abs(pair.First - pair.Second) < 0.15), $"{what}: {string.Join(" ", cells)}");
        }

        private static string Block(double width) => $"<div style='width:{width}pt'>b</div>";
    }
}

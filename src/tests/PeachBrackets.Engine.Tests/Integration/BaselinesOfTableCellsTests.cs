using PeachPDF;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>Which line of a table cell stands on the baseline of its row.</summary>
    /// <remarks>
    /// CSS 2.1 section 17.5.3: the first line of the cell or the first row of a table in it, whichever comes first, and the bottom of its content where it has neither. A picture on a block of its own is no line,
    /// but a flex or grid container takes the bottom of its first item (css-flexbox-1 section 8.5). The numbers are CSS pixels from the top of the cell, as Chromium lays the same markup out on a screen.
    /// </remarks>
    public class BaselinesOfTableCellsTests
    {
        public static TheoryData<string, string, double, double> Cells => new()
        {
            { "a picture alone", Picture(20), 14, 32 },
            { "a picture above a paragraph", Picture(40) + "<p>t</p>", 43, 3 },
            { "a picture in a block above a paragraph", $"<div>{Picture(40)}</div><p>t</p>", 43, 3 },
            { "an empty block with a height", "<div class='i' style='height:20px'></div>", 14, 32 },
            { "a table with a picture and text in its row", $"<table class='i'><tr><td>{Picture(40)}<td>k</table>t", 34, 12 },
            { "a table with a caption", "<table class='i'><caption>c</caption><tr><td>k</table>t", 15, 31 },
            { "flex items", $"<div class='i' style='display:flex'>{Picture(40)}<b>t</b></div>", 34, 12 },
            { "grid items", $"<div class='i' style='display:grid'>{Picture(40)}<b>t</b></div>", 34, 12 },
        };

        /// <param name="what">what the cell begins with</param>
        /// <param name="content">the content of the cell</param>
        /// <param name="text">where the text of a cell with nothing above it stands beside this one</param>
        /// <param name="moved">where the content of this cell stands beside text that has 40px above it</param>
        [Theory]
        [MemberData(nameof(Cells))]
        public async Task ACell_StandsOnTheBaselineOfItsRow(string what, string content, double text, double moved)
        {
            Assert.Equal(text, (await PlacesAsync(content, 0)).Text, 0.5);

            var (beside, first) = await PlacesAsync(content, 40);
            Assert.Equal(43, beside, 0.5);
            Assert.True(Math.Abs(moved - first) < 1, $"{what}: {first} for {moved}");
        }

        private static async Task<(double Text, double First)> PlacesAsync(string content, double above)
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(FormattableString.Invariant($"""
                <!DOCTYPE html><style>
                @page {'{'} size: 300pt; margin: 30pt {'}'}
                body {'{'} margin: 0; font: 10px/12px Arial {'}'} p {'{'} margin: 0 {'}'}
                td {'{'} vertical-align: baseline; border: 1px solid; padding: 2px {'}'}
                table table {'{'} border-spacing: 0 {'}'} td td {'{'} border: 0; padding: 0 {'}'}
                </style><table><tr><td>{content}<td><div style="padding-top:{above}px">x</div></table>
                """), new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var boxes = LayoutHarness.Descendants(root).ToList();
            var top = boxes.First(box => box.HtmlTag?.Name == "td").Location.Y;
            var first = boxes.First(box => box.HtmlTag?.Attributes?.GetValueOrDefault("class") == "i");
            var firstTop = first.Rectangles.Count > 0 ? first.Rectangles.Values.First().Top : first.Location.Y;

            return ((boxes.SelectMany(box => box.Words).First(word => word.Text == "x").Top - top) / 0.75, (firstTop - top) / 0.75);
        }

        private static string Picture(double height) => FormattableString.Invariant(
            $"<img class='i' style='display:block;width:20px;height:{height}px' src=\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='10' height='10'/%3E\">");
    }
}

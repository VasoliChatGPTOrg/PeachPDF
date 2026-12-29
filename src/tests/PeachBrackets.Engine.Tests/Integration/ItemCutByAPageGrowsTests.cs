using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A page boundary in a grid or flex item leaves room unused above it, as no line fits there. The item is that much taller than it was measured
    /// (css-break-3 §5.1), and so is its row, and what is below the row begins that much further down. The last line of the item used to stand over it.
    /// </summary>
    public class ItemCutByAPageGrowsTests
    {
        private const string Grid = "display: grid; grid-template-columns: 1fr 1fr; gap: 6pt";
        private const string Row = "display: flex; flex-wrap: wrap; gap: 6pt";
        private const string Column = "display: flex; flex-direction: column; gap: 6pt";
        private const string Reversed = "display: flex; flex-direction: column-reverse; gap: 6pt";

        // The band is 200pt high. The block above leaves 74pt of it, which is five lines of 13pt and 9pt unused.
        private static async Task<CssBox> LayoutAsync(string container, string items, string css = "")
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 240pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/13pt Arial; orphans: 1; widows: 1 } " + css + "</style></head><body>" +
                $"<div style='height: 126pt'></div><div id='c' style='{container}'>{items}</div><div id='after'>after</div></body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            return root;
        }

        private static string Lines(int count) => string.Join("<br>", Enumerable.Repeat("word", count));

        private static CssBox Find(CssBox root, string id) => LayoutHarness.FindById(root, id)!;

        private static double TextBottom(CssBox box) =>
            box.LineBoxes.Select(line => line.LineBottom).Concat(box.Boxes.Select(TextBottom)).DefaultIfEmpty(double.MinValue).Max();

        private static void AssertHolds(CssBox item, CssBox below, double gap)
        {
            Assert.True(TextBottom(item) <= item.ActualBottom + 0.1, $"the text ends at {TextBottom(item)}, the item at {item.ActualBottom}");
            Assert.Equal(item.ActualBottom + gap, below.Location.Y, 1);
        }

        public static TheoryData<string, string> Containers => new()
        {
            { Grid, $"<div id='a'>{Lines(9)}</div><div>{Lines(3)}</div><div id='b'>next</div>" },
            { Grid + "; align-items: start", $"<div id='a'>{Lines(9)}</div><div>{Lines(3)}</div><div id='b'>next</div>" },
            { Grid, $"<div id='a' style='grid-row: span 2'>{Lines(9)}</div><div>word</div><div>word</div><div id='b'>next</div>" },
            { Row, $"<div id='a' style='width: 125pt'>{Lines(9)}</div><div style='width: 125pt'>{Lines(3)}</div><div id='b' style='width: 125pt'>next</div>" },
            { Column, $"<div id='a'>{Lines(9)}</div><div id='b'>next</div>" },
            { Reversed, $"<div id='b'>next</div><div id='a'>{Lines(9)}</div>" }
        };

        [Theory]
        [MemberData(nameof(Containers))]
        public async Task WhatIsBelowTheItem_BeginsBelowItsLastLine(string container, string items)
        {
            var root = await LayoutAsync(container, items);

            AssertHolds(Find(root, "a"), Find(root, "b"), 6);
            Assert.Equal(Find(root, "c").ActualBottom, Find(root, "after").Location.Y, 1);
            Assert.Equal(Find(root, "b").ActualBottom, Find(root, "c").ActualBottom, 1);
        }

        [Theory]
        [InlineData(Grid)]
        [InlineData(Row)]
        public async Task TheItemsBesideIt_GrowWithIt(string container)
        {
            var root = await LayoutAsync(container,
                $"<div id='a' style='flex: 1'>{Lines(9)}</div><div id='s' style='flex: 1'>{Lines(3)}</div>");

            Assert.Equal(Find(root, "a").ActualBottom, Find(root, "s").ActualBottom, 1);
            Assert.True(TextBottom(Find(root, "a")) <= Find(root, "after").Location.Y + 0.1);
        }

        [Fact]
        public async Task AGridInAGrid_GrowsTheRowItIsIn()
        {
            var root = await LayoutAsync(Grid,
                $"<div id='outer' style='grid-column: span 2; {Grid}'><div id='a'>{Lines(9)}</div><div>word</div></div><div id='b'>next</div>");

            AssertHolds(Find(root, "a"), Find(root, "b"), 6);
        }

        // The second page has no room for it even where it was measured. It is on the third page before the item above it grows, and stays there.
        [Theory]
        [InlineData(Grid)]
        [InlineData(Column)]
        public async Task AnItemThatIsOnTheNextPageAnyway_StaysAtItsTop(string container)
        {
            var root = await LayoutAsync(container,
                $"<div id='a' style='grid-column: span 2'>{Lines(15)}</div><div id='b' style='break-inside: avoid'>{Lines(8)}</div>");
            var b = Find(root, "b");

            Assert.Equal(b.HtmlContainer!.PageTopOf(2), b.Location.Y, 1);
            Assert.Equal(8 * 13, b.ActualBottom - b.Location.Y, 1);
        }

        // The second page has 3pt to spare below it where it was measured, and it moves down by the 9pt left unused on the first.
        [Theory]
        [InlineData(Grid)]
        [InlineData(Column)]
        public async Task AnItemThatNoLongerFitsBelowIt_GoesToTheNextPage(string container)
        {
            var root = await LayoutAsync(container,
                $"<div id='a' style='grid-column: span 2'>{Lines(15)}</div><div id='b' style='break-inside: avoid'><div style='height: 70pt'></div></div>");
            var b = Find(root, "b");

            Assert.Equal(b.HtmlContainer!.PageTopOf(2), b.Location.Y, 1);
        }

        [Theory]
        [InlineData("grid-template-rows: 117pt auto; " + Grid, "")]
        [InlineData(Grid, "height: 117pt")]
        [InlineData(Grid, "max-height: 117pt")]
        [InlineData(Column, "height: 117pt")]
        public async Task AHeightThatIsStated_IsKept(string container, string item)
        {
            var root = await LayoutAsync(container, $"<div id='a' style='grid-column: span 2; {item}'>{Lines(9)}</div><div id='b'>next</div>");
            var a = Find(root, "a");

            Assert.Equal(117, a.ActualBottom - a.Location.Y, 1);
            Assert.Equal(a.ActualBottom + 6, Find(root, "b").Location.Y, 1);
        }
    }
}

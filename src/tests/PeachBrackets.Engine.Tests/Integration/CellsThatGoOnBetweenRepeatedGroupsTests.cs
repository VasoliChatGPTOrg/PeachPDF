using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Paint;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A row that goes on over the foot of a page or a column stands between the header and the footer its table repeats there (css-tables-3 §6.2), and so do the backgrounds
    /// and the borders of its cells: they had been drawn to the edges of the page, behind the header and the footer or over them. The edges at the break stay open
    /// (css-break-3 §6.2).
    /// </summary>
    public class CellsThatGoOnBetweenRepeatedGroupsTests
    {
        private static string Lines(int count) => string.Join("<br>", Enumerable.Range(1, count).Select(i => $"line{i}"));

        private static async Task<(CssBox Root, HtmlContainerInt Container)> LayoutAsync(string css, string body) =>
            await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 200pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/12pt Arial } .fn { float: footnote; font-size: 8pt } table { border-spacing: 0 } " +
                "td, th { border: 1pt solid #000; padding: 2pt; vertical-align: top; background: #ddf } " + css + "</style></head><body>" + body + "</body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

        private static IEnumerable<BoxFragment> FragmentsOf(BoxFragment fragment, CssBox box) =>
            (fragment.Box == box ? [fragment] : Enumerable.Empty<BoxFragment>()).Concat(fragment.Children.SelectMany(child => FragmentsOf(child, box)));

        /// <summary>The repeated group itself: the tree has a stand-in for each of its copies.</summary>
        private static CssBox GroupOf(CssBox root, string id) => LayoutHarness.FindById(root, id) is CssProxyBox copy ? copy.SourceBox : LayoutHarness.FindById(root, id)!;

        [Theory]
        [InlineData("")]
        [InlineData("td { border-radius: 3pt }")]
        [InlineData("table { border-spacing: 2pt }")]
        [InlineData("td { padding: 5pt }")]
        public async Task TheirBackground_IsBetweenTheHeaderAndTheFooter(string css)
        {
            var (root, container) = await LayoutAsync(css,
                $"<table><thead id='h'><tr><th>H</th><th>h</th></tr></thead><tfoot id='f'><tr><td>F</td><td>f</td></tr></tfoot><tr><td id='a'>{Lines(30)}</td><td id='b'>x</td></tr></table>");
            var (header, footer) = (GroupOf(root, "h"), GroupOf(root, "f"));
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.True(pages.Count >= 3, "the row has to go over several pages, or this asserts nothing");

            foreach (var page in pages)
            {
                var (above, below) = (Assert.Single(FragmentsOf(page.Root, header)).Rect.Bottom, Assert.Single(FragmentsOf(page.Root, footer)).Rect.Top);

                foreach (var cell in new[] { LayoutHarness.FindById(root, "a")!, LayoutHarness.FindById(root, "b")! })
                {
                    var line = Assert.Single(Assert.Single(FragmentsOf(page.Root, cell)).Lines);
                    var painted = BoxDecorationGeometry.For(cell, line).ClipRect;

                    Assert.True(painted.Top >= above - 0.6 && painted.Bottom <= below + 0.6, $"{painted} is not between {above} and {below}");
                    Assert.Equal(page == pages[0], line.Slice.HasTopEdge);
                    Assert.Equal(page == pages[^1], line.Slice.HasBottomEdge);
                }
            }
        }

        [Fact]
        public async Task TheShorterCell_EndsAboveTheNotes()
        {
            var (root, container) = await LayoutAsync("",
                $"<table><tr><td>line0<span class='fn'>note one</span><br>{Lines(12)}<span class='fn'>note two</span><br>{Lines(12)}</td><td id='b'>x</td></tr></table>");
            var cell = LayoutHarness.FindById(root, "b")!;
            var withNotes = 0;

            foreach (var page in container.FragmentTree!.Fragmentainers.SkipLast(1))
            {
                var room = container.TotalBandEndReservationFor(page.SlotIndex);
                if (room > 0) withNotes++;

                var painted = BoxDecorationGeometry.For(cell, Assert.Single(Assert.Single(FragmentsOf(page.Root, cell)).Lines)).ClipRect;
                Assert.True(painted.Bottom <= container.PageBottomOf(page.SlotIndex) - page.LocalOriginY - room + 0.1);
            }

            Assert.True(withNotes > 0, "a page the row leaves has to have a note, or this asserts nothing");
        }

        // The room of the footer was taken off twice, and the shorter cell ended a footer's height above it.
        [Theory]
        [InlineData(false, "")]
        [InlineData(false, "<span class='fn'>note</span>")]
        [InlineData(true, "")]
        [InlineData(true, "<span class='fn'>note</span>")]
        public async Task TheShorterCell_ReachesTheFooter(bool isNested, string note)
        {
            var table = $"<table><tfoot id='f'><tr><td>F</td></tr></tfoot><tr><td id='b'>x{note}</td><td>{Lines(12)}</td></tr></table>";
            var (root, container) = await LayoutAsync("body { line-height: 24pt }", isNested ? $"<table><tr><td>{table}</td><td>y</td></tr></table>" : table);
            var (cell, footer, page) = (LayoutHarness.FindById(root, "b")!, GroupOf(root, "f"), container.FragmentTree!.Fragmentainers[0]);
            Assert.True(container.FragmentTree.Fragmentainers.Count > 1);

            var painted = BoxDecorationGeometry.For(cell, Assert.Single(Assert.Single(FragmentsOf(page.Root, cell)).Lines)).ClipRect;
            Assert.Equal(Assert.Single(FragmentsOf(page.Root, footer)).Rect.Top, painted.Bottom, 0.1);
        }

        // The cell that ended has a box in each column the row is in: the second column of a page had taken back what the first one stated.
        [Theory]
        [InlineData(18, 2)]
        [InlineData(50, 4)]
        [InlineData(70, 6)]
        public async Task InColumns_EachHasBothCells_OpenAtTheBreaks(int lines, int columns)
        {
            var (root, container) = await LayoutAsync("body { columns: 2 }", $"<table><tr><td id='a'>{Lines(lines)}</td><td id='b'>x</td></tr></table>z");

            foreach (var id in new[] { "a", "b" })
            {
                var cell = LayoutHarness.FindById(root, id)!;
                var pieces = container.FragmentTree!.Fragmentainers.SelectMany(page => FragmentsOf(page.Root, cell)).Select(piece => Assert.Single(piece.Lines)).ToList();

                Assert.Equal(columns, pieces.Count);
                Assert.Equal([0], Enumerable.Range(0, columns).Where(i => pieces[i].Slice.HasTopEdge));
                Assert.Equal([columns - 1], Enumerable.Range(0, columns).Where(i => pieces[i].Slice.HasBottomEdge));
            }
        }

        [Fact]
        public async Task InColumns_ABoxInTheCell_IsOpenAtTheBreakToo()
        {
            var (root, container) = await LayoutAsync("body { columns: 2 } div { border: 1pt solid }", $"<table><tr><td><div id='a'>{Lines(18)}</div></td><td>x</td></tr></table>z");
            var pieces = container.FragmentTree!.Fragmentainers.SelectMany(page => FragmentsOf(page.Root, LayoutHarness.FindById(root, "a")!)).Select(piece => Assert.Single(piece.Lines).Slice).ToList();

            Assert.Equal([(true, false), (false, true)], pieces.Select(slice => (slice.HasTopEdge, slice.HasBottomEdge)));
        }

        // A header with fewer cells than the table has columns has no cell to say where the columns after its last one end, and the line under it was not drawn at all.
        [Theory]
        [InlineData("ltr", 1)]
        [InlineData("rtl", 1)]
        [InlineData("ltr", 30)]
        public async Task TheLineUnderAShortHeader_IsAsLongAsTheRowBelow(string direction, int lines)
        {
            var (root, container) = await LayoutAsync("table { border-collapse: collapse }",
                $"<table dir='{direction}'><thead id='h'><tr><th>H</th></tr></thead><tfoot id='f'><tr><td>F</td></tr></tfoot><tr><td id='a'>{Lines(lines)}</td><td id='b'>xxxxx</td></tr></table>");
            var (one, other) = (LayoutHarness.FindById(root, "a")!, LayoutHarness.FindById(root, "b")!);
            var pages = container.FragmentTree!.Fragmentainers.Count;
            Assert.Equal(lines > 1, pages > 1);

            foreach (var (group, isHeader) in new[] { (GroupOf(root, "h"), true), (GroupOf(root, "f"), false) })
            {
                var lineOfEach = group.CollapsedBorderSegments!.Where(static segment => segment.IsHorizontal).GroupBy(static segment => segment.ShownBy!).ToList();
                Assert.Equal(pages, lineOfEach.Count);

                foreach (var copy in lineOfEach)
                {
                    var atTheBody = (isHeader ? copy.MaxBy(static segment => segment.Rect.Y) : copy.MinBy(static segment => segment.Rect.Y)).Rect;

                    Assert.Equal(System.Math.Min(one.Location.X, other.Location.X), atTheBody.X, 0.8);
                    Assert.Equal(System.Math.Max(one.ActualRight, other.ActualRight), atTheBody.Right, 0.8);
                }
            }
        }
    }
}

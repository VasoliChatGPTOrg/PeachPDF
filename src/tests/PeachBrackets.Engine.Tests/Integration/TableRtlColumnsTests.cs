using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>A table in a <c>direction: rtl</c> context runs its columns from the right (CSS Tables 3), so the first cell of a row is the rightmost.</summary>
public class TableRtlColumnsTests
{
    [Theory]
    [InlineData("<div dir='rtl'>", "</div>", "")]
    [InlineData("<div>", "</div>", " dir='rtl'")]
    public async Task TheFirstCellIsToTheRightOfTheSecond(string open, string close, string tableAttributes)
    {
        var html = LayoutHarness.Wrap(open + "<table id='t' width='300' cellspacing='0' cellpadding='0'" + tableAttributes +
                                      "><tr><td id='a'>t1</td><td id='b'>t2</td></tr></table>" + close);
        var (root, _) = await LayoutHarness.LayoutAsync(html, pageHeight: 600);
        var a = LayoutHarness.FindById(root, "a")!;
        var b = LayoutHarness.FindById(root, "b")!;
        var t = LayoutHarness.FindById(root, "t")!;

        Assert.True(a.Location.X > b.Location.X, $"t1 at {a.Location.X}, t2 at {b.Location.X}");
        Assert.Equal(t.ActualRight, a.ActualRight, 1);
        Assert.Equal(t.Location.X, b.Location.X, 1);
    }

    [Fact]
    public async Task ColumnsOfDifferentWidthsAndSpacing_AreMirroredAboutTheTable()
    {
        var html = LayoutHarness.Wrap("<div dir='rtl'><table id='t' width='400' cellspacing='4' cellpadding='0'>" +
                                      "<tr><td id='a' width='100'>1</td><td id='b'>2</td></tr><tr><td id='c' colspan='2'>3</td></tr></table></div>");
        var (root, _) = await LayoutHarness.LayoutAsync(html, pageHeight: 600);
        var a = LayoutHarness.FindById(root, "a")!;
        var b = LayoutHarness.FindById(root, "b")!;
        var t = LayoutHarness.FindById(root, "t")!;

        Assert.Equal(t.ActualRight - 3, a.ActualRight, 1);
        Assert.Equal(a.Location.X - 3, b.ActualRight, 1);
        Assert.Equal(t.Location.X + 3, b.Location.X, 1);
    }

    [Fact]
    public async Task ATableInALeftToRightContext_IsUnchanged()
    {
        var html = LayoutHarness.Wrap("<table id='t' width='300' cellspacing='0' cellpadding='0'><tr><td id='a'>t1</td><td id='b'>t2</td></tr></table>");
        var (root, _) = await LayoutHarness.LayoutAsync(html, pageHeight: 600);

        Assert.True(LayoutHarness.FindById(root, "a")!.Location.X < LayoutHarness.FindById(root, "b")!.Location.X);
    }

    // The lines of a table that runs from the right are those of the same table mirrored: every row line over the whole width, the outer
    // ones included, and a border of one cell on its own side.
    [Theory]
    [InlineData("", "border-left: 3pt solid blue")]
    [InlineData(" dir='rtl'", "border-right: 3pt solid blue")]
    public async Task CollapsedBorders_AreOnTheirSidesOfTheMirroredCells(string direction, string outerSide)
    {
        var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
            "<style>table { border-collapse: collapse; width: 200pt } td { border: 1pt solid black; width: 50% }</style>"
            + $"<table id='t'{direction}><tr><td style='{outerSide}'>1</td><td>2</td></tr><tr><td>3</td><td>4</td></tr></table>"), pageHeight: 600);
        var table = LayoutHarness.FindById(root, "t")!;
        var (left, right) = (table.Location.X, table.ActualRight);
        var lines = table.CollapsedBorderSegments!;

        // Three row lines from edge to edge, but for the joint squares.
        var rows = lines.Where(line => line.IsHorizontal && line.Rect.Width > 150).ToList();
        Assert.Equal(3, rows.Count);
        Assert.All(rows, line => Assert.True(line.Rect.X < left + 4 && line.Rect.X + line.Rect.Width > right - 4, $"{line.Rect.X}..{line.Rect.X + line.Rect.Width} in {left}..{right}"));

        // Both outer lines and the one between the cells, and the wide one beside the first cell.
        var across = lines.Where(line => !line.IsHorizontal && line.Rect.Height > 8).ToList();
        Assert.Contains(across, line => line.Rect.X < left + 4);
        Assert.Contains(across, line => line.Rect.X + line.Rect.Width > right - 4);
        Assert.Contains(across, line => Math.Abs(line.Rect.X - (left + right) / 2) < 4);
        var wide = Assert.Single(across, line => line.Width > 2);
        Assert.Equal(direction.Length > 0, wide.Rect.X > (left + right) / 2);
    }

    [Fact]
    public async Task ACollapsedBorderRtlTableWithSpansAndAHeader_LaysOut()
    {
        var html = LayoutHarness.Wrap("<div dir='rtl'><table id='t' style='border-collapse:collapse' border='1'><thead><tr><th id='h' colspan='2'>H</th></tr></thead>" +
                                      "<tr><td id='a' rowspan='2'>1</td><td id='b'>2</td></tr><tr><td id='c'>3</td></tr></table></div>");
        var (root, _) = await LayoutHarness.LayoutAsync(html, pageHeight: 600);

        Assert.True(LayoutHarness.FindById(root, "a")!.Location.X > LayoutHarness.FindById(root, "b")!.Location.X);
        Assert.Equal(LayoutHarness.FindById(root, "b")!.Location.X, LayoutHarness.FindById(root, "c")!.Location.X, 1);
    }
}

using PeachBrackets;
using PeachDrawing;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Html;

/// <summary>
/// Content that reaches out of the page area at the left is drawn in the page's margin, as at the right: a mark set to hang (<c>hanging-punctuation</c>), a negative indent or
/// margin, a note beside the text. It was cut off, and an opening quotation mark was missing from the page.
/// </summary>
public class ContentInThePageMarginTests
{
    private const string Style = "<style>@page{size:200pt 100pt;margin:20pt}body{margin:0;font:20pt/20pt 'Test Sans'}p{margin:0}</style>";

    /// <summary>The leftmost and the rightmost column of a page that is not white.</summary>
    private static async Task<(int Left, int Right)> InkAsync(string html, int page = 0)
    {
        var context = new RasterRenderContext();
        await using var font = File.OpenRead(BundledFonts.Ttf);
        await context.AddFont(font, "Test Sans");
        var document = await HtmlDocument.LoadAsync(Style + html, context, new HtmlDocumentOptions { PageWidthPoints = 200, PageHeightPoints = 100 });
        await document.LayoutAsync(context.CreateCanvas(1, 1));

        var canvas = context.CreateCanvas(200, 100);
        canvas.DrawRectangle(canvas.GetSolidBrush(PaintColor.White), 0, 0, 200, 100);
        await document.PaintPageAsync(page, canvas);
        var pixels = canvas.ToPixelBuffer().PremultipliedRgba.ToArray();
        var columns = Enumerable.Range(0, 200).Where(x => Enumerable.Range(0, 100).Any(y => pixels[(y * 200 + x) * 4 + 1] < 128)).ToList();
        return columns.Count == 0 ? (-1, -1) : (columns[0], columns[^1]);
    }

    [Theory]
    [InlineData("<div style='margin:0 -10pt;height:20pt;background:black'></div>", 10, 189)]
    [InlineData("<div style='position:relative;left:-15pt;width:40pt;height:20pt;background:black'></div>", 5, 44)]
    [InlineData("<div style='margin-left:-50pt;height:20pt;background:black'></div>", 0, 179)]
    [InlineData("<p style='text-indent:-9999pt'>hidden</p>", -1, -1)]
    public async Task ABoxIsDrawnUpToTheEdgeOfTheSheet(string html, int left, int right) => Assert.Equal((left, right), await InkAsync(html));

    [Theory]
    [InlineData("<p style='hanging-punctuation:first'>„mm</p>")]
    [InlineData("<p style='text-indent:-10pt'>mm</p>")]
    public async Task TextThatHangsInTheMarginIsDrawn(string html) => Assert.InRange((await InkAsync(html)).Left, 5, 18);

    // The margins of a page may differ from those the layout began with: the edge is that of the page's own sheet.
    [Theory]
    [InlineData("left", 1, 40)]
    [InlineData("right", 0, 10)]
    public async Task TheEdgeIsThatOfThePagesOwnMargins(string side, int page, int margin)
    {
        var html = $"<style>@page:{side}{{margin-left:{margin}pt}}</style>" + string.Concat(Enumerable.Repeat("<div style='margin-left:-50pt;height:60pt;background:black'></div>", 2));

        Assert.Equal(0, (await InkAsync(html, page)).Left);
    }
}

using PeachBrackets;
using PeachBrackets.Html.Dom;
using PeachDrawing;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Html;

/// <summary>The first <c>legend</c> of a <c>fieldset</c> is in the top border (HTML Standard section 15.3.13). It was a block at the top of the content.</summary>
public class FieldsetLegendTests
{
    private const string Fieldset = "margin:0;border:4pt solid black;padding:10pt;font:12pt/20pt serif";

    private static CssRect Word(CssBox root, string text) => Descendants(root).SelectMany(b => b.Words).First(w => w.Text == text);

    [Theory]
    [InlineData("", "")]
    [InlineData("", "margin-top:15pt")]
    [InlineData("overflow:hidden", "")]
    [InlineData("height:80pt", "")]
    public async Task ItBeginsWithTheFieldsetAndTheContentPaddingIsBelowIt(string fieldset, string legend)
    {
        var (root, _) = await LayoutAsync(Wrap($"<fieldset id=f style='{Fieldset};{fieldset}'>before<legend id=l style='{legend}'>name</legend>text</fieldset>"));

        var (box, title) = (FindById(root, "f")!, FindById(root, "l")!);
        Assert.Equal(box.Location.Y, title.Location.Y, 2);
        Assert.Equal(20, title.ActualBottom - title.Location.Y, 2);
        Assert.Equal(box.Location.X + 14, title.Location.X, 2);
        Assert.InRange(title.ActualRight - title.Location.X, 20, 60);
        Assert.InRange(Word(root, "before").Top - title.ActualBottom, 10, 16);
        Assert.Equal(fieldset.StartsWith("height") ? 108 : 20 + 10 + 20 + 14, box.ActualBottom - box.Location.Y, 2);
    }

    [Theory]
    [InlineData("<legend id=l align=center>name</legend>", 0.5)]
    [InlineData("<legend id=l align=right>name</legend>", 1)]
    [InlineData("<legend id=l style='margin:0 auto'>name</legend>", 0.5)]
    [InlineData("<legend style='float:left'>no</legend><legend style='display:none'>no</legend><legend id=l>name</legend>", 0)]
    public async Task ItsPlaceAcross(string legend, double part)
    {
        var (root, _) = await LayoutAsync(Wrap($"<fieldset id=f style='{Fieldset}'>{legend}text</fieldset>"));

        var (box, title) = (FindById(root, "f")!, FindById(root, "l")!);
        Assert.Equal(box.Location.Y, title.Location.Y, 2);
        Assert.Equal((box.ActualRight - box.Location.X - 28 - (title.ActualRight - title.Location.X)) * part, title.Location.X - box.Location.X - 14, 1);
    }

    // A border higher than the legend holds it in the middle.
    [Fact]
    public async Task AThickBorderIsNotMadeHigher()
    {
        var (root, _) = await LayoutAsync(Wrap($"<fieldset id=f style='{Fieldset};border-width:40pt'><legend id=l>name</legend>text</fieldset>"));

        var (box, title) = (FindById(root, "f")!, FindById(root, "l")!);
        Assert.Equal(box.Location.Y + 10, title.Location.Y, 2);
        Assert.Equal(40 + 10 + 20 + 10 + 40, box.ActualBottom - box.Location.Y, 2);
    }

    // The border goes through the middle of the legend, is open behind it, and the background begins with it.
    [Fact]
    public async Task TheBorderIsAtTheMiddleOfTheLegendAndNotBehindIt()
    {
        var context = new RasterRenderContext();
        await using var font = File.OpenRead(BundledFonts.Ttf);
        await context.AddFont(font, "Test Sans");
        var document = await HtmlDocument.LoadAsync("<style>@page{size:200pt 100pt;margin:20pt}body{margin:0;font:10pt/20pt 'Test Sans'}</style>"
            + "<fieldset style='margin:0;border:4pt solid black;padding:10pt;background:#0f0'><legend style='width:40pt;padding:0'>&nbsp;</legend><p style='margin:0'>&nbsp;</p></fieldset>", context, new HtmlDocumentOptions { PageWidthPoints = 200, PageHeightPoints = 100 });
        await document.LayoutAsync(context.CreateCanvas(1, 1));

        var canvas = context.CreateCanvas(200, 100);
        canvas.DrawRectangle(canvas.GetSolidBrush(PaintColor.White), 0, 0, 200, 100);
        await document.PaintPageAsync(0, canvas);
        var pixels = canvas.ToPixelBuffer().PremultipliedRgba.ToArray();
        string At(int x, int y) => (pixels[(y * 200 + x) * 4], pixels[(y * 200 + x) * 4 + 1]) switch { (255, 255) => "white", (0, 0) => "black", (0, 255) => "green", var other => other.ToString() };

        Assert.Equal(["white", "black", "green"], [At(100, 26), At(100, 30), At(100, 34)]);
        Assert.Equal(["white", "green", "green"], [At(50, 26), At(50, 30), At(50, 34)]);
        Assert.Equal(["white", "black"], [At(21, 26), At(21, 30)]);
    }
}

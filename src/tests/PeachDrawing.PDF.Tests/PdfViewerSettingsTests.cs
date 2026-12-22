using System.Text;
using System.Text.RegularExpressions;
using PeachDrawing.PDF;

namespace PeachDrawing.PDF.Tests;

/// <summary>The catalog entries a viewer reads when it opens the file: page mode, page layout, viewer preferences and the open action.</summary>
public class PdfViewerSettingsTests
{
    private static string Write(Action<PdfComposerOptions> configure, int pages = 1)
    {
        var options = new PdfComposerOptions { CompressContentStreams = false };
        configure(options);
        var context = new PdfRenderContext();
        using var composer = new PdfComposer(context, options);
        for (var i = 0; i < pages; i++)
            composer.AddPage(200, 300);

        using var stream = new MemoryStream();
        composer.Save(stream);
        return Encoding.Latin1.GetString(stream.ToArray());
    }

    [Theory]
    [InlineData(PdfPageMode.UseOutlines, "/UseOutlines")]
    [InlineData(PdfPageMode.UseThumbs, "/UseThumbs")]
    [InlineData(PdfPageMode.FullScreen, "/FullScreen")]
    [InlineData(PdfPageMode.UseAttachments, "/UseAttachments")]
    [InlineData(PdfPageMode.UseNone, "/UseNone")]
    public void PageMode_IsWrittenToTheCatalog(PdfPageMode mode, string name)
    {
        var pdf = Write(o => o.PageMode = mode);

        Assert.Matches(new Regex(@"/PageMode\s*" + Regex.Escape(name)), pdf);
    }

    [Theory]
    [InlineData(PdfPageLayout.OneColumn, "/OneColumn")]
    [InlineData(PdfPageLayout.TwoColumnLeft, "/TwoColumnLeft")]
    [InlineData(PdfPageLayout.TwoPageRight, "/TwoPageRight")]
    [InlineData(PdfPageLayout.TwoPageLeft, "/TwoPageLeft")]
    [InlineData(PdfPageLayout.TwoColumnRight, "/TwoColumnRight")]
    [InlineData(PdfPageLayout.SinglePage, "/SinglePage")]
    public void PageLayout_IsWrittenToTheCatalog(PdfPageLayout layout, string name)
    {
        var pdf = Write(o => o.PageLayout = layout);

        Assert.Matches(new Regex(@"/PageLayout\s*" + Regex.Escape(name)), pdf);
    }

    [Fact]
    public void NothingSet_WritesNoneOfThem()
    {
        var pdf = Write(_ => { });

        Assert.DoesNotContain("/PageLayout", pdf);
        Assert.DoesNotContain("/OpenAction", pdf);
        Assert.DoesNotContain("/ViewerPreferences", pdf);
        Assert.DoesNotContain("/PageMode", pdf);
    }

    [Fact]
    public void ViewerPreferences_AreWrittenAsTheyAreSet()
    {
        var pdf = Write(o => o.Viewer = new PdfViewerOptions
        {
            DisplayDocTitle = true,
            HideToolbar = true,
            FitWindow = true,
            PrintScaling = PdfPrintScaling.None,
            Duplex = PdfDuplex.FlipLongEdge,
        });

        var preferences = Regex.Match(pdf, @"/ViewerPreferences.*?>>", RegexOptions.Singleline).Value;
        _ = preferences;
        Assert.Matches(@"/DisplayDocTitle\s+true", pdf);
        Assert.Matches(@"/HideToolbar\s+true", pdf);
        Assert.Matches(@"/FitWindow\s+true", pdf);
        Assert.Matches(@"/PrintScaling\s*/None", pdf);
        Assert.Matches(@"/Duplex\s*/DuplexFlipLongEdge", pdf);
        Assert.DoesNotContain("/HideMenubar", pdf);
        Assert.DoesNotContain("/CenterWindow", pdf);
        Assert.DoesNotContain("/Direction", pdf);
    }

    [Fact]
    public void ADocumentReadFromRightToLeft_SaysSoToTheViewer()
    {
        var pdf = Write(o => o.Viewer = new PdfViewerOptions { ReadsRightToLeft = true }, pages: 3);

        Assert.Contains("/ViewerPreferences", pdf);
        Assert.Matches(@"/Direction\s*/R2L", pdf);
    }

    [Theory]
    [InlineData(PdfOpenAction.FitPage, "/Fit")]
    [InlineData(PdfOpenAction.FitWidth, "/FitH null")]
    public void AnOpenDestination_PointsAtTheFirstPage(PdfOpenAction action, string fit)
    {
        var pdf = Write(o => o.OpenAction = action, pages: 2);

        // The catalog's /OpenAction is an array that starts with the object number of the first page.
        var open = Regex.Match(pdf, @"/OpenAction\s*\[\s*(\d+) 0 R\s*" + Regex.Escape(fit) + @"\s*\]");
        Assert.True(open.Success, "no destination array in the catalog");
        var firstPage = Regex.Match(pdf, @"/Kids\s*\[\s*(\d+) 0 R");
        Assert.Equal(firstPage.Groups[1].Value, open.Groups[1].Value);
    }

    private static string WriteWithDestination(Action<PdfComposerOptions> configure, int pageIndex, double topPoints)
    {
        var options = new PdfComposerOptions { CompressContentStreams = false };
        configure(options);
        using var composer = new PdfComposer(new PdfRenderContext(), options);
        for (var i = 0; i < 3; i++)
            composer.AddPage(200, 300);
        composer.SetOpenDestination(pageIndex, topPoints);

        using var stream = new MemoryStream();
        composer.Save(stream);
        return Encoding.Latin1.GetString(stream.ToArray());
    }

    private static string PageReference(string pdf, int index) =>
        Regex.Match(pdf, @"/Kids\s*\[((?:\s*\d+ 0 R)+)\s*\]").Groups[1].Value.Split('R', StringSplitOptions.RemoveEmptyEntries)[index].Trim().Split(' ')[0];

    [Fact]
    public void AnOpenDestination_OpensTheNamedPageAtItsPoint_AtTheViewersZoom()
    {
        var pdf = WriteWithDestination(_ => { }, pageIndex: 2, topPoints: 100);

        // /XYZ left top zoom: null keeps the viewer's left and zoom; the top counts up from the bottom of the 300 pt page.
        var open = Regex.Match(pdf, @"/OpenAction\s*\[\s*(\d+) 0 R\s*/XYZ null 200 null\s*\]");
        Assert.True(open.Success, "no /XYZ destination in the catalog");
        Assert.Equal(PageReference(pdf, 2), open.Groups[1].Value);
    }

    [Theory]
    [InlineData(PdfOpenAction.FitWidth, "/FitH 250")]
    [InlineData(PdfOpenAction.FitPage, "/Fit")]
    public void AnOpenDestination_KeepsTheFitTheOpenActionAsksFor(PdfOpenAction action, string view)
    {
        var pdf = WriteWithDestination(o => o.OpenAction = action, pageIndex: 1, topPoints: 50);

        var open = Regex.Match(pdf, @"/OpenAction\s*\[\s*(\d+) 0 R\s*" + Regex.Escape(view) + @"\s*\]");
        Assert.True(open.Success, "no destination with " + view);
        Assert.Equal(PageReference(pdf, 1), open.Groups[1].Value);
    }

    [Fact]
    public void AnOpenDestination_DoesNotReplaceThePrintDialog_AndAPageThatDoesNotExistIsIgnored()
    {
        var print = WriteWithDestination(o => o.OpenAction = PdfOpenAction.Print, pageIndex: 1, topPoints: 0);
        Assert.Matches(@"/N\s*/Print", print);

        var missing = WriteWithDestination(_ => { }, pageIndex: 7, topPoints: 0);
        Assert.DoesNotContain("/OpenAction", missing);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfComposer(new PdfRenderContext(), new PdfComposerOptions()).SetOpenDestination(-1, 0));
    }

    [Fact]
    public void PrintAsTheOpenAction_IsANamedAction()
    {
        var pdf = Write(o => o.OpenAction = PdfOpenAction.Print);

        Assert.Matches(@"/OpenAction\s*<<", pdf);
        Assert.Matches(@"/S\s*/Named", pdf);
        Assert.Matches(@"/N\s*/Print", pdf);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrintAsTheOpenAction_IsRefusedInAPdfAOrPdfXFile(bool pdfA)
    {
        var options = new PdfComposerOptions { OpenAction = PdfOpenAction.Print };
        if (pdfA)
            options.Conformance = PdfAConformance.PdfA2B;
        else
            options.XConformance = PdfXConformance.X4;

        var context = new PdfRenderContext();
        using var composer = new PdfComposer(context);

        Assert.Throws<InvalidOperationException>(() => composer.Configure(options));
    }
}

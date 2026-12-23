using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration;

public class RelaidOutRtlWordsTests
{
    // A word a layout put in visual order (reversed, mirrored) is measured again when its style changes: it has to be measured from the text it was made with, as a
    // word that was never laid out is, or the page that is laid out again is not the one a fresh load gives. An override puts the text of a word in that order; a word
    // of a right-to-left script keeps its text and has its glyphs turned round.
    [Theory]
    [InlineData("<bdo dir=rtl>hello-(wide) words</bdo>", true)]
    [InlineData("שלום עולם שלום", false)]
    public async Task MeasuringAWordAgainAfterItWasPutInVisualOrder_GivesTheWidthItHad(string content, bool isTextReversed)
    {
        var html = $"<html><body><div id=a style=\"font: 20px sans-serif; direction: rtl\">{content}</div></body></html>";
        List<double> before = [];
        List<double> after = [];
        await LayoutHarness.LayoutAsync(html, configureRenderContext: BundledFonts.PinSansSerifAsync, after: async (root, _, g) =>
        {
            var box = LayoutHarness.Descendants(root).First(b => b.Words.Count > 0 && b.Words.Any(w => w is CssRectWord { IsSpaces: false }));
            Assert.All(box.Words, w => Assert.Equal((isTextReversed, !isTextReversed), (w is CssRectWord word && word.Text != word.PreMirrorText, w is CssRectWord { DisplayOrderReversed: true })));
            before.AddRange(box.Words.Select(w => w.Width));

            box.ResetDerivedStyle();
            await box.MeasureWordsSize(g);
            after.AddRange(box.Words.Select(w => w.Width));
        });

        Assert.NotEmpty(before);
        Assert.Equal(before, after);
    }

    // A comma after a Latin word takes the direction of the line, so in a right-to-left one it stands at the left end of the word and its last letter ends the line:
    // the pair of the letter and the comma is not kerned, as it is where the comma follows the letter. The letter would otherwise stand off the edge of the line.
    [Theory]
    [InlineData("ltr", true)]
    [InlineData("rtl", false)]
    public async Task ALetterAndACommaAreKernedOnlyWhereTheyStandSideBySide(string direction, bool isKerned)
    {
        var html = $"<html><body><div style=\"font: 100px sans-serif; direction: {direction}\"><span>MAP,</span></div><div style=\"font: 100px sans-serif\"><span>MAP</span></div></body></html>";
        List<double> widths = [];
        await LayoutHarness.LayoutAsync(html, configureRenderContext: BundledFonts.PinSansSerifAsync, after: (root, _, g) =>
        {
            var words = LayoutHarness.Descendants(root).SelectMany(b => b.Words).OfType<CssRectWord>().Where(w => !w.IsSpaces).ToArray();
            var font = LayoutHarness.Descendants(root).First(b => b.Words.Count > 0).ActualFont;
            widths.AddRange([words.Where(w => w.Top == words[0].Top).Sum(w => w.Width), words[^1].Width, g.MeasureString(",", font).Width]);
            return Task.CompletedTask;
        });

        Assert.Equal(isKerned, widths[0] - widths[1] - widths[2] < -1);
        if (!isKerned) Assert.Equal(widths[1] + widths[2], widths[0], 0.001);
    }
}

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
}

using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>
/// An inline around a block is split at it (CSS 2.1 §9.2.1.1). The block is not: it was split as well where one of its own inlines held a block, and
/// was laid out as several blocks, each with the borders and margins of the whole.
/// </summary>
public class BlockInsideAnInlineStaysWholeTests
{
    [Theory]
    [InlineData("<section id='p'>one <i>two<div>three</div>four</i> five</section>")]
    [InlineData("<section id='p'>one <i>two<div>three</div>four</i> five</section><p>six</p>")]
    [InlineData("zero <section id='p'>one <i><div>three</div></i></section> six")]
    public async Task ItIsOneBox_AndLaidOutAsWithoutTheInline(string content)
    {
        var (inInline, _) = await LayoutAsync(Page($"<span>{content}</span>"));
        var (inBlock, _) = await LayoutAsync(Page($"<div>{content}</div>"));

        var paragraph = Assert.Single(Under(inInline), box => box.HtmlTag?.TryGetAttribute("id", "") == "p");
        var expected = FindById(inBlock, "p")!;
        Assert.Equal(expected.ActualBottom - expected.Location.Y, paragraph.ActualBottom - paragraph.Location.Y, 1);
    }

    // The call was put in the pieces the paragraph and the note had been split into, and the note stayed in the text.
    [Fact]
    public async Task ANoteOfParagraphs_LeavesTheTextOfEachParagraph()
    {
        const string paragraph = "<p>text<aside style='float: footnote'><p>note</p></aside> more</p>";
        var (_, container) = await LayoutAsync(Page($"<span>{paragraph}{paragraph}</span>"));

        Assert.Equal(2, container.FootnoteCalls.Count);
        Assert.DoesNotContain(Under(container.Root!).SelectMany(box => box.Words), word => word.Text == "note");
    }

    private static string Page(string body) => $"<!DOCTYPE html><style>p, section {{ border: 1pt solid; margin: 8pt 0 }}</style>{body}";

    private static IEnumerable<CssBox> Under(CssBox box) => box.Boxes.SelectMany(Under).Prepend(box);
}

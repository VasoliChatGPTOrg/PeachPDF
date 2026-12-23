using PeachPDF;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>
/// A box can be placed on a page that was emitted before layout came to the box: a fixed one, which is on every page, an absolutely positioned one, and a block
/// that a negative margin pulls up. That page has to be opened again for it, whatever the box is nested in, and a document that is laid out more than once (pages
/// with side margins of their own) has to end as one that is laid out once.
/// </summary>
public class BoxesPlacedOnEmittedPagesTests
{
    private const string EqualPages = "@page { size: 300pt 400pt; margin: 36pt }";

    // The width of a page depends on its side here, so the document is laid out again until every block has the width of the page it is on.
    private const string PagesWithSides = EqualPages
        + " @page :left { margin-left: 30pt; margin-right: 60pt } @page :right { margin-left: 60pt; margin-right: 40pt }";

    // Two of the ten tall blocks before the container fill a page, and a short one begins the sixth page, so the container stands below the top of that page.
    private const int PageOfTheContainer = 5;

    public static TheoryData<string, string> Containers
    {
        get
        {
            var containers = new TheoryData<string, string>();
            foreach (var pages in new[] { EqualPages, PagesWithSides })
            {
                containers.Add(pages, "<div>{0}</div>");
                containers.Add(pages, "<section><article><div>{0}</div></article></section>");
                containers.Add(pages, "<div style='display:flex'><div>{0}</div></div>");
                containers.Add(pages, "<div style='display:grid'><div>{0}</div></div>");
                containers.Add(pages, "<table><tr><td>{0}</td></tr></table>");
                containers.Add(pages, "<p>text <span style='display:inline-block'>{0}</span></p>");
                containers.Add(pages, "<div style='columns:2'>{0}</div>");
                containers.Add(pages, "<div style='columns:2'><div><div>{0}</div></div></div>");
            }

            return containers;
        }
    }

    [Theory]
    [MemberData(nameof(Containers))]
    public async Task FixedBox_IsOnEveryPage(string pages, string container)
    {
        var (marked, count) = await PagesOfTheMarkedBox(pages, container, "<div style='position:fixed;top:0;right:0'>marked</div>");

        Assert.Equal(Enumerable.Range(0, count), marked);
    }

    [Theory]
    [MemberData(nameof(Containers))]
    public async Task AbsolutelyPositionedBox_IsOnThePageItsContainingBlockBegins(string pages, string container)
    {
        var (marked, _) = await PagesOfTheMarkedBox(pages, container, "<div style='position:absolute;top:0;right:0'>marked</div>");

        Assert.Equal([0], marked);
    }

    [Theory]
    [MemberData(nameof(Containers))]
    public async Task BlockPulledUpByANegativeMargin_IsOnThePageBefore(string pages, string container)
    {
        var (marked, _) = await PagesOfTheMarkedBox(pages, container, "<div style='margin-top:-200pt'>marked</div>");

        Assert.Equal([PageOfTheContainer - 1], marked);
    }

    private static async Task<(List<int> Marked, int Pages)> PagesOfTheMarkedBox(string pages, string container, string box)
    {
        const string block = "<div style='height:160pt;break-inside:avoid'>text</div>";
        var before = string.Concat(Enumerable.Repeat(block, 2 * PageOfTheContainer)) + "<div style='height:60pt'>text</div>";
        var after = string.Concat(Enumerable.Repeat(block, 6));
        var html = $"<!DOCTYPE html><html><head><style>{pages} body, p {{ margin: 0; font: 10pt/12pt sans-serif }}</style></head><body>"
            + $"{before}{string.Format(container, $"<p>beginning</p>{box}<p>{string.Join(' ', Enumerable.Repeat("words", 40))}</p>")}{after}</body></html>";

        var (_, laidOut) = await PdfGeneratorLayoutHarness.LayoutAsync(html, new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);
        var fragmentainers = laidOut.FragmentTree!.Fragmentainers;

        Assert.Contains("beginning", WordsOf(fragmentainers[PageOfTheContainer].Root));

        return ([.. Enumerable.Range(0, fragmentainers.Count).Where(page => WordsOf(fragmentainers[page].Root).Contains("marked"))], fragmentainers.Count);
    }

    private static IEnumerable<string> WordsOf(BoxFragment fragment) =>
        fragment.Words.Select(word => word.Word.Text ?? string.Empty).Concat(fragment.Children.SelectMany(WordsOf));
}

using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>
/// The room a page keeps for its footnotes, decided while the page is filled (<c>HtmlContainerInt.FootnotePages.cs</c>). BookProof #689 and #418:
/// text was printed over the notes of 84 of 1,044 pages of a set of books, and of 26 of 124 pages in books whose chapters begin on a new page. The
/// document was laid out again as a whole until the rooms stopped changing, which they often did not do within the ten times it was given, and a page
/// reached by a forced break within a pass kept no room at all.
/// </summary>
public class FootnotePagesIntegrationTests
{
    private const string Words =
        "lorem ipsum dolor sit amet consectetur adipiscing elit sed do eiusmod tempor incididunt ut labore et dolore magna aliqua";

    [Theory]
    [InlineData(0, "p { margin: 0 }", "")]
    [InlineData(1, "p { margin: 0 0 7pt }", "")]
    [InlineData(2, "p { margin: 0 } hr { height: 30pt; margin: 8pt 0; border: 0 }", "<hr>")]
    [InlineData(3, "p { margin: 0; break-inside: avoid }", "")]
    [InlineData(4, "p { margin: 0 } h2 { font: 14pt/18pt sans-serif; margin: 10pt 0 4pt; break-after: avoid }", "<h2>Heading</h2>")]
    [InlineData(5, "p { margin: 0 } p:nth-of-type(7n) { break-before: page }", "")]
    [InlineData(6, "p { margin: 0 } p:nth-of-type(9n) { break-before: right }", "")]
    [InlineData(7, "p { margin: 0; orphans: 3; widows: 3 }", "<p>&nbsp;</p>")]
    public async Task NoLineOfThePageReachesIntoItsNotes(uint seed, string styles, string between)
    {
        var (_, container) = await LayoutAsync(Book(seed, styles, between, paragraphs: 90), pageWidth: 300, pageHeight: 400, margin: 30);

        AssertPagesAreInOrder(container);
        Assert.True(container.FragmentTree!.Fragmentainers.Count > 10);
        Assert.True(container.FootnoteLoopSettled);

        // Each page is laid out at most a few times; the document is not laid out again as a whole.
        Assert.Equal(1, container.FootnoteResolvePasses);
        Assert.InRange(container.FootnotePassReruns, 1, 2 * container.FragmentTree.Fragmentainers.Count);
    }

    // BookProof sets a note that is a block behind the word it belongs to, with a call of its own that shows nothing. The page of the note is the page of
    // that word, also where its line is the first of the page and begins a rounding error above it.
    [Theory]
    [InlineData(11, "")]
    [InlineData(11, "p > span { display: block } p > span::footnote-call { content: counter(footnote); font-size: 0 }")]
    [InlineData(12, "p > span { display: block } p > span::footnote-call { content: counter(footnote); font-size: 0 }")]
    [InlineData(13, "p > span { display: block } p > span::footnote-call { content: counter(footnote); font-size: 0 }")]
    [InlineData(14, "p > span { display: block } p > span::footnote-call { content: counter(footnote); font-size: 0 }")]
    public async Task ANoteStandsOnThePageOfItsCall(uint seed, string styles)
    {
        var (_, container) = await LayoutAsync(
            Book(seed, "p { margin: 0 } " + styles, "", paragraphs: 60), pageWidth: 300, pageHeight: 400, margin: 30);

        var calls = container.FootnoteCalls.GroupBy(call => container.SlotStartingAt(LineOf(call).LineTop)).ToDictionary(page => page.Key, page => page.Count());
        var notes = container.FragmentTree!.Fragmentainers.Where(page => page.FootnoteAreas is { Count: > 0 })
            .ToDictionary(page => page.SlotIndex, page => page.FootnoteAreas!.Sum(area => area.Bodies.Count));

        Assert.True(calls.Count > 5);
        Assert.Equal(calls.OrderBy(page => page.Key), notes.OrderBy(page => page.Key));
    }

    // The text before and after a block that floats to the note area is one run again, and the call used to be put behind all of it: the note then stood on
    // the page the paragraph ends on.
    [Fact]
    public async Task TheCallOfABlock_StandsWhereTheBlockStood()
    {
        var (_, container) = await LayoutAsync("<p>before <span style='display: block; float: footnote'>note</span> after the note</p>");

        var call = Assert.Single(container.FootnoteCalls);
        var line = LineOf(call).Words.Select(word => word.OwnerBox == call ? "[call]" : word.Text!.Trim()).Where(word => word.Length > 0);

        Assert.Equal(["before", "[call]", "after", "the", "note"], line);
    }

    // The last row of the area used to be counted twice, which left the height of one note blank under the notes.
    [Fact]
    public async Task TheAreaIsAsTallAsItsNotes()
    {
        const string note = "<span style='float: footnote; font: 10pt/12pt sans-serif'>note</span>";
        var (_, container) = await LayoutAsync(
            $"<style>body {{ margin: 0; font: 10pt/12pt sans-serif }}</style><p>One{note} two{note}</p>", pageWidth: 300, pageHeight: 400, margin: 30);

        var (first, last) = (container.FootnoteCalls[0].Body, container.FootnoteCalls[^1].Body);
        Assert.True(last.Location.Y > first.ActualBottom - 0.01);
        Assert.Equal(FootnoteAreaRule.Ua.ChromeHeight + last.ActualBottom - first.Location.Y, container.FootnoteAreaHeightsBySlot[0], 0.01);
    }

    // A paragraph that leaves too few lines at the foot of a page moves to the next one whole. When that page was then run again for its notes, the pass
    // went on from the line it had recorded, and the last line of the paragraph was printed over the first.
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(12)]
    public async Task AParagraphMovedToThePageThatIsRunAgain_KeepsItsLinesApart(uint seed)
    {
        var (_, container) = await LayoutAsync(
            Book(seed, "p { margin: 0; orphans: 2; widows: 2 }", "<p>&nbsp;</p>", paragraphs: 120), pageWidth: 300, pageHeight: 400, margin: 30);

        AssertPagesAreInOrder(container);
    }

    // What stands beside the note is too tall on every page: the call must not be moved on for ever.
    [Fact]
    public async Task ACallThatNoPageHasRoomFor_DoesNotMoveOnForEver()
    {
        var (_, container) = await LayoutAsync(
            "<style>body { margin: 0; font: 10pt/12pt sans-serif }</style><p>Before</p>"
            + "<div style='break-inside: avoid; height: 335pt'>Tall<span style='float: footnote'>a note</span></div><p>After</p>",
            pageWidth: 300, pageHeight: 400, margin: 30);

        Assert.InRange(container.FragmentTree!.Fragmentainers.Count, 2, 5);
    }

    [Fact]
    public async Task NumbersGoOnFromPageToPage_WhereNoPageResetsThem()
    {
        var (_, container) = await LayoutAsync(
            Book(3, "@page { counter-reset: none } @page :first { counter-reset: footnote } p { margin: 0 }", "", paragraphs: 60),
            pageWidth: 300, pageHeight: 400, margin: 30);

        Assert.Equal(Enumerable.Range(1, container.FootnoteCalls.Count), container.FootnoteCalls.Select(call => call.Number));
    }

    private static string Book(uint seed, string styles, string between, int paragraphs)
    {
        var words = Words.Split(' ');
        var html = new StringBuilder("<!DOCTYPE html><html><head><style>body { margin: 0; font: 11pt/15.5pt sans-serif } ")
            .Append(styles).Append("</style></head><body>");

        for (var i = 0; i < paragraphs; i++)
        {
            var count = 12 + Next(45);
            var noted = Next(3) == 0 ? Next(count) : -1;
            if (i % 3 == 0) html.Append(between);
            html.Append("<p>");

            for (var w = 0; w < count; w++)
            {
                html.Append(words[Next(words.Length)]);
                if (w == noted) html.Append("<span style='float: footnote; font: 10pt/13pt sans-serif'>A note at the foot of the page</span>");
                html.Append(' ');
            }

            html.Append("</p>");
        }

        return html.Append("</body></html>").ToString();

        int Next(int below)
        {
            seed = seed * 1664525u + 1013904223u;
            return (int)(seed >> 16) % below;
        }
    }

    // Every line begins where the one before it ended or later, and ends above the notes of its page.
    private static void AssertPagesAreInOrder(HtmlContainerInt container)
    {
        var previousBottom = double.MinValue;
        var notesTops = container.FragmentTree!.Fragmentainers.Where(page => page.FootnoteAreas is { Count: > 0 })
            .ToDictionary(page => page.SlotIndex, page => page.LocalOriginY + page.FootnoteAreas!.Min(area => area.DividerRect.Y));

        foreach (var line in LinesOf(container.Root!))
        {
            var top = line.LineTop;
            var bottom = line.Words.Max(word => word.Bottom);
            var slot = container.SlotStartingAt(top);
            var notesTop = notesTops.GetValueOrDefault(slot, container.PageBottomOf(slot));

            Assert.True(top >= previousBottom - 1.5, $"page {slot + 1}: the line at {top} begins above the end of the one before it, {previousBottom}");
            Assert.True(bottom <= notesTop + 0.5, $"page {slot + 1}: a line ends at {bottom}, the notes begin at {notesTop}");
            previousBottom = bottom;
        }
    }

    private static CssLineBox LineOf(CssBox call)
    {
        for (var box = call.ParentBox; box is not null; box = box.ParentBox)
        {
            var line = box.LineBoxes.FirstOrDefault(candidate => candidate.Words.Any(word => word.OwnerBox == call));
            if (line is not null) return line;
        }

        throw new InvalidOperationException("The call is in no line.");
    }

    private static IEnumerable<CssLineBox> LinesOf(CssBox box) =>
        box.LineBoxes.Where(line => line.Words.Count > 0).Concat(box.Boxes.SelectMany(LinesOf));
}

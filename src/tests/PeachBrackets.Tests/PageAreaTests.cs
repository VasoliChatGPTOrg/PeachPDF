using PeachDrawing.Core;

namespace PeachBrackets.Tests;

/// <summary><see cref="DocumentPage.PageArea"/>: where each page's content is laid out, inside its own margins, border and padding.</summary>
public class PageAreaTests
{
    [Fact]
    public async Task EveryPageStatesItsOwnArea()
    {
        const string html = """
            <!DOCTYPE html><style>* { font-family: TestSans }
            @page { size: 200pt 300pt; margin: 10pt 20pt 30pt 40pt }
            @page :left { margin-left: 25pt; border-left: 2pt solid black; padding-top: 4pt }
            @page wide { size: 400pt 300pt }
            body { margin: 0 } p { margin: 0 } p + p { break-before: page } .wide { page: wide }
            </style><p>one</p><p>two</p><p class="wide">three</p>
            """;
        var (_, document) = await TestDocument.LoadAsync(html, new HtmlDocumentOptions { RecordTextRuns = true });

        Assert.Equal(3, document.Pages.Count);
        Near(new Rect(40, 10, 140, 260), document.Pages[0].PageArea);
        Near(new Rect(27, 14, 153, 256), document.Pages[1].PageArea);
        Near(new Rect(40, 10, 340, 260), document.Pages[2].PageArea);

        // The first line of each page starts at the area's corner.
        foreach (var page in document.Pages)
        {
            var run = document.GetTextRuns(page.Index)[0];
            Assert.Equal(page.PageArea.X, run.Bounds.X, 0.01);
        }
    }

    private static void Near(Rect expected, Rect actual)
    {
        Assert.Equal(expected.X, actual.X, 0.01);
        Assert.Equal(expected.Y, actual.Y, 0.01);
        Assert.Equal(expected.Width, actual.Width, 0.01);
        Assert.Equal(expected.Height, actual.Height, 0.01);
    }
}

using PeachBrackets.Html.Fragments;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    // The number of the page a link leads to is known once the pages are, and the document is laid out again with it. That layout began with the room the
    // one before had kept for footnotes and filled the pages differently, so the numbers of a book could be those of a layout that was not the last.
    public class PageNumbersBesideFootnotesTests
    {
        [Theory]
        [InlineData(3, 11, 45)]
        [InlineData(6, 9, 34)]
        [InlineData(8, 11, 34)]
        public async Task TargetCounter_NamesThePageTheChapterIsOn(int before, int after, int inEachParagraph)
        {
            var wrong = new List<string>();
            const string note = "words at the foot of the page words at the foot of the page";
            var paragraphs = string.Concat(Enumerable.Repeat($"<p>{Words(inEachParagraph)}</p>", 7));

            for (var above = 180; above < 230; above++)
            {
                var pages = await Pages($"<div style='height: {above}pt'>first</div><p>{Words(before)}<span class='note'>{note}</span>{Words(after)}</p>" + paragraphs);
                var texts = pages.Select(page => Under(page.Root).SelectMany(part => part.Words).Select(word => word.Word.Text!).ToList()).ToList();

                if (texts[0][^1] != $"{texts.Count}") wrong.Add($"{above}: the chapter is on page {texts.Count}, not {texts[0][^1]}");
            }

            Assert.Empty(wrong);
        }

        private static async Task<IReadOnlyList<FragmentainerFragment>> Pages(string chapter) =>
            (await LayoutAsync("<!DOCTYPE html><style>* { font: 10pt serif } body { margin: 0 } p { margin: 0 0 5.5pt; line-height: 1.4; orphans: 3; widows: 3 } h1 { margin: 0 }"
                + " .note { float: footnote } a::after { content: target-counter(attr(href), page) } .page { break-before: page }</style>"
                + "<div>page <a href='#next'></a></div><div class='page'>" + chapter + "</div><h1 id='next' class='page'>next</h1>",
                pageWidth: 236, pageHeight: 366, margin: 30)).Container.FragmentTree!.Fragmentainers;

        private static string Words(int count) => string.Concat(Enumerable.Repeat("word of a book, ", count));

        private static IEnumerable<BoxFragment> Under(BoxFragment fragment) => fragment.Children.SelectMany(Under).Prepend(fragment);
    }
}

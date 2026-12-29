using PeachBrackets.Html;
using PeachBrackets.Html.Fragments;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    // A line stays on a page where its text fits, so the space below the text can reach past the foot of the page. That is not the box being on the
    // next page: a forced break behind it went one page too far, and the number of the page between was missing.
    public class TextEndingAtThePageFootTests
    {
        [Theory]
        [InlineData("normal", "")]
        [InlineData("1.5", "")]
        [InlineData("3", "")]
        [InlineData("3", "position: relative; top: 9pt")]
        public async Task AForcedBreakBehindIt_GoesToTheNextPage(string lineHeight, string paragraph)
        {
            for (var above = 270.0; above < 345; above += 0.25)
            {
                var pages = await Pages($"<div style='height: {above}pt'>first</div><section><p style='margin: 0; line-height: {lineHeight}; {paragraph}'>end</p></section>"
                    + "<h1 style='break-before: page'>next</h1>");

                Assert.Equal(Enumerable.Range(0, pages.Count), pages.Select(page => page.SlotIndex));
                Assert.Equal(["next"], TextOf(pages[^1]));
            }
        }

        [Fact]
        public async Task TheParagraphBehindIt_BeginsAtTheTopOfTheNextPage()
        {
            for (var above = 270.0; above < 345; above += 0.25)
            {
                var pages = await Pages($"<div style='height: {above}pt'>first</div><p style='margin: 0; line-height: 3'>end</p><p style='margin: 0; line-height: 3'>next</p>");
                var onItsOwn = await Pages("<p style='margin: 0; line-height: 3'>next</p>");

                if (TextOf(pages[^1]) is ["next"])
                    Assert.Equal(Words(onItsOwn[0]).Single().Rect.Top, Words(pages[^1]).Single().Rect.Top, 1);
            }
        }

        private static async Task<IReadOnlyList<FragmentainerFragment>> Pages(string html) =>
            (await LayoutAsync("<!DOCTYPE html><style>* { font: 10pt serif } body { margin: 0 }</style>" + html, pageWidth: 260, pageHeight: 400, margin: 30))
            .Container.FragmentTree!.Fragmentainers;

        private static List<string> TextOf(FragmentainerFragment page) => [.. Words(page).Select(word => word.Word.Text!)];

        private static IEnumerable<TextFragment> Words(FragmentainerFragment page) => Under(page.Root).SelectMany(part => part.Words);

        private static IEnumerable<BoxFragment> Under(BoxFragment fragment) => fragment.Children.SelectMany(Under).Prepend(fragment);
    }
}

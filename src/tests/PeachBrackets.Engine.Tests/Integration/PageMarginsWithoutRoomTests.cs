using System;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Fragments;
using PeachPDF;
using PeachPDF.Tests.TestSupport;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// Page margins that leave no room between them. The PDF had no page at all, so the whole document was lost. The margins of the direction that has no room are dropped, as if they were
    /// not stated; Chromium drops all four, and it is the other direction that differs here. CSS Paged Media 3 section 3 leaves an area of no size to the user agent.
    /// </summary>
    public class PageMarginsWithoutRoomTests
    {
        /// <summary>From the top of a line of 20pt to the letters of 10pt in it.</summary>
        private const double AboveTheLetters = 4;

        [Theory]
        [InlineData("margin: 2000pt", 0, 0)]
        [InlineData("margin: 150pt", 0, 0)]
        [InlineData("margin: 60%", 0, 0)]
        [InlineData("margin: 100pt 20pt", 20, 0)]       // exactly as high as the sheet
        [InlineData("margin: 20pt 150pt", 0, 20)]
        [InlineData("margin: 20pt 20pt 20pt 400pt", 0, 20)]
        [InlineData("margin: 170pt 20pt 40pt", 20, 0)]
        [InlineData("margin: 30pt 50pt", 50, 30)]       // room enough: as stated
        public async Task TheTextIsPrinted_OnTheWholeSheetInThatDirection(string margins, double left, double top)
        {
            var words = await WordsOf($"@page {{ size: 300pt 200pt; {margins} }}", "<p>w1_1</p>");

            var (page, x, y) = Assert.Single(words);
            Assert.Equal((0, left, top + AboveTheLetters), (page, x, y));
        }

        // A page rule for some pages falls back to the margins of the others first.
        [Fact]
        public async Task ARuleForTheFirstPage_FallsBackToTheMarginsOfTheOthers()
        {
            var words = await WordsOf("@page { size: 300pt 200pt; margin: 20pt 30pt } @page :first { margin: 20pt 400pt } p { break-after: page }", "<p>w1_1</p><p>w1_2</p>");

            Assert.Equal([(0, 30d, 20d + AboveTheLetters), (1, 30d, 20d + AboveTheLetters)], words);
        }

        private static async Task<(int Page, double X, double Y)[]> WordsOf(string css, string body)
        {
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                $"<!DOCTYPE html><html><head><style>{css} body, p {{ margin: 0; font: 10pt/20pt Arial }}</style></head><body>{body}</body></html>", new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            return [.. container.FragmentTree!.Fragmentainers.SelectMany((page, index) =>
                All(page.Root).SelectMany(box => box.Words).Where(word => word.Word.Text is { Length: > 0 }).Select(word => (index, Math.Round(word.Rect.X), Math.Round(word.Rect.Y))))];
        }

        private static System.Collections.Generic.IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

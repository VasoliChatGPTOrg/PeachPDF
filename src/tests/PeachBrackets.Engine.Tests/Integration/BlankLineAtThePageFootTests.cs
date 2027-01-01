using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Fragments;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A <c>br</c> ends the line it is on, and one with nothing after it opens no other (CSS 2.1 section 9.4.2: a line box that holds nothing takes no room). What was compared is the page each word is on in Chromium's
    /// print. Protects the last line of a page that ends in a <c>br</c>, which went to the next page although it fitted, and blank pages made by a <c>br</c> in vertical text.
    /// </summary>
    public class BlankLineAtThePageFootTests
    {
        // Ten lines of 16pt fit a page.
        [Theory]
        [InlineData("<div style='height:144pt'>k</div><div>x<br></div><div>q</div>", "k x|q")]
        [InlineData("<div style='height:144pt'>k</div><div><br></div><div>q</div>", "k|q")]
        [InlineData("<div style='height:128pt'>k</div><div>x<br><br></div><div>q</div>", "k x|q")]
        [InlineData("<div style='height:128pt'>k</div><div>x<br>y<br></div><div>q</div>", "k x y|q")]
        [InlineData("<div style='height:160pt'>k</div><div>x<br></div><div>q</div>", "k|x q")]
        [InlineData("<div style='height:144pt'>k</div><div>x<b><br></b></div><div>q</div>", "k x|q")]
        public async Task TheLineStaysOnThePageItFits(string body, string pages) => Assert.Equal(pages, await PagesOf("", body));

        [Theory]
        [InlineData("<div style='width:144pt'>k</div><div>x<br></div>", "k x")]
        [InlineData("<div style='width:112pt'>k</div><div>x<br><br>y</div><div>q</div>", "k x y|q")]
        [InlineData("<div style='width:128pt'>k</div><div style='break-inside:avoid'>x<br><br>y<br></div>", "k|x y")]
        public async Task NoPageIsAddedInVerticalText(string body, string pages) => Assert.Equal(pages, await PagesOf("writing-mode:vertical-rl", body));

        private static async Task<string> PagesOf(string style, string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(
                $"<!DOCTYPE html><html><body style='margin:0;font:12pt/16pt Arial;{style}'>{body}</body></html>", pageWidth: 200, pageHeight: 200);

            return string.Join('|', container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', WordsOf(page.Root))));
        }

        private static IEnumerable<string> WordsOf(BoxFragment fragment) =>
            fragment.Words.Select(word => word.Word.Text?.Trim()).OfType<string>().Where(text => text.Length > 0).Concat(fragment.Children.SelectMany(WordsOf));
    }
}

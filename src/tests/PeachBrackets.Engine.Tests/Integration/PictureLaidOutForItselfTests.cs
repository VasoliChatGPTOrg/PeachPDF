using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A picture that is a block (a float, <c>display: block</c>) is the box its one line is in. The <c>text-indent</c> it inherits is for lines of text, and its margins are
    /// outside of that line. The picture of a float in an indented paragraph was drawn as far to the right as the paragraph is indented, over the text beside it, and lower
    /// than its box by its top margin.
    /// </summary>
    public class PictureLaidOutForItselfTests
    {
        private const string Svg = "<svg xmlns='http://www.w3.org/2000/svg' width='80' height='60' style='{0}'><rect width='80' height='60' fill='#cde'/></svg>";
        private const string Img = "<img alt='' width='80' height='60' style='{0}' src='data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAoAAAAKCAIAAAACUFjqAAAAEklEQVR4nGP4z8CABzGMSjNgCRYAt8pjnQuW8k0AAAAASUVORK5CYII='>";

        [Theory]
        [InlineData(Img, "float: left; margin: 10pt 8pt 4pt 6pt", 26, 30)]
        [InlineData(Svg, "float: left; margin: 10pt 8pt 4pt 6pt", 26, 30)]
        [InlineData(Img, "float: left; margin: 2pt 8pt 4pt 0; vertical-align: middle", 20, 22)]
        // The word is as tall as the picture with its border and padding, so it begins where they do (it was 5pt lower, and so was the drawing); its left edge is the picture's own.
        [InlineData(Img, "float: left; margin: 10pt 8pt 4pt 6pt; border: 3pt solid; padding: 2pt", 31, 30)]
        [InlineData(Img, "float: right; margin: 10pt 0 4pt 6pt", 220, 30)]
        [InlineData(Img, "display: block; margin: 5pt 0", 20, 25)]
        [InlineData(Svg, "display: block; margin: 0", 20, 20)]
        public async Task APictureInAnIndentedBlock_IsWhereItsBoxIs(string picture, string style, double left, double top)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='text-indent: 16pt; font: 10pt/14pt serif'>{string.Format(System.Globalization.CultureInfo.InvariantCulture, picture, style)}some text beside the picture</div>"),
                pageWidth: 300, pageHeight: 200, margin: 20);

            var word = All(Assert.Single(container.FragmentTree!.Fragmentainers).Root).SelectMany(fragment => fragment.Words).Single(word => word.Word.IsImage);

            Assert.Equal(left, word.Rect.X, 0.1);
            Assert.Equal(top, word.Rect.Y, 0.1);
        }

        [Fact]
        public async Task APictureAmongTheWordsOfAnIndentedLine_IsIndentedWithThem()
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='text-indent: 16pt; font: 10pt/14pt serif'>{string.Format(System.Globalization.CultureInfo.InvariantCulture, Img, "")} text</div>"), pageWidth: 300, pageHeight: 200, margin: 20);

            Assert.Equal(36, All(container.FragmentTree!.Fragmentainers[0].Root).SelectMany(fragment => fragment.Words).Single(word => word.Word.IsImage).Rect.X, 0.1);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

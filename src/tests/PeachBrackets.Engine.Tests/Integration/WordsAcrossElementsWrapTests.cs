using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The boundary of an inline element is no place a line may end (css-text-3 section 5.1), so what is written without a space goes to the next line as a whole:
    /// the comma of <c>&lt;i>word&lt;/i>,</c>, the word after a generated quotation mark, a word that is only partly emphasized. The first part was left on
    /// the line and the rest ran past its end. The expected lines are those of Chromium.
    /// </summary>
    public class WordsAcrossElementsWrapTests
    {
        private const string Image = "<img src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7' style='width:22px;height:10px'>";

        [Theory]
        [InlineData(224, "<i>mmmmm</i>, gggg", "aaaa bbbb cccc dddd|mmmmm , gggg")]
        [InlineData(230, "<i>mmmmm</i>, gggg", "aaaa bbbb cccc dddd mmmmm ,|gggg")]
        [InlineData(200, "<b>e</b>mmmmm gggg", "aaaa bbbb cccc dddd|e mmmmm gggg")]
        [InlineData(200, "e<b>mmmmm</b> gggg", "aaaa bbbb cccc dddd|e mmmmm gggg")]
        [InlineData(200, "<q>mmmmm gggg</q>", "aaaa bbbb cccc dddd|“ mmmmm gggg ”")]
        [InlineData(200, "<b><i>e</i></b>mmmmm gggg", "aaaa bbbb cccc dddd|e mmmmm gggg")]
        [InlineData(200, "<b>e<a id=x></a></b><u></u>mmmmm gggg", "aaaa bbbb cccc dddd|e mmmmm gggg")]
        [InlineData(200, "<b>e</b><b style='float:right'>x</b>mmmmm gggg", "aaaa bbbb cccc dddd|e mmmmm gggg")]
        [InlineData(200, "<b>e<i> </i></b>mmmmm gggg", "aaaa bbbb cccc dddd e|mmmmm gggg")]
        [InlineData(200, "e<b style='padding:0 20px'>m</b>gggg", "aaaa bbbb cccc dddd|e m gggg")]
        [InlineData(200, "<b style='white-space:nowrap'>e e</b>mmmmm gggg", "aaaa bbbb cccc dddd|e e mmmmm gggg")]
        [InlineData(200, "ee<b style='white-space:nowrap'>m m</b>mm gggg", "aaaa bbbb cccc dddd|ee m m mm gggg")]
        // The hyphenation points of the parts are places a line may end.
        [InlineData(200, "(<b>mm&shy;mm</b> gggg", "aaaa bbbb cccc dddd ( mm-|mm gggg")]
        [InlineData(200, "m&shy;m<b>mmmm</b> gggg", "aaaa bbbb cccc dddd m-|m mmmm gggg")]
        // So is an atomic inline, which the text after it does not hold back.
        [InlineData(190, "(" + Image + " gggg", "aaaa bbbb cccc dddd (|gggg")]
        public async Task WhatIsWrittenTogether_GoesToTheNextLineTogether(int width, string html, string lines)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id=a style='font:14px/20px DejaVu Serif,serif;width:{width}px'>aaaa bbbb cccc dddd {html}</div>"), pageWidth: 400, pageHeight: 400);

            Assert.Equal(lines, string.Join('|', LayoutHarness.FindById(root, "a")!.LineBoxes
                .Select(line => string.Join(' ', line.Words.Select(word => word.Text).Where(text => !string.IsNullOrEmpty(text))))));
        }

        /// <summary>A part of a word in a larger font on the first line counts with the width it has there.</summary>
        [Fact]
        public async Task TheFirstLineStyle_CountsForThePartsToo()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>#a::first-line{letter-spacing:4px}</style><div id=a style='font:14px/20px DejaVu Serif,serif;width:200px'>aaaa bbbb <i>cc</i>ccc dddd</div>"), pageWidth: 400, pageHeight: 400);

            var box = LayoutHarness.FindById(root, "a")!;
            Assert.All(box.LineBoxes, line => Assert.All(line.Words, word => Assert.True(word.Right <= box.ClientRight + 0.1, word.Text)));
        }
    }
}

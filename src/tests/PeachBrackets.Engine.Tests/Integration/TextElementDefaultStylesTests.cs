using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The looks the HTML Standard's rendering section gives elements inside text (15.3.4) and field sets (15.3.13), and the quotation marks of <c>q</c>. A highlighted word printed
    /// as plain text, and a quotation had « » in every language.
    /// </summary>
    public class TextElementDefaultStylesTests
    {
        [Fact]
        public async Task MarkedTextIsBlackOnYellow()
        {
            var (root, _) = await LayoutAsync(Wrap("<p style='color:red'>a <mark id=e>b</mark></p>"));

            var mark = FindById(root, "e")!;
            Assert.Equal((255, 255, 0), (mark.ActualBackgroundColor.R, mark.ActualBackgroundColor.G, mark.ActualBackgroundColor.B));
            Assert.Equal((0, 0, 0), (mark.ActualColor.R, mark.ActualColor.G, mark.ActualColor.B));
        }

        [Theory]
        [InlineData("<abbr id=e title=x>b</abbr>", true)]
        [InlineData("<acronym id=e title=x>b</acronym>", true)]
        [InlineData("<abbr id=e>b</abbr>", false)]
        public async Task AnAbbreviationWithATitleIsUnderlinedWithDots(string html, bool underlined)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p>a {html}</p>"));

            var abbreviation = FindById(root, "e")!;
            Assert.Equal(underlined, abbreviation.TextDecorationLine.Contains("underline"));
            Assert.Equal(underlined, abbreviation.TextDecorationStyle.ToString() == "dotted");
        }

        [Fact]
        public async Task ADefiningTermIsItalic()
        {
            var (root, _) = await LayoutAsync(Wrap("<p>a <dfn id=e>b</dfn></p>"));

            Assert.Equal("italic", FindById(root, "e")!.FontStyle);
        }

        [Theory]
        [InlineData("listing")]
        [InlineData("xmp")]
        public async Task ObsoletePreformattedElementsKeepTheirLines(string tag)
        {
            var (root, _) = await LayoutAsync(Wrap($"<{tag} id=e>one\ntwo</{tag}>"));

            var words = Descendants(FindById(root, "e")!).SelectMany(b => b.Words).Where(w => w.Text is "one" or "two").ToList();
            Assert.Equal(2, words.Count);
            Assert.True(words[1].Top > words[0].Top + 5);
        }

        [Fact]
        public async Task AFieldSetHasABorderAndPadding()
        {
            var (root, _) = await LayoutAsync(Wrap("<div style='font-size:12pt'><fieldset id=e>x</fieldset></div>"));

            var fieldSet = FindById(root, "e")!;
            Assert.Equal(1.5, fieldSet.ActualBorderTopWidth, 2);
            Assert.Equal(9, fieldSet.ActualPaddingLeft, 2);
            Assert.Equal(1.5, fieldSet.ActualMarginLeft, 2);
        }

        // css-content-3 section 3 (quotes: auto): the marks of the content language. Those of Serbian are „ ” and ’ ’.
        [Theory]
        [InlineData("sr", "„a ’b’”")]
        [InlineData("sr-Latn-RS", "„a ’b’”")]
        [InlineData("hr", "„a ‚b‘“")]
        [InlineData("de-CH", "„a ‚b‘“")]
        [InlineData("fr", "«a «b»»")]
        [InlineData("fr-CH", "«a ‹b›»")]
        [InlineData("pt-BR", "“a ‘b’”")]
        [InlineData("pt-PT", "«a “b”»")]
        [InlineData("zh-Hant-TW", "「a 『b』」")]
        [InlineData("EN-GB", "“a ‘b’”")]
        [InlineData("xx", "“a ‘b’”")]
        public async Task AQuotationHasTheMarksOfItsLanguage(string language, string expected)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p lang={language}><q id=e>a <q>b</q></q></p>"));

            Assert.Equal(expected, Text(FindById(root, "e")!));
        }

        [Theory]
        [InlineData("q{quotes:'<' '>'}", "<a <b>>")]
        [InlineData("p{quotes:'<' '>'}q{quotes:auto}", "„a ’b’”")]
        [InlineData("q{quotes:none}", "a b")]
        public async Task AStyleSheetSetsTheMarksOrGivesThemBackToTheLanguage(string css, string expected)
        {
            var (root, _) = await LayoutAsync(Wrap($"<style>{css}</style><p lang=sr><q id=e>a <q>b</q></q></p>"));

            Assert.Equal(expected, Text(FindById(root, "e")!));
        }

        private static string Text(CssBox box) => string.Concat(Descendants(box).Select(b => b.Text));
    }
}

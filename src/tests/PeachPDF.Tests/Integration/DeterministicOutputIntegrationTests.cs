using PeachPDF.Tests.TestSupport;
using System.Text;
using System.Text.RegularExpressions;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// <see cref="PdfGenerateConfig.Deterministic"/>: the same HTML rendered twice gives the same bytes, with links, a footnote, an outline
    /// and an embedded font in the file; without it the file identifier is drawn at random as before.
    /// </summary>
    public class DeterministicOutputIntegrationTests
    {
        private static string Html =>
            "<html lang=\"sr\"><head><title>Probni dokument</title><style>" + BundledFonts.FontFaceRule(BundledFonts.Ttf, "DeterministicSans", "font/truetype")
            + " body { font: 12px DeterministicSans } .fn { float: footnote }</style></head><body>"
            + "<h1 id=\"top\">Naslov</h1>"
            + "<p id=\"p1\">Prvi pasus sa fusnotom<span class=\"fn\">Tekst fusnote.</span> i <a href=\"https://example.org/\">vezom</a>.</p>"
            + "<p><a href=\"#top\">Nazad na vrh</a></p>"
            + "<p style=\"filter: blur(1px)\">Zamućen tekst.</p>"
            + "</body></html>";

        private static async Task<byte[]> RenderAsync(bool deterministic, bool tagged = false)
        {
            var config = new PdfGenerateConfig { PageSize = PageSize.A5, Deterministic = deterministic, EnableTaggedPdf = tagged };
            var document = await new PdfGenerator().GeneratePdf(Html, config);
            using var stream = new MemoryStream();
            document.Save(stream);
            return stream.ToArray();
        }

        private static string Identifier(byte[] pdf) => Regex.Match(Encoding.Latin1.GetString(pdf), @"/ID\s*\[\s*<([0-9A-Fa-f]{32})>").Groups[1].Value;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TheSameHtml_IsRenderedToTheSameBytes(bool tagged)
        {
            var first = await RenderAsync(deterministic: true, tagged);
            var second = await RenderAsync(deterministic: true, tagged);

            Assert.Equal(first, second);
            var text = Encoding.Latin1.GetString(first);
            Assert.Contains("/URI(https://example.org/)", text);
            Assert.Matches(@"/BaseFont\s*/[A-Z]{6}\+", text);
            Assert.DoesNotContain("/CreationDate", text);
        }

        [Fact]
        public async Task WithoutTheOption_TheFileIdentifierIsDrawnAtRandom()
        {
            var first = await RenderAsync(deterministic: false);
            var second = await RenderAsync(deterministic: false);

            Assert.NotEmpty(Identifier(first));
            Assert.NotEqual(Identifier(first), Identifier(second));
        }
    }
}

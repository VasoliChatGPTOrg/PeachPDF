using System.Text.RegularExpressions;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// A page on which the text of a block runs over the block after it is painted in two sweeps, the backgrounds first (CSS 2.1 Appendix E). In the file that must
    /// leave the tags of the text whole, and a background that needs transparency must still be flattened where the document forbids it.
    /// </summary>
    public class TextOverTheNextBlockPdfTests
    {
        private const string Overflowing =
            "<style>p,div{margin:0}</style><h1 style='height:5pt;background:#fcc'>Heading over two lines<br>of text</h1><p style='background:{0}'>Next</p>"
            + "<ul style='height:5pt;background:#eee'><li>one</li><li>two</li></ul><table style='background:#cfc'><tr><th>a</th><td>b</td></tr></table>";

        private static async Task<string> ContentAsync(string background, PdfGenerateConfig config)
        {
            config.PageSize = PageSize.A4;
            var file = (await new PdfGenerator().GeneratePdf("<!DOCTYPE html><html lang='en'><title>t</title><body>" + Overflowing.Replace("{0}", background) + "</body></html>", config)).Inspect();
            return file.ContentText(file.Pages[0]);
        }

        [Fact]
        public async Task TheTagsAreClosedAndNothingIsOutsideThem()
        {
            var content = await ContentAsync("#ccf", new PdfGenerateConfig { EnableTaggedPdf = true });

            var depth = 0;
            foreach (Match marker in Regex.Matches(content, @"\b(BDC|BMC|EMC)\b"))
            {
                depth += marker.Value == "EMC" ? -1 : 1;
                Assert.InRange(depth, 0, 1);
            }

            Assert.Equal(0, depth);
            Assert.DoesNotMatch(@"\b(f|S|Tj|TJ|Do|sh)\s", Regex.Replace(content, @"(?s)/\w+\s*(<<[^>]*>>\s*BDC|BMC).*?\bEMC", ""));

            // All four backgrounds are in the first artifact, before the first text.
            var backgrounds = content[..content.IndexOf("BDC", StringComparison.Ordinal)];
            Assert.Equal(4, Regex.Matches(backgrounds, @"\sre\s+f").Count);
        }

        [Fact]
        public async Task ATranslucentBackgroundIsFlattenedWhereTheDocumentForbidsTransparency()
        {
            var content = await ContentAsync("rgba(0,0,255,.3)", new PdfGenerateConfig
            {
                PdfAConformance = PdfAConformance.PdfA1B,
                TransparencyPolicy = TransparencyPolicy.Flatten,
                Metadata = new() { CreationDate = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero) },
            });

            Assert.Matches(@"/\w+ Do\b", content);
        }
    }
}

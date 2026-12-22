using PeachDrawing.PDF.Engine;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// A variable font with CFF2 outlines in a document: each distinct location is embedded as its own static CFF table, because a PDF has no
    /// use for a <c>CFF2</c> table. What the embedded fonts draw is checked by <c>Cff2ExportTests</c> in the engine's tests; the pages of
    /// the matching showcase were also rasterized with PDFium and MuPDF.
    /// </summary>
    public class VariableCff2FontIntegrationTests
    {
        private static string Html(string body)
        {
            var b64 = Convert.ToBase64String(File.ReadAllBytes(BundledFonts.VariableCff2Test));
            return $@"<!DOCTYPE html><html><head><style>
@font-face {{ font-family: 'VC'; src: url('data:font/otf;base64,{b64}') format('opentype'); }}
body {{ font-family: 'VC'; font-size: 24pt; }}
</style></head><body>{body}</body></html>";
        }

        private static async Task<byte[]> RenderAsync(string html)
        {
            var generator = new PdfGenerator();
            var doc = await generator.GeneratePdf(html, new PdfGenerateConfig { PageSize = PageSize.A4, CompressContentStreams = false });
            var stream = new MemoryStream();
            doc.Save(stream);
            return stream.ToArray();
        }

        /// <summary>The font programs of a PDF that it says are bare CFF tables, inflated.</summary>
        private static List<byte[]> EmbeddedCffFonts(byte[] pdf)
        {
            var fonts = new List<byte[]>();
            var text = Encoding.Latin1.GetString(pdf);
            int at = 0;
            while ((at = text.IndexOf("/CIDFontType0C", at, StringComparison.Ordinal)) >= 0)
            {
                int start = text.IndexOf("stream", at, StringComparison.Ordinal) + "stream".Length;
                if (text[start] == '\r') start++;
                if (text[start] == '\n') start++;
                at = text.IndexOf("endstream", start, StringComparison.Ordinal);

                using var inflated = new MemoryStream();
                using (var zlib = new ZLibStream(new MemoryStream(pdf, start, at - start), CompressionMode.Decompress))
                {
                    zlib.CopyTo(inflated);
                }

                fonts.Add(inflated.ToArray());
            }

            return fonts;
        }

        /// <summary>Whether a font program starts as a CFF table does: version 1.0, and a header of four bytes. A CFF2 table is version 2.0, and an OpenType file starts with its own tag.</summary>
        private static bool IsCffTable(byte[] font) => font is [1, 0, 4, ..];

        [Fact]
        public async Task ACff2Font_IsEmbeddedAsAStaticCffTable()
        {
            var fonts = EmbeddedCffFonts(await RenderAsync(Html("<p>ABCDEF</p>")));

            Assert.True(IsCffTable(Assert.Single(fonts)));
        }

        [Fact]
        public async Task ACff2Font_IsLabelledAsABareCff_NotAsAnOpenTypeFile()
        {
            // Only the CFF table is written, so the stream must not be labelled as the font file it would be a part of.
            var pdf = Encoding.Latin1.GetString(await RenderAsync(Html("<p>ABCDEF</p>")));

            Assert.Contains("/CIDFontType0C", pdf);
            Assert.DoesNotContain("/OpenType", pdf);
        }

        [Fact]
        public async Task TwoWeights_EmbedTwoInstances_AndTheSameLocationReachedTwoWaysOnlyOne()
        {
            var fonts = EmbeddedCffFonts(await RenderAsync(Html(
                "<p>ABCDEF</p><p style=\"font-weight: 900\">ABCDEF</p><p style=\"font-variation-settings: 'wght' 900\">ABCDEF</p>")));

            Assert.Equal(2, fonts.Count);
            Assert.NotEqual(fonts[0], fonts[1]);
            Assert.All(fonts, font => Assert.True(IsCffTable(font)));
        }

        [Fact]
        public async Task ABoldInstance_IsNotAlsoFakedBold()
        {
            var pdf = Encoding.Latin1.GetString(await RenderAsync(Html("<p style=\"font-weight: 700\">ABCDEF</p>")));

            Assert.DoesNotContain("2 Tr", pdf);
        }
    }
}

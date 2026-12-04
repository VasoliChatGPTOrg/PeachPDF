using System.Text;
using System.Text.RegularExpressions;
using PeachDrawing.Core;
using PeachDrawing.PDF;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.PDF.Tests
{
    /// <summary>
    /// <see cref="PdfComposerOptions.Deterministic"/>: the same document is written with the same bytes, through the public API alone, while
    /// different documents still get different identifiers and different subsets different tags.
    /// </summary>
    public class PdfDeterministicOutputTests
    {
        private static readonly PaintColor Black = PaintColor.FromArgb(255, 0, 0, 0);
        private static readonly PaintColor Red = PaintColor.FromArgb(255, 255, 0, 0);

        private static async Task<(PdfRenderContext Context, Font Font)> NewContextAsync()
        {
            var context = new PdfRenderContext();
            await using (var stream = File.OpenRead(BundledFonts.Ttf))
            {
                await context.AddFont(stream, "Deterministic");
            }

            return (context, context.GetFont("Deterministic", 24, PaintFontStyle.Regular)!);
        }

        /// <summary>Two pages of text with a web link, a link to a named destination and a note, as one file.</summary>
        private static byte[] Write(PdfRenderContext context, Font font, string text, bool deterministic, bool linearize = false, bool rectangle = false)
        {
            using var composer = new PdfComposer(context, new PdfComposerOptions { Deterministic = deterministic, Linearize = linearize });
            var first = composer.AddPage(300, 300);
            first.Canvas.DrawString(text, font, Black, new PaintPoint(20, 40), new Size(260, 30));
            if (rectangle)
                first.Canvas.DrawRectangle(first.Canvas.GetSolidBrush(Red), 20, 100, 50, 50);
            first.AddLink(new Rect(20, 40, 100, 30), "https://example.org/");
            first.AddDestinationLink(new Rect(20, 80, 100, 30), "second");
            composer.CreateAnnotationBuilder(context).AddAnnotation(first, new PdfAnnotationDefinition
            {
                Subtype = "Text",
                Bounds = new Rect(200, 200, 16, 16),
                ContentSize = new Size(16, 16),
                Contents = "A note",
            });

            var second = composer.AddPage(300, 300);
            second.Canvas.DrawString(text, font, Black, new PaintPoint(20, 40), new Size(260, 30));
            composer.AddNamedDestination("second", 1, 0);

            using var stream = new MemoryStream();
            composer.Save(stream);
            return stream.ToArray();
        }

        private static string Identifier(byte[] pdf) => Regex.Match(Encoding.Latin1.GetString(pdf), @"/ID\s*\[\s*<([0-9A-Fa-f]{32})>").Groups[1].Value;

        private static string SubsetTag(byte[] pdf) => Regex.Match(Encoding.Latin1.GetString(pdf), @"/BaseFont\s*/([A-Z]{6})\+").Groups[1].Value;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task TheSameDocument_IsWrittenWithTheSameBytes(bool linearize)
        {
            var (context, font) = await NewContextAsync();

            var first = Write(context, font, "Hello PDF", deterministic: true, linearize);
            var second = Write(context, font, "Hello PDF", deterministic: true, linearize);

            Assert.Equal(first, second);
            Assert.NotEmpty(Identifier(first));
            Assert.NotEmpty(SubsetTag(first));
            var text = Encoding.Latin1.GetString(first);
            Assert.DoesNotContain("/NM", text);
            Assert.DoesNotContain("/M (", text);
            Assert.DoesNotContain("/CreationDate", text);
        }

        [Fact]
        public async Task WithoutTheOption_TheIdentifierNamesAndTagsAreDrawnAtRandom()
        {
            var (context, font) = await NewContextAsync();

            var first = Write(context, font, "Hello PDF", deterministic: false);
            var second = Write(context, font, "Hello PDF", deterministic: false);

            Assert.NotEqual(Identifier(first), Identifier(second));
            Assert.Contains("/NM", Encoding.Latin1.GetString(first));
            Assert.Contains("/M (", Encoding.Latin1.GetString(first));
        }

        [Fact]
        public async Task DifferentContent_GetsADifferentIdentifier_AndADifferentSubsetADifferentTag()
        {
            var (context, font) = await NewContextAsync();

            var hello = Write(context, font, "Hello PDF", deterministic: true);
            var helloWithARectangle = Write(context, font, "Hello PDF", deterministic: true, rectangle: true);
            var world = Write(context, font, "World", deterministic: true);

            Assert.NotEqual(Identifier(hello), Identifier(helloWithARectangle));
            Assert.Equal(SubsetTag(hello), SubsetTag(helloWithARectangle));
            Assert.NotEqual(Identifier(hello), Identifier(world));
            Assert.NotEqual(SubsetTag(hello), SubsetTag(world));
        }

        [Fact]
        public async Task AnAnnotationsOwnModificationDate_IsKept()
        {
            var (context, _) = await NewContextAsync();
            using var composer = new PdfComposer(context, new PdfComposerOptions { Deterministic = true, CompressContentStreams = false });
            var page = composer.AddPage(300, 300);
            composer.CreateAnnotationBuilder(context).AddAnnotation(page, new PdfAnnotationDefinition
            {
                Subtype = "Text",
                Bounds = new Rect(20, 20, 16, 16),
                ContentSize = new Size(16, 16),
                Contents = "Dated",
                ModifiedAt = new DateTimeOffset(2026, 3, 5, 0, 0, 0, TimeSpan.Zero),
            });

            using var stream = new MemoryStream();
            composer.Save(stream);

            Assert.Matches(@"/M \(D:2026030[45]", Encoding.Latin1.GetString(stream.ToArray()));
        }
    }
}

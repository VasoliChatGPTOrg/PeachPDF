using PeachDrawing.Core;
using PeachPDF.Rendering;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PeachPDF.Tests.Integration
{
    /// <summary>What the PDF itself says for a gradient of an SVG, which the bitmap tests of the engine do not go through.</summary>
    public class SvgPaintServersInThePdfTests
    {
        private static async Task<string> PdfText(string content)
        {
            var document = await new PdfGenerator().GeneratePdf(
                $"<!DOCTYPE html><style>body{{margin:0}}</style><svg width=\"200\" height=\"100\" viewBox=\"0 0 200 100\">{content}</svg>", new PdfGenerateConfig { PageSize = PageSize.A4 });
            using var file = new MemoryStream();
            document.Save(file);
            return Encoding.Latin1.GetString(file.ToArray());
        }

        [Fact]
        public async Task TheBoundsOfAStitchingFunctionAreNumbersOfAPdf()
        {
            // ISO 32000-1 §7.3.3: a number has no exponent. A stop a hair from the start was written as 1E-07, which makes the function invalid: viewers left
            // the shape out.
            var pdf = await PdfText("<linearGradient id=\"g\"><stop offset=\"0.0000001\" stop-color=\"#f00\"/><stop offset=\"0.00001234\" stop-color=\"#0f0\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/>");

            var bounds = Regex.Matches(pdf, @"/Bounds\s*\[([^\]]*)\]");
            Assert.NotEmpty(bounds);
            Assert.All(bounds, b => Assert.Matches(@"^[0-9. ]+$", b.Groups[1].Value));
        }

        [Theory]
        [InlineData("fx=\".3\" fy=\".4\"", -0.4, 0.2, 0)]
        [InlineData("fx=\".1\" fr=\".2\"", -0.8, 0, 0.4)] // this circle is not within the outer one, so the two are written as they are
        public async Task TheFocalCircleOfAnEllipseIsGivenInItsUnitCircle(string focus, double x, double y, double radius)
        {
            // The box is twice as wide as it is high, so the circle is drawn through a matrix. Its focal point was left at the center.
            var pdf = await PdfText($"<radialGradient id=\"g\" {focus}><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></radialGradient><rect width=\"200\" height=\"100\" fill=\"url(#g)\"/>");

            var coords = Regex.Match(pdf, @"/Coords\s*\[([^\]]*)\]").Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(6, coords.Length);
            Assert.Equal([x, y, radius, 0, 0, 1], coords.Select(c => Math.Round(c, 3)));
        }
    }
}

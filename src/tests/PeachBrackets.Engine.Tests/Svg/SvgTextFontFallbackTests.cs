using PeachPDF.Rendering;
using PeachDrawing.Core;
using PeachDrawing.PDF;
using PeachBrackets.Svg;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Xunit;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>SVG text honouring the whole <c>font-family</c> list, including per-character fallback when the first family lacks a glyph.</summary>
    public class SvgTextFontFallbackTests
    {
        private static async Task<(TestRecordingGraphics G, string Nabla, string Recursive)> Render(string familyAttr, string text, string extra = "")
        {
            var renderContext = new HtmlRenderContext { PixelsPerPoint = 1.0 };
            var nabla = TypefaceFixtures.FamilyNameOf(BundledFonts.Nabla);
            var recursive = TypefaceFixtures.FamilyNameOf(BundledFonts.Recursive);
            await BundledFonts.RegisterFont(renderContext, BundledFonts.Nabla, nabla);
            await BundledFonts.RegisterFont(renderContext, BundledFonts.Recursive, recursive);

            var family = familyAttr.Replace("NABLA", nabla).Replace("RECURSIVE", recursive);
            var markup = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100"><text x="10" y="50" font-size="30" font-family="{family}" {extra}>{text}</text></svg>""";
            var document = SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), renderContext);
            var g = new TestRecordingGraphics();
            SvgRenderer.RenderInto(g, document, new Rect(0, 0, 200, 100));
            return (g, nabla, recursive);
        }

        [Fact]
        public async Task UnknownFirstFamily_FallsThroughToNextFamilyInList()
        {
            var (g, _, _) = await Render("NoSuchFamilyXyz, RECURSIVE", "abc");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Equal("abc", draw.Text);
            Assert.True(draw.Font.HasGlyph(new System.Text.Rune('b')));
        }

        [Fact]
        public async Task CharacterMissingFromFirstFamily_UsesNextFamily()
        {
            // Nabla only covers A E L P T; "g" must come from Recursive, in its own draw call with its own font.
            var (g, _, _) = await Render("NABLA, RECURSIVE", "Ag");

            Assert.Equal(["A", "g"], [.. g.DrawStringCalls.Select(c => c.Text)]);
            Assert.NotSame(g.DrawStringCalls[0].Font, g.DrawStringCalls[1].Font);
            Assert.True(g.DrawStringCalls[1].Font.HasGlyph(new System.Text.Rune('g')));
        }

        [Fact]
        public async Task CharactersCoveredByFirstFamily_StayInOneBatch()
        {
            var (g, _, _) = await Render("NABLA, RECURSIVE", "PALETTE");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Equal("PALETTE", draw.Text);
        }

        [Fact]
        public async Task QuotedFamilyNames_AreUnquoted()
        {
            var (g, _, _) = await Render("'NoSuchFamilyXyz', 'RECURSIVE'", "abc");

            Assert.Equal("abc", Assert.Single(g.DrawStringCalls).Text);
        }

        [Fact]
        public async Task CombiningMarkAndVariationSelector_StayWithTheirBase()
        {
            // Nabla has no U+0301 or U+FE0F; they must not be sent to another font on their own, which would split the cluster. The accent takes its letter along to the font that can draw
            // both (CSS Fonts 4 §5.3, cluster matching), as it would not be seen in this one; a selector draws nothing, and its letter stays.
            var (g, _, _) = await Render("NABLA, RECURSIVE", "A\u0301P\uFE0F");

            Assert.Equal(["A\u0301", "P\uFE0F"], g.DrawStringCalls.Select(c => c.Text));
            Assert.Equal([true, false], g.DrawStringCalls.Select(c => c.Font.HasGlyph(new System.Text.Rune('g')))); // only Recursive has a "g"
        }

        [Fact]
        public async Task AFontWithTheAccentedLetterButNoAccents_DrawsALetterAndItsAccent()
        {
            var bare = SyntheticCharacterMap.Without(System.IO.File.ReadAllBytes(BundledFonts.Ttf), rune => rune.Value == 0x030C);
            var renderContext = new HtmlRenderContext { PixelsPerPoint = 1.0 };
            using (var stream = new System.IO.MemoryStream(bare))
                await renderContext.AddFont(stream, "Bare");

            var markup = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100"><text x="10" y="50" font-size="30" font-family="Bare">kos\u030Co</text></svg>""".Replace("\\u030C", "\u030C");
            var document = SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), renderContext);
            var g = new TestRecordingGraphics();
            SvgRenderer.RenderInto(g, document, new Rect(0, 0, 200, 100));

            Assert.Equal("kos\u030Co", Assert.Single(g.DrawStringCalls).Text);
        }
    }
}

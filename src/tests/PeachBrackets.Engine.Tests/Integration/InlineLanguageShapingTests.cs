using PeachBrackets.Html;
using PeachDrawing.Text;
using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;
using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The language of an inline element, inherited from the block around it, reaches the shaping settings each of its words is drawn
    /// with, so a font's per-language forms (<c>locl</c>) apply inside an italic span as they do outside it. Asserted on the settings the
    /// painter hands the <see cref="PeachDrawing.Core.Canvas"/>, then by shaping with those settings: the bundled Source Sans 3 has a
    /// Serbian form of Cyrillic be under its <c>SRB </c> language system and the default form under every other.
    /// </summary>
    public class InlineLanguageShapingTests
    {
        private const string Family = "LoclSans";

        private static async Task<TestRecordingGraphics.DrawStringCall> PaintEmAsync(string html, bool xml)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(
                html,
                configureRenderContext: renderContext => BundledFonts.RegisterFont(renderContext, BundledFonts.Ttf, Family),
                configureContainer: xml ? c => c.DocumentSyntax = DocumentSyntax.Xml : null);

            var g = new TestRecordingGraphics();
            FragmentPaintHarness.PaintPage(container, g);
            return Assert.Single(g.WordDrawStringCalls, c => c.Text == "б");
        }

        private static int ShapeBe(ShapeSettings settings)
        {
            var set = new FontSet();
            var family = set.AddFile(BundledFonts.Ttf, new AddOptions { FamilyName = "Locl-" + Guid.NewGuid().ToString("N") });
            Assert.True(family.TryMatch(new TypefaceQuery(), out var match));
            return Shaper.Shape(match.Typeface, "б", settings).Glyphs[0].GlyphIndex;
        }

        [Theory]
        [InlineData("<p lang=\"sr-Cyrl\" style=\"font-family:LoclSans\">обично <em>б</em></p>", false, "sr-Cyrl")]
        [InlineData("<p lang=\"sr\" style=\"font-family:LoclSans\">обично <em>б</em></p>", false, "sr")]
        [InlineData("<p xml:lang=\"sr-Cyrl\" style=\"font-family:LoclSans\">обично <em>б</em></p>", true, "sr-Cyrl")]
        public async Task AnItalicSpanInSerbianText_IsShapedWithTheSerbianLanguageSystem(string body, bool xml, string expectedLanguage)
        {
            var html = xml
                ? $"<html xmlns=\"http://www.w3.org/1999/xhtml\"><head><title>t</title></head><body>{body}</body></html>"
                : LayoutHarness.Wrap(body);

            var em = await PaintEmAsync(html, xml);
            var features = em.Features ?? ShapeSettings.Default;

            Assert.Equal(expectedLanguage, features.Language);
            Assert.Equal("cyrl", features.ScriptTag);
            Assert.NotEqual(ShapeBe(new ShapeSettings(Language: "ru", ScriptTag: "cyrl")), ShapeBe(features));
            Assert.Equal(ShapeBe(new ShapeSettings(ScriptTag: "cyrl", LanguageSystemTag: "SRB ")), ShapeBe(features));
        }
    }
}

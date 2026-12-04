using PeachDrawing.Text;
using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;
using System.Text;

namespace PeachDrawing.Text.Tests.PublicApi
{
    /// <summary>
    /// <see cref="ShapeSettings.LanguageSystemTag"/> selects the OpenType language system the font's substitution features are read
    /// from. The bundled Source Sans 3 lists <c>smcp</c> under its default Latin language system but not under <c>SLA </c> (checked
    /// with fontTools), so asking for small capitals under that tag leaves the letter as it was.
    /// </summary>
    public class ShapeLanguageSystemTagTests
    {
        private static Typeface Face()
        {
            var set = new FontSet();
            var family = set.AddFile(BundledFonts.Ttf, new AddOptions { FamilyName = "LangSys-" + Guid.NewGuid().ToString("N") });
            Assert.True(family.TryMatch(new TypefaceQuery(), out var match));
            return match.Typeface;
        }

        private static int Glyph(Typeface face, ShapeSettings settings) => Shaper.Shape(face, "a", settings).Glyphs[0].GlyphIndex;

        [Fact]
        public void TheDefaultLanguageSystem_SubstitutesSmallCaps()
        {
            var face = Face();
            face.TryMapRune(new Rune('a'), out var plain);

            Assert.NotEqual(plain, Glyph(face, new ShapeSettings(Caps: CapsMode.SmallCaps)));
        }

        [Fact]
        public void ALanguageSystemTagThatLacksTheFeature_LeavesTheLetterAlone()
        {
            var face = Face();
            face.TryMapRune(new Rune('a'), out var plain);

            Assert.Equal(plain, Glyph(face, new ShapeSettings(Caps: CapsMode.SmallCaps, LanguageSystemTag: "SLA ")));
        }

        [Theory]
        [InlineData("sr")]
        [InlineData("sr-Cyrl")]
        [InlineData("sr-Cyrl-RS")]
        public void TheSerbianLanguage_SelectsTheSerbianLetterforms(string language)
        {
            // Source Sans 3 lists a locl lookup under cyrl's SRB language system that replaces be (U+0431) with its Serbian form, and
            // none for be under any other. Russian, and text with no language, keep the default form.
            var face = Face();
            face.TryMapRune(new Rune('б'), out var plain);
            int Be(string? lang) => Shaper.Shape(face, "б", new ShapeSettings(Language: lang, ScriptTag: "cyrl")).Glyphs[0].GlyphIndex;

            Assert.Equal(plain, Be(null));
            Assert.Equal(plain, Be("ru"));
            Assert.NotEqual(plain, Be(language));
            Assert.Equal(Shaper.Shape(face, "б", new ShapeSettings(ScriptTag: "cyrl", LanguageSystemTag: "SRB ")).Glyphs[0].GlyphIndex, Be(language));
        }

        [Fact]
        public void SettingsThatAskForNoFeature_StillGetTheLocalForms()
        {
            // locl (like ccmp and rvrn) is on whatever the caller asked for. Settings with no ligatures, caps, numerals or explicit features
            // used to skip substitution altogether, leaving Serbian be in its Russian form.
            var face = Face();
            face.TryMapRune(new Rune('б'), out var plain);
            var serbian = Shaper.Shape(face, "б", new ShapeSettings(Language: "sr", ScriptTag: "cyrl")).Glyphs[0].GlyphIndex;
            Assert.NotEqual(plain, serbian);

            var noLigatures = new ShapeSettings(Ligatures: LigatureSet.None, Language: "sr", ScriptTag: "cyrl");
            var allZeros = default(ShapeSettings) with { Language = "sr", ScriptTag = "cyrl" };

            Assert.Equal(serbian, Shaper.Shape(face, "б", noLigatures).Glyphs[0].GlyphIndex);
            Assert.Equal(serbian, Shaper.Shape(face, "б", allZeros).Glyphs[0].GlyphIndex);
            Assert.Equal(plain, Shaper.Shape(face, "б", noLigatures with { Language = "ru" }).Glyphs[0].GlyphIndex);
        }

        [Fact]
        public void TheTagWinsOverTheLanguage_AndAnUnknownTagFallsBackToTheDefaultLanguageSystem()
        {
            var face = Face();
            face.TryMapRune(new Rune('a'), out var plain);
            var smallCaps = Glyph(face, new ShapeSettings(Caps: CapsMode.SmallCaps));

            Assert.Equal(plain, Glyph(face, new ShapeSettings(Caps: CapsMode.SmallCaps, Language: "en", LanguageSystemTag: "SLA ")));
            Assert.Equal(smallCaps, Glyph(face, new ShapeSettings(Caps: CapsMode.SmallCaps, LanguageSystemTag: "ZZZ ")));
        }
    }
}

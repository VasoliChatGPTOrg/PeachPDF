using PeachBrackets.Css;
using PeachBrackets.Engine.Tests.CSS;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// <c>font-feature-settings</c> is the last thing that decides about a font's features (CSS Fonts 4 §7.2): it wins over <c>font-variant-*</c>,
    /// over <c>font-kerning</c> and over what letter spacing takes away. The <c>font-variant</c> shorthand leaves it alone (§6.11) and the
    /// <c>font</c> shorthand resets it (§2.7). Asserted on the glyphs and the kerning a word gets from a font that has the features.
    /// </summary>
    public class FontFeatureSettingsPrecedenceTests
    {
        private const string Family = "Features";
        private const string Font = "font:16px " + Family;
        private const string Text = "officeAVATAR0123";

        /// <param name="style">The declarations under test.</param>
        /// <param name="same">Declarations that say the same without the rule under test.</param>
        /// <param name="other">What the text would look like without that rule.</param>
        [Theory]
        [InlineData("font-feature-settings:'liga' 0", "font-variant-ligatures:no-common-ligatures", "")]
        [InlineData("font-variant-ligatures:no-common-ligatures;font-feature-settings:'liga'", "", "font-variant-ligatures:no-common-ligatures")]
        [InlineData("font-feature-settings:'kern' 0", "font-kerning:none", "")]
        [InlineData("font-kerning:none;font-feature-settings:'kern'", "", "font-kerning:none")]
        [InlineData("font-feature-settings:'onum'", "font-variant-numeric:oldstyle-nums", "")]
        [InlineData("font-variant-numeric:oldstyle-nums;font-feature-settings:'onum' 0", "", "font-variant-numeric:oldstyle-nums")]
        [InlineData("font-feature-settings:'smcp'", "font-variant-caps:small-caps", "")]
        [InlineData("font-variant-caps:small-caps;font-feature-settings:'smcp' 0", "", "font-variant-caps:small-caps")]
        [InlineData("font-feature-settings:'sups'", "font-variant-position:super", "")]
        [InlineData("font-variant-position:super;font-feature-settings:'sups' 0", "", "font-variant-position:super")]
        [InlineData("font-feature-settings:'liga','liga' 0", "font-variant-ligatures:no-common-ligatures", "")]
        [InlineData("font-feature-settings:'liga' 0,'liga'", "", "font-variant-ligatures:no-common-ligatures")]
        [InlineData("font-feature-settings:'onum';font-variant:small-caps", "font-variant:small-caps oldstyle-nums", "font-variant:small-caps")]
        [InlineData("font-feature-settings:'onum';font-variant:normal", "font-variant:oldstyle-nums", "")]
        [InlineData("font-feature-settings:'onum';" + Font, "", "font-variant:oldstyle-nums")]
        [InlineData(Font + ";font-feature-settings:'onum'", "font-variant:oldstyle-nums", "")]
        public async Task ADeclarationBlock_ShapesLikeTheOneThatSaysTheSame(string style, string same, string other)
        {
            var glyphs = Glyphs(await Word(style));

            Assert.Equal(Glyphs(await Word(same)), glyphs);
            Assert.NotEqual(Glyphs(await Word(other)), glyphs);
        }

        [Theory]
        [InlineData("font-variant:small-caps", "font-variant:small-caps oldstyle-nums")]
        [InlineData("font-variant:inherit", "font-variant:oldstyle-nums")]
        [InlineData(Font, "")]
        [InlineData("--size:16px;font:var(--size) " + Family, "")]
        public async Task AnInheritedSetting_StaysUnderTheFontVariantShorthand_AndIsResetByTheFontShorthand(string style, string same)
        {
            Assert.Equal(Glyphs(await Word(same)), Glyphs(await Word(style, parent: "font-feature-settings:'onum'")));
        }

        [Theory]
        [InlineData("letter-spacing:normal", true)]
        [InlineData("letter-spacing:0", true)]
        [InlineData("letter-spacing:2px", false)]
        [InlineData("letter-spacing:-0.5px", false)]
        [InlineData("letter-spacing:2px;font-variant-ligatures:common-ligatures", false)]
        [InlineData("letter-spacing:2px;font-feature-settings:'liga'", true)]
        [InlineData("letter-spacing:2px;font-variant-ligatures:none;font-feature-settings:'liga'", true)]
        public async Task LetterSpacing_TakesTheOptionalLigaturesAway_UnlessTheyAreAskedForByTag(string style, bool ligature)
        {
            // CSS Text 3 §7.2. The word has one ligature, of its two letters f.
            var word = await Word(style);

            Assert.Equal(ligature ? Text.Length - 1 : Text.Length, Glyphs(word).Count);
            Assert.True(word.ActualFontVariantLigatures.HasFlag(LigatureSet.Required));
        }

        [Theory]
        [InlineData("font: 16px serif; font-feature-settings: \"onum\"", "font-feature-settings: \"onum\"")]
        [InlineData("font: 16px serif; font-kerning: none", "font-kerning: none")]
        [InlineData("font: 16px serif; font-variant-numeric: oldstyle-nums", "font-variant: oldstyle-nums")]
        [InlineData("font: 16px serif; font-size: initial", "font-size: initial")]
        [InlineData("font-variant: small-caps; font-variant-ligatures: none", "font-variant-ligatures: none")]
        public void ADeclarationAShorthandCannotSayWithTheOthers_IsNotLostWhenTheBlockIsWrittenBack(string text, string kept)
        {
            var written = CssConstructionFunctions.ParseDeclarations(text).CssText;

            Assert.Contains(kept, written);
            Assert.DoesNotContain("font: ", written);
            Assert.Equal(written, CssConstructionFunctions.ParseDeclarations(written).CssText);
        }

        [Theory]
        [InlineData("font: 16px serif", "font: 16px serif")]
        [InlineData("font: italic bold 16px / 1.5 serif", "font: italic bold 16px / 1.5 serif")]
        [InlineData("font: 16px serif; font-variant-caps: small-caps", "font: small-caps 16px serif")]
        [InlineData("font: 16px serif; font-feature-settings: initial", "font: 16px serif")]
        [InlineData("font-variant: oldstyle-nums small-caps", "font-variant: small-caps oldstyle-nums")]
        [InlineData("font-variant: none", "font-variant: none")]
        [InlineData("font-variant: normal", "font-variant: normal")]
        public void AShorthand_IsWrittenBackWithWhatItStates(string text, string expected)
        {
            Assert.Equal(expected, CssConstructionFunctions.ParseDeclarations(text).CssText);
        }

        private static List<(int Glyph, double Advance)> Glyphs(CssBox word) =>
            [.. Shaper.Shape(word.ActualFont.Typeface!, word.Words[0].Text!, word.ActualTextShapingFeatures).Glyphs.Select(glyph => (glyph.GlyphIndex, glyph.XAdvanceDelta))];

        private static async Task<CssBox> Word(string style, string parent = "")
        {
            var html = $"""<!DOCTYPE html><html><body style="font-family:{Family}"><p style="{parent}"><span id="word" style="{style}">{Text}</span></p></body></html>""";
            var (root, _) = await LayoutHarness.LayoutAsync(html, configureRenderContext: context => BundledFonts.RegisterFont(context, BundledFonts.Ttf, Family));
            return Descendants(root).First(box => box.Words.Count > 0);
        }

        private static IEnumerable<CssBox> Descendants(CssBox box) => box.Boxes.SelectMany(Descendants).Prepend(box);
    }
}

using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Tests.Hinting;
using PeachDrawing.Text.Unicode;
using PeachPDF.Tests.TestSupport;
using System.Text;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// A feature turned on or off by its tag (<see cref="ShapeSettings.ExplicitFeatures"/>, CSS <c>font-feature-settings</c>) is applied after
    /// everything else that decides about features (CSS Fonts 4 §7.2): it wins over the typed groups and the kerning switch, and it is the only
    /// thing that turns a default feature off. A case with a typed setting for the same feature is compared with what that setting gives, in a
    /// font that has the feature.
    /// </summary>
    public class ExplicitFeatureSettingsTests
    {
        private static ShapeSettings Typed(string tag, bool on) => (tag, on) switch
        {
            ("liga", false) => ShapeSettings.Default with { Ligatures = LigatureSet.None },
            ("kern", false) => ShapeSettings.Default with { Kerning = false },
            ("onum", true) => ShapeSettings.Default with { Numeric = NumeralSet.OldstyleNums },
            ("smcp", true) => ShapeSettings.Default with { Caps = CapsMode.SmallCaps },
            ("sups", true) => ShapeSettings.Default with { Position = SubSuperMode.Super },
            _ => ShapeSettings.Default,
        };

        private static List<(int Glyph, int Cluster, double Advance, double X, double Y)> Shape(
            string font, string text, ShapeSettings settings, params (string Tag, int Value)[] features) =>
            [.. TypefaceFixtures.Shared(font)
                .ShapeGlyphs(text, settings with { ExplicitFeatures = [.. features.Select(f => new FeatureSetting(f.Tag, f.Value))] })
                .Select(glyph => (glyph.GlyphIndex, glyph.ClusterStart, glyph.XAdvanceDelta, glyph.XOffset, glyph.YOffset))];

        [Theory]
        [InlineData("liga")]
        [InlineData("kern")]
        [InlineData("onum")]
        [InlineData("smcp")]
        [InlineData("sups")]
        public void ASetting_WinsOverTheTypedOneForTheSameFeature(string tag)
        {
            const string text = "office AVATAR 0123";
            var off = Shape(BundledFonts.Ttf, text, Typed(tag, on: false));
            var on = Shape(BundledFonts.Ttf, text, Typed(tag, on: true));
            Assert.NotEqual(off, on);

            Assert.Equal(on, Shape(BundledFonts.Ttf, text, Typed(tag, on: false), (tag, 1)));
            Assert.Equal(off, Shape(BundledFonts.Ttf, text, Typed(tag, on: true), (tag, 0)));
        }

        [Fact]
        public void TheLastSettingOfATag_IsTheOneThatCounts()
        {
            var ligature = Shape(BundledFonts.Ttf, "ff", ShapeSettings.Default);
            var letters = Shape(BundledFonts.Ttf, "ff", ShapeSettings.Default, ("liga", 0));
            Assert.Single(ligature);
            Assert.Equal(2, letters.Count);

            Assert.Equal(ligature, Shape(BundledFonts.Ttf, "ff", ShapeSettings.Default, ("liga", 0), ("liga", 1)));
            Assert.Equal(letters, Shape(BundledFonts.Ttf, "ff", ShapeSettings.Default, ("liga", 1), ("liga", 0)));

            // A number that selects an alternate is a setting of the same feature as 1 and 0 are.
            const string salt = "\uE302";
            var first = Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default, ("salt", 1));
            var second = Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default, ("salt", 2));
            var none = Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default);
            Assert.Equal(3, new[] { first[0], second[0], none[0] }.Distinct().Count());

            Assert.Equal(first, Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default, ("salt", 2), ("salt", 1)));
            Assert.Equal(second, Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default, ("salt", 1), ("salt", 2)));
            Assert.Equal(none, Shape(BundledFonts.GsubTestLookup3, salt, ShapeSettings.Default, ("salt", 2), ("salt", 0)));
        }

        [Fact]
        public void AFeatureThatIsOnByDefault_IsTurnedOffByItsTag()
        {
            // ccmp composes the pair in this font, whatever ligatures are asked for.
            Assert.Single(Shape(BundledFonts.CcmpLigature, "AB", ShapeSettings.Default));
            Assert.Equal(2, Shape(BundledFonts.CcmpLigature, "AB", ShapeSettings.Default, ("ccmp", 0)).Count);

            // locl gives Serbian its own form of be.
            var serbian = ShapeSettings.Default with { Language = "sr", ScriptTag = "cyrl" };
            var russian = ShapeSettings.Default with { Language = "ru", ScriptTag = "cyrl" };
            Assert.NotEqual(Shape(BundledFonts.Ttf, "б", russian), Shape(BundledFonts.Ttf, "б", serbian));
            Assert.Equal(Shape(BundledFonts.Ttf, "б", russian), Shape(BundledFonts.Ttf, "б", serbian, ("locl", 0)));

            // mark puts the accent over the letter.
            Assert.NotEqual((0, 0), Offset(Shape(BundledFonts.Ttf, "x́", ShapeSettings.Default)));
            Assert.Equal((0, 0), Offset(Shape(BundledFonts.Ttf, "x́", ShapeSettings.Default, ("mark", 0))));

            static (double X, double Y) Offset(List<(int Glyph, int Cluster, double Advance, double X, double Y)> glyphs) => (glyphs[1].X, glyphs[1].Y);
        }

        [Fact]
        public void APositioningFeature_IsAskedForByItsTag()
        {
            // cpsp adds room between capitals, and nothing but its tag asks for it.
            var plain = Shape(BundledFonts.Woff2, "HO", ShapeSettings.Default);
            var spaced = Shape(BundledFonts.Woff2, "HO", ShapeSettings.Default, ("cpsp", 1));

            Assert.Equal(plain.Select(g => g.Glyph), spaced.Select(g => g.Glyph));
            Assert.True(spaced.Sum(g => g.Advance) > plain.Sum(g => g.Advance));
        }

        [Fact]
        public void CursiveAttachment_CanBeTurnedOff_ButNotAskedForOutsideAJoinedRun()
        {
            const string text = "بببب";
            var joined = ShapeSettings.Default with { ScriptTag = "arab", JoiningForms = ArabicJoining.Resolve([.. text.EnumerateRunes().Select(r => r.Value)]) };
            var unjoined = ShapeSettings.Default with { ScriptTag = "arab" };

            // The dots of these letters are glyphs of their own, moved into place by the mark feature, which is left out here.
            Assert.Contains(Shape(BundledFonts.ArabicCursive, text, joined, ("mark", 0)), g => g.Y != 0);
            Assert.DoesNotContain(Shape(BundledFonts.ArabicCursive, text, joined, ("mark", 0), ("curs", 0)), g => g.Y != 0);

            Assert.Equal(Shape(BundledFonts.ArabicCursive, text, unjoined), Shape(BundledFonts.ArabicCursive, text, unjoined, ("curs", 1)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void WhatAJoinedRunsOwnStageApplied_IsNeitherUndoneNorAppliedAgain(int value)
        {
            // The only substitution of this font is a ccmp that puts an alef after a beh, so applying it twice gives two of them.
            var font = File.ReadAllBytes(BundledFonts.Arabic);
            var (beh, alef) = (TypefaceFixtures.FromBytes(font).GlyphOf('ب'), TypefaceFixtures.FromBytes(font).GlyphOf('ا'));
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(font, "GSUB", AlefAfterBeh(beh, alef)));
            var joined = ShapeSettings.Default with { ScriptTag = "arab", JoiningForms = ArabicJoining.Resolve(['ب', 'ب']) };

            Assert.Equal([beh, alef, beh, alef], Glyphs(joined));
            Assert.Equal([beh, alef, beh, alef], Glyphs(joined with { ExplicitFeatures = [new FeatureSetting("ccmp", value)] }));

            IEnumerable<int> Glyphs(ShapeSettings settings) => face.ShapeGlyphs("بب", settings).Select(glyph => glyph.GlyphIndex);
        }

        private static byte[] AlefAfterBeh(int beh, int alef)
        {
            var table = new SfntByteBuilder();
            Write(1, 0, 10, 30, 44);
            Write(1);
            table.Tag("arab");
            Write(8, 4, 0, 0, 0xFFFF, 1, 0);
            Write(1);
            table.Tag("ccmp");
            Write(8, 0, 1, 0);
            Write(1, 4, 2, 0, 1, 8);
            Write(1, 14, 1, 8, 2, beh, alef, 1, 1, beh);
            return table.ToArray();

            void Write(params int[] values)
            {
                foreach (var value in values) table.U16(value);
            }
        }
    }
}

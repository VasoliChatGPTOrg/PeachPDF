using PeachDrawing.Text.Internal.Text;
using PeachDrawing.Text.Internal.Fonts.OpenType;
using PeachDrawing.Text.Layout;
using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Tests.Hinting;
using PeachDrawing.Text.Tests.TestSupport;
using PeachDrawing.Text.Unicode;
using PeachPDF.Tests.TestSupport;

namespace PeachDrawing.Text.Tests.Text
{
    /// <summary>
    /// Text of a font that has its kerning only in the old <c>kern</c> table. The font is the bundled Source Sans 3 without its <c>GPOS</c> table (or with one made for
    /// the test) and with a kerning table made for the test, whose values cannot be mistaken for the font's own.
    /// </summary>
    public class KernTableShapingTests
    {
        private const int AV = -80, VA = -70, To = -60;

        private static readonly Typeface Source = TypefaceFixtures.Shared(BundledFonts.Ttf);

        private static int GlyphOf(char c) => Source.GlyphOf(c);

        private static byte[] OldTable() =>
            SyntheticKernTable.OfPairs(new[] { (GlyphOf('A'), GlyphOf('V'), AV), (GlyphOf('V'), GlyphOf('A'), VA), (GlyphOf('T'), GlyphOf('o'), To) }.Order().ToArray());

        private static byte[] FontBytes() => HostileFonts.WithoutTable(File.ReadAllBytes(BundledFonts.Ttf), "GPOS");

        /// <summary>The font with the old table and, when it is given, a <c>GPOS</c> table.</summary>
        private static Typeface Font(byte[]? gpos = null)
        {
            var font = HostileFonts.WithTable(FontBytes(), "kern", OldTable());
            return TypefaceFixtures.FromBytes(gpos is null ? font : HostileFonts.WithTable(font, "GPOS", gpos));
        }

        private static readonly Lazy<Typeface> Kerned = new(() => Font()), Unkerned = new(() => TypefaceFixtures.FromBytes(FontBytes()));

        private static double[] Kerning(Typeface face, string text, ShapeSettings settings) => [.. face.ShapeGlyphs(text, settings).Select(glyph => glyph.XAdvanceDelta)];

        private static double[] Kerning(string text, ShapeSettings settings) => Kerning(Kerned.Value, text, settings);

        [Fact]
        public void EveryPairOfNeighbours_IsKerned()
        {
            Assert.Equal([AV, VA, 0, 0], Kerning("AVAo", ShapeSettings.Default));
            Assert.Equal([0, 0, 0, 0], Kerning(Unkerned.Value, "AVAo", ShapeSettings.Default));
        }

        [Fact]
        public void TheKerningCountsInTheWidthOfTheText()
        {
            const double size = 1000; // the font has a thousand units to the em
            double plain = TextRuler.WidthOf(Unkerned.Value, size, "AVA");
            Assert.Equal(plain + AV + VA, TextRuler.WidthOf(Kerned.Value, size, "AVA"), 6);
        }

        [Fact]
        public void TheSettingsOfKerning_DecideOverTheOldTableToo()
        {
            var off = ShapeSettings.Default with { Kerning = false };
            Assert.Equal([0, 0], Kerning("AV", off));
            Assert.Equal([0, 0], Kerning("AV", ShapeSettings.Default with { ExplicitFeatures = [new("kern", 0)] }));
            Assert.Equal([AV, 0], Kerning("AV", off with { ExplicitFeatures = [new("kern", 1)] }));
            Assert.Equal([AV, 0], Kerning("AV", off with { ExplicitFeatures = [new("kern", 0), new("liga", 0), new("kern", 1)] }));
            Assert.Equal([0, 0], Kerning("AV", ShapeSettings.Default with { ExplicitFeatures = [new("kern", 1), new("kern", 0)] }));
        }

        /// <summary>
        /// The <c>GPOS</c> table comes first, and it is the script's <c>kern</c> feature that makes the old table idle, not the table as such: fonts have been made with
        /// a <c>GPOS</c> table for their marks alone.
        /// </summary>
        [Theory]
        [InlineData("DFLT", "mark", "latn", true)]
        [InlineData("DFLT", "kern", "latn", false)]
        [InlineData("latn", "kern", "latn", false)]
        [InlineData("latn", "kern", "cyrl", false)] // a script the table does not have is set like Latin
        [InlineData("grek", "kern", "latn", false)] // the only script of a table is taken for any text
        [InlineData("grek", "mark", "latn", true)]
        public void KerningInGpos_ReplacesTheOldTable(string script, string feature, string scriptOfTheText, bool old)
        {
            var settings = ShapeSettings.Default with { ScriptTag = scriptOfTheText };
            var face = Font(SyntheticGpos.Table(script, (feature, null)));
            Assert.Equal(old ? [AV, 0] : [0, 0], Kerning(face, "AV", settings));

            // Turning the kerning of GPOS off is no reason to take up the old table.
            Assert.Equal([0, 0], Kerning(face, "AV", settings with { Kerning = false }));
        }

        [Theory]
        [InlineData("T\u0308o")]
        [InlineData("T\u0308\u0301o")]
        [InlineData("T\u200Co")] // an invisible character the font has no glyph for
        [InlineData("T\u0308\u200Co")]
        public void MarksAndInvisibleCharacters_DoNotSeparateAPair(string text)
        {
            var places = SyntheticGpos.Places(Kerned.Value, text);
            var plain = SyntheticGpos.Places(Unkerned.Value, text);

            // The letter after them moves, and the marks stay where they were over the first one.
            Assert.Equal(plain[^1] with { X = plain[^1].X + To }, places[^1]);
            Assert.Equal(plain[..^1], places[..^1]);
        }

        /// <summary>The left letter of the pair is the one whose advance changes, and in a run drawn from the right that is the later one, which its marks come after.</summary>
        [Theory]
        [InlineData("Txo", false)]
        [InlineData("oTx", true)]
        public void AMarkWithAnAnchor_StaysOverTheLetterThatTheOldTableKerns(string text, bool reversed)
        {
            var settings = ShapeSettings.Default with { ReverseForDisplay = reversed };
            var gpos = SyntheticGpos.Table("latn", ("mark", SyntheticGpos.Anchors((GlyphOf('T'), 300, 500), overMark: false, (GlyphOf('x'), 100, 0))));
            var gdef = SyntheticGpos.Marks([GlyphOf('x')], GlyphOf('x'));
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(HostileFonts.WithTable(HostileFonts.WithTable(FontBytes(), "kern", OldTable()), "GPOS", gpos), "GDEF", gdef));

            var places = SyntheticGpos.Places(face, text, settings);
            int letter = reversed ? 1 : 0;
            Assert.Equal((0, 0), places[letter]);
            Assert.Equal((200, 500), places[1 - letter]);
            Assert.Equal((Source.AdvanceOf(GlyphOf('T')) + To, 0), places[2]);
        }

        [Fact]
        public void ARunThatIsDrawnFromTheRight_IsKernedAsItStandsOnThePage()
        {
            // "AAV" is drawn as V, A, A. The pair in it is VA, and not the AV that its characters are in the order of the text.
            var run = Kerned.Value.ShapeGlyphs("AAV", ShapeSettings.Default with { ReverseForDisplay = true });
            Assert.Equal([GlyphOf('V'), GlyphOf('A'), GlyphOf('A')], run.Select(glyph => glyph.GlyphIndex));
            Assert.Equal([VA, 0, 0], run.Select(glyph => glyph.XAdvanceDelta));
        }

        /// <summary>Browsers do not use the old table for the scripts whose letters are put in another order or stacked, nor for Thai and Lao.</summary>
        [Fact]
        public void ScriptsThatAreSetByTheirOwnRules_AreNotKernedByTheOldTable()
        {
            foreach (string script in new[] { "thai", "lao " })
                Assert.Equal([0, 0], Kerning("AV", ShapeSettings.Default with { ScriptTag = script }));

            Assert.Equal([0, 0], Kerning("AV", ShapeSettings.Default with { UseCategories = [UseCategory.O, UseCategory.O] }));
            Assert.Equal([0, 0], Kerning("AV", ShapeSettings.Default with { KhmerCategories = [KhmerCategory.Other, KhmerCategory.Other] }));
            Assert.Equal([AV, 0], Kerning("AV", ShapeSettings.Default with { ScriptTag = "cyrl" }));
        }

        [Fact]
        public void ADamagedOldTable_LeavesTheTextUnkerned()
        {
            var face = TypefaceFixtures.FromBytes(HostileFonts.WithTable(FontBytes(), "kern", OldTable()[..^1]));
            Assert.Equal([0, 0], Kerning(face, "AV", ShapeSettings.Default));
        }

        [Fact]
        public void KerningARun_AllocatesNothing()
        {
            var descriptor = new OpenTypeDescriptor("kern-test", "kern-test",
                Internal.Fonts.FontFileData.GetOrCreateFrom(HostileFonts.WithTable(FontBytes(), "kern", OldTable())).Fontface);
            string text = string.Concat(Enumerable.Repeat("AVAo", 50));
            var glyphs = text.Select((c, i) => new PlacedGlyph(GlyphOf(c), i, 1)).ToList();

            const int passes = 50;
            long allocated = AllocationProbe.Bytes(() => KernTablePositioner.Apply(descriptor, glyphs, text, ShapeSettings.Default), passes);
            Assert.NotEqual(0, glyphs[0].XAdvanceDelta);
            Assert.True(allocated < 4096, $"Kerning {passes * glyphs.Count:N0} glyphs allocated {allocated:N0} bytes. It should allocate nothing.");
        }
    }
}

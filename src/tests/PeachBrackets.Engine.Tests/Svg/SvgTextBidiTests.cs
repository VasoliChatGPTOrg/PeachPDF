using PeachPDF.Rendering;
using PeachDrawing.PDF;
using PeachDrawing.Core;
using PeachBrackets.Svg;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>
    /// Real UAX#9 bidi resolution for SVG <c>&lt;text&gt;</c> (SVG 2 §11.3.1: the same
    /// <c>direction</c>/<c>unicode-bidi</c> properties and algorithm CSS text uses). Renders through
    /// <see cref="SvgRenderer.RenderInto"/> into a <see cref="TestRecordingGraphics"/> and asserts on the
    /// actual painted <c>DrawString</c> text - not just that a bidi property parses.
    /// </summary>
    public class SvgTextBidiTests
    {
        private static readonly HtmlRenderContext RenderContext = new() { PixelsPerPoint = 1.0 };

        private static TestRecordingGraphics Render(string body)
        {
            var markup = $$"""
                <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100">
                  {{body}}
                </svg>
                """;
            var document = SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), RenderContext);
            var g = new TestRecordingGraphics();
            SvgRenderer.RenderInto(g, document, new Rect(0, 0, 200, 100));
            return g;
        }

        // The rules of a font (kerning, the places of the points, the forms of the letters) name the letters of a right-to-left script in the order they are read. So the text is given to the
        // font in that order, with the script it is written in, and the glyphs are what is turned round (L2) and mirrored (L4).
        [Fact]
        public void Text_DirectionRtl_RealHebrewContent_IsShapedInReadingOrder()
        {
            const string hebrew = "שלום (עולם)";
            var g = Render($"""<text x="190" y="50" font-size="20" direction="rtl">{hebrew}</text>""");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Equal(hebrew, draw.Text);
            Assert.Null(draw.LogicalText);
            Assert.True(draw.Features!.Value.ReverseForDisplay);
            Assert.Equal("hebr", draw.Features.Value.ScriptTag);
        }

        [Fact]
        public void Text_HebrewWithVowelPoints_IsDrawnWithItsPointsAfterTheirLetters()
        {
            const string pointed = "\u05E9\u05C1\u05B8\u05DC\u05D5\u05B9\u05DD";
            var draw = Assert.Single(Render($"""<text x="190" y="50" font-size="20" direction="rtl">{pointed}</text>""").DrawStringCalls);

            Assert.Equal(pointed, draw.Text);
            Assert.True(draw.Features!.Value.ReverseForDisplay);
        }

        [Fact]
        public void Text_HebrewSetFromLeftToRight_IsShapedAsItReadsFromTheRight()
        {
            // An override puts the first letter on the left. Read from the right, which is how the font's rules see the letters, the text begins with the last one; the bracket keeps its shape.
            var draw = Assert.Single(Render("""<text x="10" y="50" font-size="20" unicode-bidi="bidi-override">א(ב</text>""").DrawStringCalls);

            Assert.Equal("ב)א", draw.Text);
            Assert.Equal("ב(א", draw.LogicalText);
            Assert.True(draw.Features!.Value.ReverseForDisplay);
        }

        [Fact]
        public void Text_LettersOfTwoDirections_AreDrawnApart()
        {
            var g = Render("""<text x="10" y="50" font-size="20" unicode-bidi="bidi-override">abאב</text>""");

            Assert.Equal([("ab", false), ("בא", true)], g.DrawStringCalls.Select(call => (call.Text, call.Features?.ReverseForDisplay ?? false)));
        }

        [Theory]
        [InlineData("vertical-rl")]
        [InlineData("sideways-lr")]
        public void Text_HebrewInAColumn_RunsAgainstTheColumn(string writingMode)
        {
            // Its letters are read from the bottom of a column that runs downwards, and from the top of one that runs upwards.
            var g = Render($"""<text x="30" y="50" font-size="20" writing-mode="{writingMode}">אב</text>""");

            var places = g.PushTransformCalls.Where(matrix => matrix.M12 != 0).Select(matrix => System.Math.Round((double)matrix.M32, 1)).ToArray();
            Assert.Equal(["ב", "א"], g.DrawStringCalls.Select(call => call.Text));
            Assert.Equal(12, writingMode == "sideways-lr" ? places[0] - places[1] : places[1] - places[0], 1);
        }

        [Fact]
        public void Text_DirectionRtl_PlainLatinContent_StaysLogical()
        {
            // UAX#9 I2 bumps strong-L characters to the next even level inside an RTL (odd) paragraph, so
            // plain Latin text is not reordered even under direction="rtl" - unlike real RTL-script text.
            var g = Render("""<text x="10" y="50" font-size="20" direction="rtl">AB CD</text>""");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Equal("AB CD", draw.Text);
        }

        [Fact]
        public void Text_DirectionRtl_AstralCharacterAmongLatinText_StaysLogicalNoMisindexing()
        {
            // Issue #555: ApplyBidiReordering built its per-glyph level array by indexing a UTF-16
            // string's BidiResolver.Resolve output (one entry per code unit) directly by glyph ordinal
            // (one entry per Rune/FlattenRun glyph) - a surrogate pair (any codepoint above U+FFFF,
            // like the grinning-face emoji U+1F600 here) is 2 code units for 1 glyph, so everything
            // from the first astral character onward read the wrong level, corrupting reordering and
            // (before the fix) risking an out-of-range read entirely for text ending in/after one.
            // Plain Latin text plus a neutral emoji, both surrounded by strong-L characters, resolves
            // to one uniform logical (unreversed) run under UAX#9 N1/N2 even inside an RTL paragraph -
            // mirroring Text_DirectionRtl_PlainLatinContent_StaysLogical's own reasoning.
            const string text = "AB\U0001F600CD";
            var g = Render($"""<text x="10" y="50" font-size="20" direction="rtl">{text}</text>""");

            // The emoji may come from a different (fallback) font than the Latin text and so paint as its own call; the
            // logical order across the calls is what this regression is about.
            Assert.Equal(text, string.Concat(g.DrawStringCalls.Select(c => c.Text)));
        }

        [Fact]
        public void Text_DirectionRtl_MirrorsParentheses()
        {
            const string hebrew = "שלום (עולם)";
            var g = Render($"""<text x="190" y="50" font-size="20" direction="rtl">{hebrew}</text>""");

            var draw = Assert.Single(g.DrawStringCalls);

            // The text is drawn in the order it is read and its glyphs are turned round: the last bracket is the first glyph from the left, and it is drawn
            // with the glyph of the other one (see the equivalent HTML characterization in ShapingLayoutCharacterizationTests). The font of this test needs the brackets only.
            var font = TypefaceFixtures.Shared(BundledFonts.Ttf);
            Assert.True(draw.Features!.Value.ReverseForDisplay);
            var glyphs = font.ShapeGlyphs(draw.Text, draw.Features.Value);
            Assert.Equal((font.GlyphOf('('), hebrew.Length - 1), (glyphs[0].GlyphIndex, glyphs[0].ClusterStart));
            Assert.Equal((font.GlyphOf(')'), hebrew.IndexOf('(')), (glyphs[5].GlyphIndex, glyphs[5].ClusterStart));
        }

        [Fact]
        public void Text_DirectionRtl_MirroredPunctuation_LogicalTextIsPositionallyAligned()
        {
            // Regression: SvgRenderer.ApplyBidiReordering has the identical bidi-mirroring bug HTML's
            // ToUnicode fix addresses (see CMapInfoLogicalTextTests/RtlToUnicodeIntegrationTests) - a
            // parenthesized RTL word swaps parenthesis identity, not just position, and painting must
            // hand DrawString a positionally-aligned logical source so text extraction recovers it.
            // unicode-bidi="bidi-override" (like Text_BidiOverrideReversesGlyphsOfDifferingAdvance_NoGapOrOverlap
            // above) forces every character, parens and Latin letters alike, to one uniform RTL level -
            // without it, plain direction="rtl" alone would bump the Latin letters to their own even
            // level (UAX#9 I2, see Text_DirectionRtl_PlainLatinContent_StaysLogical) and split this into
            // more than one run/DrawString call, the same mechanism the HTML embedding-level-split test
            // (CssLayoutEngineBidiTests.RtlParagraph_DigitRunWithNoSurroundingWhitespace_SplitsIntoItsOwnWord)
            // covers.
            var g = Render("""<text x="10" y="50" font-size="20" direction="rtl" unicode-bidi="bidi-override">(AB)</text>""");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Equal("(BA)", draw.Text);
            // '(' at the painted string's start stands in for the logical closing ')', and vice versa
            // for the trailing ')' - logicalText must be positionally aligned with draw.Text, not simply
            // the original "(AB)" left as-is.
            Assert.Equal(")BA(", draw.LogicalText);
        }

        [Fact]
        public void Text_ExplicitRotatePerCharacter_MirroredPunctuation_LogicalTextIsPerCharacterAligned()
        {
            // An explicit rotate="" forces PaintRotatedGlyph's own single-glyph-per-DrawString path
            // (distinct from PaintGlyphs' batched-run path the test above covers) - each call's
            // logicalText must be that one glyph's own true logical source (GlyphInfo.LogicalGlyph),
            // not a whole-batch string.
            var g = Render(
                """<text x="10" y="50" font-size="20" direction="rtl" unicode-bidi="bidi-override" rotate="10 10 10 10">(AB)</text>""");

            // One DrawString call per character, in painted (visual, post-reorder) order: '(' 'B' 'A' ')'.
            // 'B'/'A' were never mirrored, so GlyphInfo.LogicalGlyph (unlike HTML's whole-word logicalText)
            // stays null for them - there is nothing distinct to recover per character, and CharacterMapInfo
            // treats null the same as "identical to what's painted".
            Assert.Equal(4, g.DrawStringCalls.Count);
            Assert.Equal([("(", ")"), ("B", null), ("A", null), (")", "(")],
                g.DrawStringCalls.Select(c => (c.Text, c.LogicalText)));
        }

        [Fact]
        public void Text_DirectionLtr_PlainContent_HasNoLogicalTextOverride()
        {
            // The overwhelming common case: nothing was mirrored, so there is nothing to recover.
            var g = Render("""<text x="10" y="50" font-size="20">AB CD</text>""");

            var draw = Assert.Single(g.DrawStringCalls);
            Assert.Null(draw.LogicalText);
        }

        [Fact]
        public void TSpan_UnicodeBidiIsolate_DoesNotLeakIntoSurroundingLtrText()
        {
            // An isolated RTL tspan's own reordering must not affect how the surrounding LTR text's own
            // words are ordered - mirrors CssLayoutEngineBidiTests' <bdi> isolation test for HTML.
            var g = Render(
                """<text x="10" y="50" font-size="20">before <tspan unicode-bidi="isolate" direction="rtl">שלום עולם</tspan> after</text>""");

            var texts = g.DrawStringCalls.Select(c => c.Text).ToList();

            // "before"/"after" are painted in their own authored (unreversed) form...
            Assert.Contains(texts, t => t.Contains("before"));
            Assert.Contains(texts, t => t.Contains("after"));

            // ...while the isolated tspan's own two words run from right to left, between the two.
            var hebrew = Assert.Single(g.DrawStringCalls, call => call.Text == "שלום עולם");
            Assert.True(hebrew.Features!.Value.ReverseForDisplay);
            Assert.Equal([hebrew], g.DrawStringCalls.Where(call => call.Features?.ReverseForDisplay ?? false));
            Assert.Equal(["before", "שלום עולם", "after"], g.DrawStringCalls.OrderBy(call => call.PaintPoint.X).Select(call => call.Text.Trim()).Where(text => text.Length > 0));
        }

        [Fact]
        public void ATSpanAroundAllOfAnother_IsTheOuterOneOfTheTwo()
        {
            // An isolate from left to right in an override from right to left keeps its text as it is. The other way round the override would turn the letters.
            var g = Render("""<text x="10" y="50" font-size="20"><tspan unicode-bidi="bidi-override" direction="rtl"><tspan unicode-bidi="isolate" direction="ltr">ab</tspan></tspan></text>""");

            Assert.Equal("ab", string.Concat(g.DrawStringCalls.OrderBy(call => call.PaintPoint.X).Select(call => call.Text)));
        }

        [Fact]
        public void Text_BidiOverrideReversesGlyphsOfDifferingAdvance_NoGapOrOverlap()
        {
            // Reflecting a run about its own content span (each glyph's own Advance and its own offset
            // from the run's start), not reusing the logical-order Px of whichever glyph used to occupy
            // a list position, is what keeps this correct once glyph advances differ within a run - here
            // by giving the two tspans very different font sizes. A regression shows up as a gap or
            // overlap between the two runs, not merely as the wrong left-to-right order.
            var g = Render(
                """<text x="10" y="60" direction="rtl" unicode-bidi="bidi-override">""" +
                """<tspan font-size="40">AA</tspan><tspan font-size="10">BB</tspan></text>""");

            Assert.Equal(2, g.DrawStringCalls.Count);
            var bb = Assert.Single(g.DrawStringCalls, c => c.Text == "BB");
            var aa = Assert.Single(g.DrawStringCalls, c => c.Text == "AA");

            // "BB" (logically last, small font) is visually first; "AA" (logically first, large font)
            // immediately follows it with no gap and no overlap.
            var bbAdvance = g.MeasureString("BB", bb.Font).Width;
            Assert.Equal(bb.PaintPoint.X + bbAdvance, aa.PaintPoint.X, 1);
        }
    }
}

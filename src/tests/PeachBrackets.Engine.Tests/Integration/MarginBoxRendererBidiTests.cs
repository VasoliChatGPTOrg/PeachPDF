using PeachBrackets.Css;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Real UAX#9 resolution (reorder + mirror) of a page margin box's resolved <c>content</c> text. A margin box lays its text out as the lines of a block (css-page-3 section 5.1, part of
    /// BookProof issue 450), so it is drawn as the text of the page is: each word on its own, a word of a right-to-left script in the order it is read in, with the font told to turn its
    /// glyphs round. The whole line was one string before, reversed by the renderer.
    /// </summary>
    public class MarginBoxRendererBidiTests
    {
        [Fact]
        public async Task DirectionRtl_RealHebrewContent_IsReorderedAndMirrored()
        {
            var drawn = await DrawnAsync("שלום עולם", ParseDeclarations("direction: rtl;"));

            // From left to right: the word that is read last comes first.
            Assert.Equal(["עולם", "שלום"], drawn.Select(word => word.Text));
            Assert.All(drawn, IsTurnedRound);
        }

        [Fact]
        public async Task DirectionRtl_PlainLatinContent_StaysLogical()
        {
            var drawn = await DrawnAsync("Page 1", ParseDeclarations("direction: rtl;"));

            Assert.Equal(["Page", "1"], drawn.Select(word => word.Text));
            Assert.All(drawn, IsAsItWasWritten);
        }

        [Fact]
        public async Task DirectionUnset_FallsBackToPageContextDirection()
        {
            // The word that is read first stands at the right where the page is read from the right, and at the left where it is not.
            const string Text = "abc אב";

            var rtl = await DrawnAsync(Text, ParseDeclarations("content: \"x\";"), ParseDeclarations("direction: rtl;"));
            var ltr = await DrawnAsync(Text, ParseDeclarations("content: \"x\";"));

            Assert.Equal(["abc", "אב"], ltr.Select(word => word.Text));
            Assert.Equal(["אב", "abc"], rtl.Select(word => word.Text));
        }

        [Fact]
        public async Task DirectionLtr_PlainLatinContent_IsUnaffected()
        {
            // A paragraph's own direction mainly governs its base embedding level/alignment, not whether
            // strong-script content within it reorders - real RTL-script text (see the Hebrew case above)
            // still reorders under direction: ltr too (UAX#9 I1 bumps R characters up to an odd level
            // regardless of the paragraph's own even base level). Plain Latin content, having nothing to
            // reorder either way, is the genuinely unaffected case.
            var drawn = await DrawnAsync("Page 1", ParseDeclarations("direction: ltr;"));

            Assert.Equal(["Page", "1"], drawn.Select(word => word.Text));
            Assert.All(drawn, IsAsItWasWritten);
        }

        [Fact]
        public async Task DirectionRtl_MirroredPunctuation_LogicalTextIsPositionallyAlignedNotJustReversed()
        {
            // Parens are mirrorable - '(' becomes ')' and vice versa, not just repositioned. The logical
            // text must be positionally aligned with the *visual* result (each position holding the true
            // character whose mirrored image is painted there), not simply the original string
            // reversed-and-left-at-that. Around Latin letters, for a word of a right-to-left script is
            // given to the font as it is read.
            var drawn = await DrawnAsync("(AB)", ParseDeclarations("direction: rtl;"));

            Assert.Equal(["(", "AB", ")"], drawn.Select(part => part.Text));
            Assert.Equal([")", null, "("], drawn.Select(part => part.LogicalText));
        }

        [Fact]
        public async Task MixedDirectionRuns_KeepTheTextOfEachWord()
        {
            // The characters of a line with a Latin word in it could not be recovered when it was drawn as one string.
            var drawn = await DrawnAsync("שלום Latin עולם", ParseDeclarations("direction: rtl;"));

            Assert.Equal(["עולם", "Latin", "שלום"], drawn.Select(word => word.Text));
            IsTurnedRound(drawn[0]);
            IsAsItWasWritten(drawn[1]);
            IsTurnedRound(drawn[2]);
        }

        private static void IsTurnedRound(TestRecordingGraphics.DrawStringCall word) => Assert.True(word.Features!.Value.ReverseForDisplay);

        private static void IsAsItWasWritten(TestRecordingGraphics.DrawStringCall word)
        {
            Assert.Null(word.LogicalText);
            Assert.False(word.Features is { ReverseForDisplay: true });
        }

        private static Task<List<TestRecordingGraphics.DrawStringCall>> DrawnAsync(string text, StyleDeclaration style, StyleDeclaration? pageStyle = null) =>
            MarginBoxTextHarness.DrawnAsync(text, style, pageStyle);

        private static StyleDeclaration ParseDeclarations(string css) =>
            new StylesheetParser().Parse($"@page {{ @top-left {{ {css} }} }}")
                .Rules.OfType<PageRule>().Single().Margins.Single().Style;
    }
}

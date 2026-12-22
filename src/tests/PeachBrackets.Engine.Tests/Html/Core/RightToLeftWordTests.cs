using PeachBrackets.Html.Dom;
using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Html.Core
{
    /// <summary>
    /// The rules of a font name the letters of a right-to-left script in the order they are read: which of them join or become one glyph, which pair is kerned, which letter a vowel point stands on.
    /// So a word of such letters keeps its text, and only its glyphs are turned round for display, wherever the word is painted, cut, marked or stacked. The canvas of these tests makes every
    /// character 0.6 em wide, 6 units here.
    /// </summary>
    public class RightToLeftWordTests
    {
        private const string Pointed = "\u05E9\u05C1\u05B8\u05DC\u05D5\u05B9\u05DD"; // shalom with its points

        [Theory]
        [InlineData("dir='rtl'", Pointed)]
        [InlineData("dir='rtl'", "\u05E9\u05DC\u05D5\u05DD")]
        [InlineData("", Pointed)] // the letters run from right to left in a paragraph from left to right as well
        public async Task AHebrewWord_IsDrawnInTheOrderItIsRead(string attributes, string word)
        {
            var draw = Assert.Single((await PaintAsync($"<p id='p' {attributes}>{word}</p>")).DrawStringCalls);

            Assert.Equal((word, null), (draw.Text, draw.LogicalText));
            Assert.Equal(("hebr", true), (draw.Features!.Value.ScriptTag, draw.Features.Value.ReverseForDisplay));
        }

        [Fact]
        public async Task ALatinWordTurnedRoundByAnOverride_IsReversedFirst()
        {
            // It is set as the left-to-right text that it looks like, and an accent goes with its letter.
            var draw = Assert.Single((await PaintAsync("<p id='p'><bdo dir='rtl'>cafe\u0301s</bdo></p>")).DrawStringCalls);

            Assert.Equal(("se\u0301fac", "se\u0301fac"), (draw.Text, draw.LogicalText));
            Assert.False(draw.Features?.ReverseForDisplay ?? false);
        }

        [Theory]
        [InlineData("rtl", "\u05D0\u05D1\u05D2\u05D3")] // the beginning of the word, which is at the right, where the line begins
        [InlineData("ltr", "\u05DB\u05DC\u05DE\u05E0")] // the end of the word, which is at the left
        public async Task AnEllipsis_LeavesTheLettersAtTheStartOfTheLine(string direction, string kept)
        {
            const string word = "\u05D0\u05D1\u05D2\u05D3\u05D4\u05D5\u05D6\u05D7\u05D8\u05D9\u05DB\u05DC\u05DE\u05E0";
            var drawn = (await PaintAsync($"<p id='p' style='direction:{direction};width:33pt;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{word}</p>")).DrawStringCalls;

            Assert.Equal([kept, "\u2026"], drawn.Select(call => call.Text));
            Assert.True(drawn[0].Features!.Value.ReverseForDisplay);
            Assert.Equal(direction == "rtl", drawn[1].PaintPoint.X < drawn[0].PaintPoint.X);
        }

        [Theory]
        [InlineData("rtl", ArabicJoiningForm.Init, ArabicJoiningForm.Medi)]
        [InlineData("ltr", ArabicJoiningForm.Medi, ArabicJoiningForm.Fina)]
        public async Task ALetterNextToAnEllipsis_KeepsTheFormItHasInTheWholeWord(string direction, ArabicJoiningForm first, ArabicJoiningForm last)
        {
            // Eight letters beh. The one at the cut still joins the one that is not shown.
            var word = new string('\u0628', 8);
            var drawn = (await PaintAsync($"<p id='p' style='direction:{direction};width:33pt;white-space:nowrap;overflow:hidden;text-overflow:ellipsis'>{word}</p>")).DrawStringCalls;

            Assert.Equal([word[..4], "\u2026"], drawn.Select(call => call.Text));
            Assert.Equal([first, ArabicJoiningForm.Medi, ArabicJoiningForm.Medi, last], drawn[0].Features!.Value.JoiningForms!);
        }

        [Fact]
        public async Task TheFirstLinesOwnTextTransform_LeavesAWordInTheOrderItIsRead()
        {
            // Issue #553 is the same for a word an override turns round (FirstLinePseudoElementIntegrationTests).
            var painted = await PaintAsync("<style>p::first-line { text-transform: uppercase }</style><p id='p' dir='rtl'>\u05D0\u05D1 ab</p>");

            Assert.Equal([("\u05D0\u05D1", true), ("AB", false)], painted.WordDrawStringCalls.Select(call => (call.Text, call.Features?.ReverseForDisplay ?? false)));
        }

        [Fact]
        public async Task EmphasisMarks_StandOverTheirOwnLetters()
        {
            // A letter with a point, 12 units wide on this canvas, and after it, which is to the left, one of 6 units.
            var painted = await PaintAsync("<p id='p' dir='rtl' style='text-emphasis: dot'>\u05D0\u05B8\u05D1</p>");

            var word = Assert.Single(painted.DrawStringCalls, call => call.Text == "\u05D0\u05B8\u05D1");
            var marks = painted.DrawStringCalls.Where(call => call != word).Select(call => Math.Round(call.PaintPoint.X + call.Size.Width / 2 - word.PaintPoint.X, 3));
            Assert.Equal([12, 3], marks);
        }

        [Fact]
        public async Task InAColumn_EveryWordOfARightToLeftParagraphRunsFromItsEndToItsBeginning()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(Html("<p id='p' dir='rtl' style='writing-mode:vertical-rl;height:300pt'>\u05E9\u05DC\u05D5\u05DD \u05E2\u05D5\u05DC\u05DD</p>"));
            var words = Words(LayoutHarness.FindById(root, "p")!);

            // The column is read from the bottom.
            Assert.Equal(["\u05E9\u05DC\u05D5\u05DD", "\u05E2\u05D5\u05DC\u05DD"], words.Select(word => word.Text));
            Assert.True(words[0].Top > words[1].Top);
            Assert.All(words, word => Assert.True(word.DisplayOrderReversed));
        }

        [Fact]
        public async Task InAColumn_LatinWordsTurnedRoundByAnOverride_AreReversed()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(Html("<p id='p' style='writing-mode:vertical-rl;height:300pt'><bdo dir='rtl'>abc de</bdo></p>"));

            Assert.Equal(["cba", "ed"], Words(LayoutHarness.FindById(root, "p")!).Select(word => word.Text));
        }

        [Fact]
        public async Task UprightLettersInAColumn_AreStackedFromTheLastOne()
        {
            var painted = await PaintAsync("<p id='p' dir='rtl' style='writing-mode:vertical-rl;text-orientation:upright;height:300pt'>\u05D0\u05D1\u05B8\u05D2</p>");

            Assert.Equal(["\u05D2", "\u05D1\u05B8", "\u05D0"], painted.DrawStringCalls.OrderBy(call => call.PaintPoint.Y).Select(call => call.Text));
        }

        private static string Html(string body) => LayoutHarness.Wrap($"<style>p {{ font-size: 10pt }}</style>{body}");

        private static async Task<TestRecordingGraphics> PaintAsync(string body)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(Html(body));
            var canvas = new TestRecordingGraphics();
            FragmentPaintHarness.PaintBox(container, LayoutHarness.FindById(root, "p")!, canvas);
            return canvas;
        }

        private static List<CssRectWord> Words(CssBox box) => [.. box.Words.OfType<CssRectWord>().Where(word => !word.IsLineBreak), .. box.Boxes.SelectMany(Words)];
    }
}

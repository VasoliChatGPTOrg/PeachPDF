using PeachBrackets;
using PeachPDF.Rendering;
using PeachDrawing.Core;
using PeachPDF;
using PeachDrawing.PDF;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachDrawing.PDF.Engine.Drawing;
using PeachDrawing.Text.Unicode;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Regression coverage for real automatic hyphenation (<c>hyphens: auto</c>). Previously there was
    /// no hyphenation engine at all — <c>auto</c> behaved identically to <c>manual</c> (soft-hyphen-only,
    /// see <see cref="HyphensIntegrationTests"/>). Per the CSS Text spec, automatic hyphenation requires
    /// knowing the text's language; a document with no <c>lang</c> and no
    /// <see cref="PdfGenerateConfig.DefaultLanguage"/> fallback correctly does NOT get automatic
    /// hyphenation — this is intentional spec-compliant behavior, not a gap, so several tests here
    /// specifically confirm the no-language case stays a no-op.
    /// </summary>
    public class AutoHyphenationIntegrationTests
    {
        [Fact]
        public async Task HyphensAuto_WithKnownLanguage_LongWordSplitsWithHyphenGlyph()
        {
            // "antidisestablishmentarianism" doesn't fit in a narrow column at all; with a known
            // language it must hyphenate (multiple fragments, one ending in a literal "-") instead of
            // just overflowing.
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:80px;hyphens:auto\">antidisestablishmentarianism</p></body></html>");

            Assert.True(box.Words.Count > 1, "expected the word to be split into multiple fragments");
            Assert.Contains(box.Words, w => w.Text!.EndsWith('-'));
        }

        [Fact]
        public async Task HyphensAuto_BreakPointIsAnActualHyphenationEngineCandidate()
        {
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:80px;hyphens:auto\">antidisestablishmentarianism</p></body></html>");

            var candidates = Hyphenator.FindBreakPoints("antidisestablishmentarianism", "en");
            var firstFragmentLength = box.Words[0].Text!.TrimEnd('-').Length;

            Assert.Contains(firstFragmentLength, candidates);
        }

        [Fact]
        public async Task HyphensAuto_NoLanguageAnywhere_DoesNotHyphenate_Regression()
        {
            // Per spec: hyphens:auto with an unknown language must behave like manual, i.e. no
            // algorithmic hyphenation. This is the exact shape of css4.pub's real dictionary page (no
            // <html lang>, hyphens:auto, zero soft hyphens) — confirms it's a deliberate no-op, not a bug.
            var box = await FindWordsBoxAsync(
                "<html><body><p id=\"p\" style=\"width:80px;hyphens:auto\">antidisestablishmentarianism</p></body></html>");

            Assert.Single(box.Words);
            Assert.Equal("antidisestablishmentarianism", box.Words[0].Text);
        }

        [Fact]
        public async Task HyphensAuto_NoCandidateFitsTheRestOfTheLine_WordMovesWhole()
        {
            // Regression coverage for TryHyphenateWord's fallback when hyphenation candidates genuinely
            // exist but every one of them is still wider than the sliver of line space actually available
            // behind the word before - the word must move to the next line whole (ordinary wrapping)
            // rather than forcing an ill-fitting split.
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:300px;font:12px sans-serif;hyphens:auto\"><span style=\"display:inline-block;width:298px\"></span>antidisestablishmentarianism</p></body></html>");

            Assert.Equal("antidisestablishmentarianism", Assert.Single(box.Words).Text);
        }

        [Fact]
        public async Task HyphensAuto_NoCandidateFitsAWholeLine_WordEndsAtEveryCandidate()
        {
            // css-text-3 section 5: every hyphenation opportunity is a place the line may end, so a word that has no better
            // line to go to overflows by as little as it can. Chromium ends such a line at the first opportunity too; the word stayed whole here before.
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:2px;hyphens:auto\">antidisestablishmentarianism</p></body></html>");

            Assert.Equal(Hyphenator.FindBreakPoints("antidisestablishmentarianism", "en").Count + 1, box.Words.Count);
            Assert.Equal("antidisestablishmentarianism", string.Concat(box.Words.Select(word => word.Text!.TrimEnd('-'))));
            Assert.Equal(box.Words.Count, box.ParentBox!.LineBoxes.Count);
        }

        [Fact]
        public async Task HyphensAuto_ShortWordThatFits_IsNeverSplit()
        {
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:400px;hyphens:auto\">hyphenation</p></body></html>");

            Assert.Single(box.Words);
            Assert.Equal("hyphenation", box.Words[0].Text);
        }

        [Theory]
        [InlineData("sr", "neprijateljstvo")]
        [InlineData("sr-Latn", "neprijateljstvo")]
        [InlineData("sr", "непријатељство")]
        [InlineData("sr-Cyrl", "непријатељство")]
        public async Task HyphensAuto_SerbianInEitherScript_SplitsTheWordOfAnElementTaggedWithIt(string language, string word)
        {
            // The paragraph's own lang, inside an English document, picks the Serbian patterns for the script the word is written in.
            // A Latin word tagged "sr" or "sr-Latn" used to get the Cyrillic patterns and stay whole.
            var box = await FindWordsBoxAsync(
                $"<html lang=\"en\"><body><p id=\"p\" lang=\"{language}\" style=\"width:40px;hyphens:auto\">{word}</p></body></html>");

            Assert.True(box.Words.Count > 1, "expected the word to be split into multiple fragments");
            Assert.EndsWith("-", box.Words[0].Text);
            Assert.Contains(box.Words[0].Text!.TrimEnd('-').Length, Hyphenator.FindBreakPoints(word, language));
        }

        [Theory]
        [InlineData("sr", "neprijateljstvo,", 0, "neprijateljstvo")]
        [InlineData("sr", "„književnost“", 1, "književnost")]
        [InlineData("sr", "непријатељство.", 0, "непријатељство")]
        [InlineData("en", "“hyphenation,”", 1, "hyphenation")]
        [InlineData("en", "hyphenation’", 0, "hyphenation")]
        [InlineData("en", "(hyphenation)", 1, "hyphenation")]
        [InlineData("en", "hyphenation", 0, "hyphenation")]
        public async Task HyphensAuto_PunctuationAroundTheWord_IsSetAsideAndTheLettersAreHyphenated(string language, string text, int lettersStart, string letters)
        {
            // The line breaker cuts a word with its punctuation, and the patterns reject anything but letters: such a word used to get no
            // candidates at all. Now the letters are hyphenated, the candidates are offsets into the word as it stands, and its text and source
            // offsets are left alone. A bare word gets exactly the candidates it always did.
            var box = await FindWordsBoxAsync(
                $"<html lang=\"{language}\"><body><p id=\"p\" style=\"width:400px;hyphens:auto\">{text}</p></body></html>");

            var word = Assert.Single(box.Words);
            Assert.Equal(text, word.Text);
            Assert.Equal(0, word.SourceStart);
            Assert.Equal(text.Length, word.SourceLength);
            var expected = Hyphenator.FindBreakPoints(letters, language).Select(point => lettersStart + point).ToArray();
            Assert.NotEmpty(expected);
            Assert.Equal(expected, word.HyphenationCandidates);
        }

        [Theory]
        [InlineData("sr", "neprijateljstvo,", 0, "neprijateljstvo")]
        [InlineData("sr", "„književnost“", 1, "književnost")]
        [InlineData("sr", "непријатељство.", 0, "непријатељство")]
        public async Task HyphensAuto_AWordWithPunctuation_SplitsInsideItsLetters(string language, string text, int lettersStart, string letters)
        {
            var box = await FindWordsBoxAsync(
                $"<html lang=\"{language}\"><body><p id=\"p\" style=\"width:40px;hyphens:auto\">{text}</p></body></html>");

            // Each line but the last ends with a hyphen at one of the letters' candidates; the punctuation stays with the letters beside it.
            var fragments = box.Words.Select(w => w.Text!).ToArray();
            Assert.True(fragments.Length > 1, "expected the word to be split into multiple fragments");
            Assert.All(fragments[..^1], fragment => Assert.EndsWith("-", fragment));
            Assert.Equal(text, string.Concat(fragments[..^1].Select(fragment => fragment[..^1])) + fragments[^1]);
            var candidates = Hyphenator.FindBreakPoints(letters, language).Select(point => lettersStart + point).ToArray();
            Assert.Contains(fragments[0].Length - 1, candidates);
        }

        [Fact]
        public async Task HyphensAuto_ASoftHyphenInAWordWithPunctuation_IsStillTheOnlyCandidate()
        {
            // A word with a soft hyphen breaks there and nowhere else, as before: the offset counts the opening quote, not the soft hyphen.
            var box = await FindWordsBoxAsync(
                "<html lang=\"sr\"><body><p id=\"p\" style=\"width:400px;hyphens:auto\">„knji\u00ADževnost“</p></body></html>");

            var word = Assert.Single(box.Words);
            Assert.Equal("„književnost“", word.Text);
            Assert.Equal([5], word.HyphenationCandidates);
        }

        [Fact]
        public async Task HyphensManual_NoSoftHyphen_IgnoresDocumentLanguage_Regression()
        {
            // hyphens:manual must never consult HyphenationEngine, even with a known document language -
            // only an explicit soft hyphen is a break opportunity in manual mode.
            var box = await FindWordsBoxAsync(
                "<html lang=\"en\"><body><p id=\"p\" style=\"width:80px;hyphens:manual\">antidisestablishmentarianism</p></body></html>");

            Assert.Single(box.Words);
            Assert.Equal("antidisestablishmentarianism", box.Words[0].Text);
        }

        // ── HtmlContainerInt.DocumentLanguage ────────────────────────────────────

        [Theory]
        [InlineData("<html lang=\"is\">", "is")]
        [InlineData("<html lang=\"en-US\">", "en-US")]
        [InlineData("<html>", null)]
        public async Task DocumentLanguage_ReflectsHtmlLangAttribute(string htmlOpenTag, string? expected)
        {
            var renderContext = new HtmlRenderContext();
            var container = new HtmlContainerInt(renderContext);
            await container.SetHtml($"{htmlOpenTag}<body><p>text</p></body></html>", null);

            Assert.Equal(expected, container.DocumentLanguage);
        }

        // ── PdfGenerateConfig.DefaultLanguage fallback (PdfGenerator.ToDocumentOptions) ─

        [Fact]
        public async Task DefaultLanguage_FillsInOnlyWhenDocumentDeclaresNone()
        {
            var renderContext = new HtmlRenderContext();
            var config = new PdfGenerateConfig { DefaultLanguage = "en-US" };

            using var document = await HtmlDocument.LoadAsync("<html><body>text</body></html>", renderContext, PdfGenerator.ToDocumentOptions(config, new Size(600, 800)));

            Assert.Equal("en-US", document.Language);
        }

        [Fact]
        public async Task DefaultLanguage_DoesNotOverrideDocumentsOwnLang()
        {
            var renderContext = new HtmlRenderContext();
            var config = new PdfGenerateConfig { DefaultLanguage = "en-US" };

            using var document = await HtmlDocument.LoadAsync("<html lang=\"is\"><body>text</body></html>", renderContext, PdfGenerator.ToDocumentOptions(config, new Size(600, 800)));

            Assert.Equal("is", document.Language);
        }

        [Fact]
        public async Task DefaultLanguage_Unset_LeavesLanguageNull_WhenDocumentDeclaresNone()
        {
            var renderContext = new HtmlRenderContext();
            var config = new PdfGenerateConfig();

            using var document = await HtmlDocument.LoadAsync("<html><body>text</body></html>", renderContext, PdfGenerator.ToDocumentOptions(config, new Size(600, 800)));

            Assert.Null(document.Language);
        }

        [Fact]
        public async Task DefaultLanguage_IsKnownWhenTheWordsAreCut_SoItEnablesAutomaticHyphenation()
        {
            // The words of every text box are cut when the document is parsed, so the fallback language has to be there by then,
            // not applied afterwards: with none, the same document is not hyphenated at all.
            const string html = "<html><body><p id=\"p\" style=\"width:80px;hyphens:auto\">antidisestablishmentarianism</p></body></html>";

            var (withDefault, _) = await PeachBrackets.Engine.Tests.TestSupport.PdfGeneratorLayoutHarness.LayoutAsync(
                html, new PdfGenerateConfig { PageSize = PageSize.A4, DefaultLanguage = "en" });
            var (without, _) = await PeachBrackets.Engine.Tests.TestSupport.PdfGeneratorLayoutHarness.LayoutAsync(html, new PdfGenerateConfig { PageSize = PageSize.A4 });

            var hyphenated = PeachBrackets.Engine.Tests.TestSupport.LayoutHarness.FindById(withDefault, "p")!;
            Assert.Contains(PeachBrackets.Engine.Tests.TestSupport.LayoutHarness.Descendants(hyphenated).SelectMany(b => b.Words), w => w.Text!.EndsWith('-'));

            var plain = PeachBrackets.Engine.Tests.TestSupport.LayoutHarness.FindById(without, "p")!;
            Assert.DoesNotContain(PeachBrackets.Engine.Tests.TestSupport.LayoutHarness.Descendants(plain).SelectMany(b => b.Words), w => w.Text!.EndsWith('-'));
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private static async Task<CssBox> FindWordsBoxAsync(string html)
        {
            var renderContext = new HtmlRenderContext();
            renderContext.PixelsPerPoint = 1.0;
            var container = new HtmlContainerInt(renderContext);
            await container.SetHtml(html, null);

            var size = new Size(595, 842);
            container.PageSize = PeachBrackets.Utilities.Utils.ToPixels(size, 1.0);
            container.MaxSize = PeachBrackets.Utilities.Utils.ToPixels(size, 1.0);

            using var graphics = PdfCanvas.CreateMeasuring(renderContext, size);
            await container.PerformLayout(graphics);

            Assert.NotNull(container.Root);
            var element = FindById(container.Root!, "p")!;
            return element.Words.Count > 0 ? element : element.Boxes.First(b => b.Words.Count > 0);
        }

        private static CssBox? FindById(CssBox box, string id)
        {
            var val = box.HtmlTag?.TryGetAttribute("id", "");
            if (val != null && val.Equals(id, System.StringComparison.OrdinalIgnoreCase))
                return box;
            foreach (var child in box.Boxes)
            {
                var found = FindById(child, id);
                if (found != null) return found;
            }
            return null;
        }
    }
}

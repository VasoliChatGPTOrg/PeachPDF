using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachDrawing.Core;
using PeachPDF.Rendering;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Html.Core
{
    /// <summary>
    /// A letter written with its accents after it, an "s" and a caron, is one character wherever the layout deals with single characters: it is set in one font, which is one that can draw
    /// all of it (CSS Fonts 4 section 5.3, cluster matching), it is cut off or kept whole, and it has one place in a column of upright letters.
    /// </summary>
    public class CombiningMarkLayoutTests
    {
        private const string Accented = "s\u030C"; // š

        private static readonly byte[] Source = File.ReadAllBytes(BundledFonts.Ttf);

        [Fact]
        public async Task AFontThatHasTheLetterButNotItsAccent_GivesWayToTheNextOneForBoth()
        {
            // As most text fonts, but without the accented letter too: the letter alone would be printed without its accent.
            var paragraph = await LayoutAsync("ko" + Accented + "o", "", ("Bare", Without('š', '\u030C')), ("Whole", Source));

            Assert.Equal([("ko", "Bare"), (Accented, "Whole"), ("o", "Bare")], paragraph.Runs);
            Assert.All(paragraph.Words.Skip(1), word => Assert.True(word.SuppressWrapBefore, "no line may begin inside the word"));
        }

        [Fact]
        public async Task AFontThatHasTheAccentedLetter_DrawsItItself()
        {
            // It has no accents, but "š" is all it takes.
            var paragraph = await LayoutAsync("ko" + Accented + "o", "", ("Bare", Without('\u030C')), ("Whole", Source));

            Assert.False(Assert.Single(paragraph.Words).UsesPerCodepointFont);
        }

        [Fact]
        public async Task TheAccentedLetterOfAFamilySplitByUnicodeRange_ComesFromTheFileDeclaredForIt()
        {
            // The usual web font: the letters of English in one file, those of Central Europe in another, and the accents alone in neither. That the first file has a "š" counts for nothing.
            var words = await SplitFamilyAsync("ko" + Accented + "o", ("U+0-FF", Without('\u030C')), ("U+100-17F", File.ReadAllBytes(BundledFonts.Otf)));

            Assert.Equal([("ko", English), (Accented, CentralEuropean), ("o", English)], words);
        }

        [Fact]
        public async Task AnAccentDeclaredForSeveralFilesOfAFamily_StaysWithItsLetter()
        {
            // A macron goes with the letters of every file. The family has one file that is asked for it, and it need not be the one with the letter.
            (string, byte[]) english = ("U+0-FF, U+304", Source), centralEuropean = ("U+100-17F, U+304", File.ReadAllBytes(BundledFonts.Otf));

            Assert.Equal([("q\u0304", English)], await SplitFamilyAsync("q\u0304", english, centralEuropean));
            Assert.Equal([("q\u0304", English)], await SplitFamilyAsync("q\u0304", centralEuropean, english));
        }

        [Fact]
        public async Task AnAccentNoFontHasTogetherWithItsLetter_IsDrawnNevertheless()
        {
            // A letter of a private font, and another font for its accent. The accent takes no room on the line, which is no reason to leave it out.
            const string letter = "\uE123", mark = "\u030C";
            var letters = SyntheticCharacterMap.With(Source, rune => rune.Value == mark[0], (letter[0], TypefaceFixtures.Shared(BundledFonts.Ttf).GlyphOf('x')));
            var paragraph = await LayoutAsync(letter + mark, "", ("Letters", letters), ("Marks", Source));

            Assert.Equal([(letter, "Letters"), (mark, "Marks")], paragraph.Runs);
            Assert.Equal(0, paragraph.Words[1].Width);
            Assert.Equal([letter, mark], paragraph.Painted());
        }

        [Fact]
        public async Task SynthesizedSmallCapitals_KeepTheAccentWithItsLetter()
        {
            // The bundled Liberation Sans has no small capitals of its own.
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<p id='p' style=\"font-family:'Liberation';font-variant:small-caps\">Ko{Accented}o</p>"),
                configureRenderContext: context => BundledFonts.RegisterFont(context, BundledFonts.LiberationSans, "Liberation"));
            var words = Words(root);

            Assert.Equal(["K", "OS\u030CO"], words.Select(word => word.Text));
            Assert.Equal([1.0, CssBox.SmallCapsFontScale], words.Select(word => word.FontSizeScale));
        }

        [Fact]
        public async Task ALetterCutOffByAnEllipsis_TakesItsAccentWithIt()
        {
            var text = string.Concat(Enumerable.Repeat(Accented, 40));
            for (var width = 40; width < 52; width += 3)
            {
                var drawn = (await LayoutAsync(text, $"width:{width}pt;white-space:nowrap;overflow:hidden;text-overflow:ellipsis", ("Whole", Source))).Painted();

                Assert.Equal(2, drawn.Count);
                Assert.Equal("…", drawn[1]);
                Assert.EndsWith(Accented, drawn[0]);
            }
        }

        [Fact]
        public async Task UprightVerticalText_HasOnePlaceForALetterAndItsAccent()
        {
            const string style = "writing-mode:vertical-rl;text-orientation:upright;letter-spacing:3pt";
            var accented = await LayoutAsync("ae\u0301b", style, ("Whole", Source));
            var plain = await LayoutAsync("aeb", style, ("Whole", Source));

            Assert.Equal(["a", "e\u0301", "b"], accented.Painted());
            Assert.Equal(Assert.Single(plain.Words).Height, Assert.Single(accented.Words).Height, 6);
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        /// <summary>A laid out paragraph, with the names under which the test added the fonts of its stack, by the key of the face.</summary>
        private sealed record Paragraph(CssBox Box, HtmlContainerInt Container, Dictionary<string, string> Families)
        {
            public List<CssRectWord> Words { get; } = CombiningMarkLayoutTests.Words(Box);

            /// <summary>Every stretch of the text that is set in one font, and the name of that font.</summary>
            public IEnumerable<(string Text, string Family)> Runs => Words.Select(word => (word.Text, Families[FontOf(word).FaceKey]));

            /// <summary>The texts the paragraph is painted with, one for each call that draws any.</summary>
            public List<string> Painted()
            {
                var canvas = new RecordingGraphics(new HtmlRenderContext()) { MeasureStringOverride = (text, _, _) => new Size(text.Length * 6.0, 12) };
                FragmentPaintHarness.PaintBox(Container, Box, canvas);
                return [.. canvas.DrawnStrings.Select(drawn => drawn.Text)];
            }
        }

        private static byte[] Without(params char[] characters) => SyntheticCharacterMap.Without(Source, rune => characters.Any(character => character == rune.Value));

        private static readonly string English = TypefaceFixtures.FamilyNameOf(BundledFonts.Ttf), CentralEuropean = TypefaceFixtures.FamilyNameOf(BundledFonts.Otf);

        /// <summary>The runs of a text set in a family of several files that are each declared for some characters, and the name each file has for itself.</summary>
        private static async Task<List<(string? Text, string Name)>> SplitFamilyAsync(string text, params (string Range, byte[] Data)[] files)
        {
            var faces = files.Select(file => $"@font-face {{ font-family: 'Split'; src: url('data:font/opentype;base64,{Convert.ToBase64String(file.Data)}'); unicode-range: {file.Range}; }}");
            var html = $"<style>{string.Join('\n', faces)}</style><p id='p' style=\"font-family:'Split'\">{text}</p>";
            var words = Words((await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(html))).Root);
            return [.. words.Select(word => (word.Text, FontOf(word).Typeface!.FamilyName))];
        }

        private static Font FontOf(CssRectWord word) => word.OwnerBox.ActualFontAt(word.Text!, 0, word.FontSizeScale).Font;

        private static List<CssRectWord> Words(CssBox box) => [.. box.Words.OfType<CssRectWord>().Where(word => word.Text != "\n"), .. box.Boxes.SelectMany(Words)];

        /// <summary>A paragraph set in a stack of the given fonts, in their order.</summary>
        private static async Task<Paragraph> LayoutAsync(string text, string style, params (string Family, byte[] Data)[] fonts)
        {
            HtmlRenderContext? context = null;
            var stack = string.Join(", ", fonts.Select(font => $"'{font.Family}'"));
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<p id='p' style=\"font-family:{stack};font-size:14pt;{style}\">{text}</p>"), configureRenderContext: async created =>
            {
                context = created;
                foreach (var (family, data) in fonts)
                {
                    using var stream = new MemoryStream(data);
                    await created.AddFont(stream, family);
                }
            });

            return new Paragraph(LayoutHarness.FindById(root, "p")!, container, fonts.ToDictionary(font => context!.GetFont(font.Family, 14, PaintFontStyle.Regular)!.FaceKey, font => font.Family));
        }
    }
}

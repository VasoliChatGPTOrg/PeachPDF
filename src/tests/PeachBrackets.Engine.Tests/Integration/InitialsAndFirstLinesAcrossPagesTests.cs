using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Initials, first lines and letters higher than their line where a page or a column ends. A line is on one page (css-break-3 section 4.1), with all of its letters,
    /// and an initial goes with the lines it is set into (css-inline-3 section 7). The pages here are 200pt wide and hold 100pt of text unless a test says otherwise. Each case
    /// lost a letter, drew one twice, cut one at the edge of the page or left it on another page than its paragraph before.
    /// </summary>
    public class InitialsAndFirstLinesAcrossPagesTests
    {
        private const string Text = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty";

        /// <summary>A word as a page draws it: where, and the clip it is drawn under.</summary>
        private sealed record Drawn(int Page, string Text, Rect Rect, Rect Clip);

        private static async Task<List<Drawn>> Draw(string css, string body, double pageHeight = 140)
        {
            List<Drawn> drawn = [];
            await LayoutAsync(Wrap($"<style>body{{margin:0;font:10pt/14pt Arial;width:160pt}}p{{margin:0}}{css}</style>{body}"), pageHeight: pageHeight, after: (_, container, _) =>
            {
                for (var page = 0; page < container.FragmentTree!.Fragmentainers.Count; page++)
                {
                    using var canvas = new TestRecordingGraphics();
                    FragmentPaintHarness.PaintPage(container, canvas, page);

                    var clips = new Stack<Rect>();
                    foreach (var call in canvas.Log)
                    {
                        if (call is TestRecordingGraphics.PushClipCall push) clips.Push(clips.TryPeek(out var around) ? Rect.Intersect(around, push.Rect) : push.Rect);
                        if (call is TestRecordingGraphics.PopClipCall) clips.Pop();
                        if (call is TestRecordingGraphics.DrawStringCall text && !string.IsNullOrWhiteSpace(text.Text))
                            drawn.Add(new Drawn(page, text.Text, new Rect(text.PaintPoint.X, text.PaintPoint.Y, text.Size.Width, text.Size.Height), clips.Peek()));
                    }
                }

                return Task.CompletedTask;
            });
            return drawn;
        }

        private static Drawn Only(List<Drawn> drawn, string text) => Assert.Single(drawn, d => d.Text == text);

        private static void EveryWordIsDrawnOnce(List<Drawn> drawn, string text) =>
            Assert.Equal(string.Concat(text.Split(' ').Order()), string.Concat(drawn.Select(d => d.Text).Order()));

        private static string Filler(double height) => $"<div style='height:{height}pt;background:#eee'></div>";

        // css-break-3 section 4.1, CSS 2.1 section 10.8.1: a line is as high as its line-height, and its letters may reach over it. The page's clip cut a mark above a capital
        // of the first line and the descenders of the last one.
        [Theory]
        [InlineData("6pt")]
        [InlineData("10pt")]
        public async Task TheLettersOfTheFirstAndTheLastLineOfAPageAreNotCut(string lineHeight)
        {
            var drawn = await Draw($"p{{line-height:{lineHeight};orphans:1;widows:1}}", $"<p>{Text} {Text} {Text} {Text}</p>", pageHeight: 90);

            Assert.True(drawn[^1].Page > 0);
            Assert.Contains(drawn, d => d.Rect.Top < 20);
            Assert.Contains(drawn, d => d.Rect.Bottom > 70);
            Assert.All(drawn, d => Assert.True(d.Clip.Top <= d.Rect.Top && d.Clip.Bottom >= d.Rect.Bottom, $"{d}"));
            EveryWordIsDrawnOnce(drawn, $"{Text} {Text} {Text} {Text}");
        }

        // Every change of the clip begins the text anew in the output: the words of the line share one, and a line that keeps to its page asks for none.
        [Theory]
        [InlineData("10pt", 1)]
        [InlineData("14pt", 0)]
        public async Task TheWordsOfALineShareTheirWayOverTheEdge(string lineHeight, int openings)
        {
            await LayoutAsync(Wrap($"<style>body{{margin:0;font:10pt/{lineHeight} Arial;width:160pt}}p{{margin:0}}</style><p>{Text}</p>"), pageHeight: 140, after: (_, container, _) =>
            {
                using var canvas = new TestRecordingGraphics();
                FragmentPaintHarness.PaintPage(container, canvas, 0);

                Assert.Equal(openings, canvas.Log.OfType<TestRecordingGraphics.PushClipCall>().Count(c => c.Rect.Top < 0));
                return Task.CompletedTask;
            });
        }

        // A box that goes on over the pages is still cut at each: only words that are on the page are let over its edge.
        [Fact]
        public async Task ALineThatNoPageHoldsIsCutAtThePageEdge()
        {
            var drawn = await Draw("p{font-size:150pt;line-height:150pt}", "<p>M</p>");

            Assert.All(drawn, d => Assert.True(d.Clip.Height <= 100.01));
        }

        // CSS 2.1 section 10.8.1: whether a line fits is a question of its height. Its letters reached a point over the foot, and the page was left with a line less than it holds.
        [Theory]
        [InlineData("")]
        [InlineData("columns:1;")]
        public async Task APageHoldsTheLinesThatFitIt(string container)
        {
            var drawn = await Draw("p{font-size:12pt;line-height:10pt;orphans:1;widows:1}", $"<div style='{container}'><p>{Text} {Text} {Text}</p></div>", pageHeight: 90);

            Assert.Equal(5, drawn.Where(d => d.Page == 0).Select(d => Math.Round(d.Rect.Top)).Distinct().Count());
        }

        // The mark above a letter at the top of a page reached the page before, which drew it at its foot as well.
        [Theory]
        [InlineData("p::first-letter{float:left;font-size:30pt;line-height:.7}")]
        [InlineData("p::first-letter{float:left;font-size:30pt;line-height:22pt;margin-top:-5pt}")]
        [InlineData("p::first-letter{initial-letter:2}")]
        [InlineData("p::first-letter{initial-letter:3 1}")]
        public async Task AnInitialAtTheTopOfAPageIsOnThatPageOnly(string css)
        {
            var drawn = await Draw(css, $"{Filler(95)}<p>Š{Text}</p>");

            var letter = Only(drawn, "Š");
            Assert.Equal(1, letter.Page);
            Assert.True(letter.Clip.Top <= letter.Rect.Top);
            Assert.All(drawn, d => Assert.Equal(1, d.Page));
            // The text begins beside the letter, not under it.
            Assert.True(Only(drawn, "one").Rect.Left >= letter.Rect.Right - 0.1);
        }

        // css-inline-3 section 7: the lines beside an initial go where it goes. The letter went to the next page alone, and the paragraph began without it.
        [Theory]
        [InlineData("p::first-letter{initial-letter:3}", "<p>Kone")]
        [InlineData("p::first-letter{float:left;font-size:42pt;line-height:42pt}", "<p>Kone")]
        [InlineData(".d{float:left;font-size:42pt;line-height:42pt}", "<p><span class=d>K</span>one")]
        [InlineData(".d{float:left;font-size:42pt;line-height:42pt}", "<p><span class=d><b>K</b></span>one")]
        public async Task TheLinesBesideAnInitialGoWithIt(string css, string paragraph)
        {
            // Two lines are left on the page: enough for the paragraph, not for its letter.
            var drawn = await Draw("p{orphans:1;widows:1}" + css, $"{Filler(71)}{paragraph}{Text[3..]}</p>");

            Assert.All(drawn, d => Assert.Equal(1, d.Page));
            Assert.True(Only(drawn, "one").Rect.Left >= Only(drawn, "K").Rect.Right - 0.1);

            // With room for the three lines the paragraph begins here and goes on.
            var roomy = await Draw("p{orphans:1;widows:1}" + css, $"{Filler(57)}{paragraph}{Text[3..]}</p>");
            Assert.Equal(0, Only(roomy, "K").Page);
            Assert.Equal(1, roomy[^1].Page);
        }

        // A picture or a box of text set beside a paragraph is no initial: the lines beside it stay where they are when it does not fit.
        [Fact]
        public async Task TheLinesBesideAnotherFloatDoNotGoWithIt()
        {
            var drawn = await Draw("p{orphans:1;widows:1}.d{float:left;font-size:12pt;line-height:42pt}", $"{Filler(71)}<p><span class=d>Note</span>{Text}</p>");

            Assert.Equal(0, Only(drawn, "one").Page);
        }

        // css-multicol-1 section 7: a column is no lower than the lines its paragraph keeps together. An even share of a short rest was lower than the padding above its first
        // line, and the first column showed the padding, the second the text; an initial raised over its line was cut in two by the page edge between them.
        [Theory]
        [InlineData("p{padding-top:31pt}")]
        [InlineData("p{border-top:31pt solid red}")]
        [InlineData("p::first-letter{initial-letter:3 1}")]
        public async Task AParagraphStartsAColumnWithItsFirstLine(string css)
        {
            const string first = "three four five six seven eight nine";
            // One line is enough at the foot of the page: with the orphans of two, for which there is no room, the whole container begins on the next page.
            var drawn = await Draw("p{orphans:1;widows:1}" + css, $"{Filler(52)}<div style='columns:2;column-gap:10pt'><p>Tone {first}</p><p>Kten</p></div>");

            var word = drawn.Single(d => d.Text is "Kten" or "ten");
            Assert.Equal(1, word.Page);
            Assert.True(word.Rect.Left < 100, $"{word}");
            Assert.True(word.Rect.Top > 20 + 27, $"{word}");
            Assert.All(drawn.Where(d => d.Text == "K"), d => Assert.Equal(1, d.Page));
            Assert.True(drawn.Count(d => d.Text is "K") <= 1);
        }

        // A paragraph of two columns whose words are cut for the small capitals of its first line: the parts that were made while the first column was filled, and not placed in
        // it, were drawn at the corner of the page.
        [Theory]
        [InlineData(20)]
        [InlineData(45)]
        [InlineData(70)]
        public async Task AFirstLineInSmallCapitalsInColumnsLeavesNothingBehind(double above)
        {
            var words = "Kada Je Tiha Noć Bila Nad Gradom McDonald Svetla Su Se Gasila Jedno Po Jedno Dok Je Reka Polako Nosila Lišće Prema Ušću I Dalje Sve Do Mora";
            var drawn = await Draw("p{orphans:1;widows:1}p::first-line{font-variant:small-caps}", $"{Filler(above)}<div style='columns:2;column-gap:10pt'><p>{words}</p></div>");

            Assert.Equal(string.Concat(words.ToUpperInvariant().Where(char.IsLetter).Order()), string.Concat(drawn.SelectMany(d => d.Text).Select(char.ToUpperInvariant).Where(char.IsLetter).Order()));
            Assert.All(drawn, d => Assert.True(d.Rect.Left >= 19.9 && d.Rect.Top >= 15, $"{d}"));
        }

        // A line wider than its column goes on through the gap and over the next column: each of its words is that of the column it is of, once.
        [Fact]
        public async Task AWordInTheGapBetweenColumnsIsDrawnOnce()
        {
            const string second = "sixty seventy eighty ninety";
            var drawn = await Draw("", $"<div style='columns:2;column-gap:40pt;column-fill:auto;height:28pt'><p style='white-space:nowrap'>aa bb cc dd ee ff gg hh</p><p>{second}</p></div>");

            EveryWordIsDrawnOnce(drawn, $"aa bb cc dd ee ff gg hh {second}");
        }

        // ---- on one page -----------------------------------------------------------------------------------

        // Selectors 4 sections 14 to 17: ::first-line at the end of a selector with combinators is that of the elements the whole selector matches. Only its end was asked, and
        // `.opening p::first-line` styled every first line of the document.
        [Theory]
        [InlineData(".s p", true, true, false)]
        [InlineData(".s > p", true, false, false)]
        [InlineData("h1 + p", false, false, true)]
        [InlineData("h1 ~ p", false, false, true)]
        [InlineData(".s .t p.no", false, false, false)]
        [InlineData("body p", true, true, true)]
        public async Task AFirstLineIsStyledWhereTheWholeSelectorMatches(string selector, bool inSection, bool deeper, bool afterHeading)
        {
            var (root, _) = await LayoutAsync(Wrap($"<style>{selector}::first-line{{color:red}}</style><section class=s><p id=a>{Text}</p><div class=t><p id=b>{Text}</p></div></section><h1>Title</h1><p id=c>{Text}</p>"));

            Assert.Equal((inSection, deeper, afterHeading), (Styled("a"), Styled("b"), Styled("c")));

            bool Styled(string id) => Descendants(FindById(root, id)!).SelectMany(b => b.Words).Any(w => w.FirstLineStyle is not null);
        }

        // css-inline-3 section 7: the letter stands on the baseline of the line it sinks to, also when the first line is larger or smaller than the others.
        [Theory]
        [InlineData("3 1", "16pt", 0)]
        [InlineData("3 1", "8pt", 0)]
        [InlineData("3", "16pt", 2)]
        [InlineData("2", "8pt", 1)]
        public async Task AnInitialStandsOnTheBaselineOfItsLine(string initial, string firstLine, int line)
        {
            var (root, _) = await LayoutAsync(Wrap($"<style>body{{font:10pt/1.4 Arial}}p{{width:160pt}}p::first-letter{{initial-letter:{initial}}}p::first-line{{font-size:{firstLine}}}</style><p id=p>K{Text}</p>"));

            var p = FindById(root, "p")!;
            var letter = Assert.Single(Descendants(p), b => b.IsFirstLetterPseudoElement);
            var baselines = Descendants(p).Where(b => !b.IsFirstLetterPseudoElement).SelectMany(b => b.Words).Where(w => w.Width > 0)
                .Select(w => Math.Round(w.Top + (w.FirstLineStyle ?? w.OwnerBox).ActualFont.Ascent, 1)).Distinct().Order().ToList();

            Assert.Equal(baselines[line], letter.Words[0].Top + letter.ActualFont.Ascent, 0.5);
        }
    }
}

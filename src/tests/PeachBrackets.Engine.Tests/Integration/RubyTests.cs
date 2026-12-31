using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A <c>ruby</c> element puts each annotation over its base (css-ruby-1 section 2, HTML Standard 15.3.5). The annotation was printed after the base as text of the line, and lines
    /// with it ran past the right margin.
    /// </summary>
    public class RubyTests
    {
        private const string Style = "font:20pt/40pt serif;margin:0";

        private static List<CssRect> WordsOf(CssBox root) => [.. Descendants(root).SelectMany(b => b.Words).Where(w => !string.IsNullOrWhiteSpace(w.Text))];

        private static CssRect Word(CssBox root, string text) => WordsOf(root).First(w => w.Text == text);

        private static double Middle(params CssRect[] words) => (words.Min(w => w.Left) + words.Max(w => w.Right)) / 2;

        [Fact]
        public async Task AnAnnotationStandsOverItsBaseAndTheBaseOnTheLine()
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style}'>before <ruby>base<rp>(</rp><rt>top</rt><rp>)</rp></ruby> after</p>"));

            CssRect before = Word(root, "before"), text = Word(root, "base"), top = Word(root, "top"), after = Word(root, "after");
            Assert.Equal(before.Top, text.Top, 2);
            Assert.Equal(before.Top, after.Top, 2);
            Assert.Equal(Middle(text), Middle(top), 2);
            Assert.True(top.Bottom <= text.Top + 4);
            Assert.Equal(10, top.OwnerBox.GetEmHeight(), 2);
            Assert.InRange(after.Left - text.Right, 1, 8);
            // The order of the text stays that of the source.
            Assert.Equal(["before", "base", "top", "after"], WordsOf(root).Select(w => w.Text));
        }

        // The room between the lines is there for the annotations, so a paragraph with some keeps the distance of one without.
        [Theory]
        [InlineData("40pt", true)]
        [InlineData("22pt", false)]
        public async Task LinesWithRoomForAnnotationsKeepTheirDistance(string lineHeight, bool kept)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style};line-height:{lineHeight}'>one<br>two <ruby>base<rt>top</rt></ruby><br>three</p>"));

            var distance = Word(root, "two").Top - Word(root, "one").Top;
            var given = double.Parse(lineHeight[..^2], System.Globalization.CultureInfo.InvariantCulture);
            if (kept) Assert.Equal(given, distance, 2);
            else Assert.InRange(distance, given + 5, given + 11);
            Assert.True(Word(root, "top").Top >= Word(root, "one").Bottom - 5);
        }

        // Over the first line the room is that of the margin or padding of the block; without any, the line moves down.
        [Theory]
        [InlineData("margin-top:30pt", false)]
        [InlineData("padding-top:30pt", false)]
        [InlineData("margin-top:0", true)]
        public async Task TheAnnotationsOfAFirstLineStayBelowWhatIsBefore(string space, bool moved)
        {
            async Task<double> TopAsync(string html) =>
                Word((await LayoutAsync(Wrap($"<div id=d>x</div><p style='{Style};line-height:24pt;{space}'>{html}</p>"))).Root, "base").Top;

            var difference = await TopAsync("<ruby>base<rt>top</rt></ruby>") - await TopAsync("base");
            Assert.Equal(moved, difference > 1);
        }

        [Theory]
        [InlineData("<ruby>aa<rt>1</rt>bb<rt>2</rt></ruby>", "aa:1", "bb:2")]
        [InlineData("<ruby><rb>aa</rb><rb>bb</rb><rt>1</rt><rt>2</rt></ruby>", "aa:1", "bb:2")]
        [InlineData("<ruby><rb>aa</rb><rt>1</rt><rb>bb</rb><rt>2</rt></ruby>", "aa:1", "bb:2")]
        [InlineData("<ruby>\n  aa\n  <rp>(</rp><rt>1</rt><rp>)</rp>\n  bb\n  <rt>2</rt>\n</ruby>", "aa:1", "bb:2")]
        public async Task EachAnnotationIsOverItsOwnBase(string html, params string[] pairs)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style}'>{html}</p>"));

            foreach (var pair in pairs)
            {
                var (text, annotation) = (Word(root, pair.Split(':')[0]), Word(root, pair.Split(':')[1]));
                Assert.Equal(Middle(text), Middle(annotation), 2);
                Assert.True(annotation.Top < text.Top + 1);
            }

            Assert.Equal(Word(root, "aa").Top, Word(root, "bb").Top, 2);
        }

        [Fact]
        public async Task ABaseWithoutAnAnnotationStaysText()
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style}'><ruby id=r>aa<rt>1</rt> bb</ruby></p>"));

            Assert.Single(FindById(root, "r")!.Boxes, b => b.IsRubyColumn);
            Assert.InRange(Word(root, "bb").Left - Word(root, "aa").Right, 2, 12);
        }

        // An annotation of an annotated base stands over both.
        [Fact]
        public async Task ARubyElementMayBeTheBaseOfAnother()
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style}'>x <ruby><ruby>aa<rt>1</rt></ruby><rt>far</rt></ruby></p>"));

            Assert.Equal(Word(root, "x").Top, Word(root, "aa").Top, 2);
            Assert.True(Word(root, "1").Bottom <= Word(root, "aa").Top + 5);
            Assert.InRange(Word(root, "far").Bottom, 0, Word(root, "1").Top + 3);
        }

        // css-ruby-1 section 4.3: 東京 under an annotation of twice its length.
        [Theory]
        [InlineData("space-around", 0.25, 0.75)]
        [InlineData("space-between", 0, 1)]
        [InlineData("center", 0.5, 0.5)]
        [InlineData("start", 0, 0)]
        public async Task TheShorterOfTheTwoIsPlacedByRubyAlign(string align, double first, double second)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style};ruby-align:{align}'><ruby>東京<rt>mmmmmmmmmm</rt></ruby></p>"));

            CssRect east = Word(root, "東"), capital = Word(root, "京"), annotation = Word(root, "mmmmmmmmmm");
            var free = annotation.Width - east.Width - capital.Width;
            Assert.True(free > 10);
            Assert.Equal(free * first, east.Left - annotation.Left, 1);
            Assert.Equal(free * second, capital.Left - annotation.Left - east.Width, 1);
        }

        [Fact]
        public async Task AnAnnotationMayStandUnderItsBase()
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style};ruby-position:under'>x <ruby>base<rt>top</rt></ruby><br>next</p>"));

            Assert.Equal(Word(root, "x").Top, Word(root, "base").Top, 2);
            Assert.True(Word(root, "top").Top >= Word(root, "base").Bottom - 5);
            Assert.True(Word(root, "top").Bottom <= Word(root, "next").Top + 5);
        }

        // css-ruby-1 section 4.4: an annotation hangs over the text beside its base by at most half of its own em, and over nothing at the start of a line or over larger text.
        [Theory]
        [InlineData("aa", "", "bb", 5, 5)]
        [InlineData("", "", "bb", 0, 5)]
        [InlineData("aa", "", "", 5, 0)]
        [InlineData("<b style='font-size:150%'>aa</b>", "", "bb", 0, 5)]
        [InlineData("<ruby>aa<rt>x</rt></ruby>", "", "bb", 0, 5)]
        public async Task ALongAnnotationHangsOverTheTextBesideItsBase(string before, string style, string after, double left, double right)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style};{style}'>{before}<ruby>i<rt>mmmmmm</rt></ruby>{after}</p>"));

            var annotation = Word(root, "mmmmmm");
            if (before.Length > 0) Assert.Equal(left, Word(root, "aa").Right - annotation.Left, 1);
            else Assert.Equal(20, annotation.Left, 1);
            if (after.Length > 0) Assert.Equal(right, annotation.Right - Word(root, "bb").Left, 1);
        }

        // A line ends neither between an opening bracket and its base nor between a base and the comma after it (css-text-3 section 5.1).
        [Theory]
        [InlineData("ああああ「<ruby>無<rt>な</rt></ruby>い", "「", "無")]
        [InlineData("ああああ<ruby>無<rt>な</rt></ruby>、い", "無", "、")]
        public async Task ABaseStaysWithThePunctuationBesideIt(string html, string first, string second)
        {
            foreach (var vertical in new[] { false, true })
            {
                var (measured, _) = await LayoutAsync(Wrap($"<p style='{Style}'>あ</p>"));
                var room = Word(measured, "あ").Width * 5.5;
                var size = vertical ? $"height:{room}pt;writing-mode:vertical-rl" : $"width:{room}pt";
                var (root, _) = await LayoutAsync(Wrap(System.FormattableString.Invariant($"<p style='{Style};{size}'>{html}</p>")));

                var (a, b) = (Word(root, first), Word(root, second));
                if (vertical) Assert.True(b.Top > a.Top && Word(root, "あ").Left > a.Left);
                else Assert.True(b.Left > a.Left && Word(root, "あ").Top < a.Top);
            }
        }

        [Fact]
        public async Task AJustifiedLineReachesItsEndWithARubyBaseInIt()
        {
            var (measured, _) = await LayoutAsync(Wrap($"<p style='{Style}'>あ</p>"));
            var room = Word(measured, "あ").Width * 5.5;
            var (root, _) = await LayoutAsync(Wrap(System.FormattableString.Invariant($"<p style='{Style};width:{room}pt;text-align:justify'>あい<ruby>無<rt>な</rt></ruby>うえおかき</p>")));

            Assert.Equal(20, Word(root, "あ").Left, 1);
            Assert.Equal(20 + room, Word(root, "え").Right, 1);
            Assert.Equal(Word(root, "い").Left - Word(root, "あ").Left, Word(root, "え").Left - Word(root, "う").Left, 1);
            Assert.Equal(20, Word(root, "お").Left, 1);
        }

        // css-writing-modes-4 section 6.3: over a vertical line is on its right.
        [Theory]
        [InlineData("over", 1)]
        [InlineData("under", -1)]
        public async Task TheAnnotationsOfVerticalTextStandBesideIt(string position, int side)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p style='{Style};height:300pt;writing-mode:vertical-rl;ruby-position:{position}'>縦<ruby>書<rt>mmmm</rt></ruby>縦</p>"));

            CssRect text = Word(root, "書"), annotation = Word(root, "mmmm"), beside = Word(root, "縦");
            Assert.Equal(Middle(beside), Middle(text), 1);
            Assert.Equal((text.Top + text.Bottom) / 2, (annotation.Top + annotation.Bottom) / 2, 1);
            Assert.Equal(side, System.Math.Sign(Middle(annotation) - Middle(text)));
            Assert.InRange(System.Math.Abs(Middle(annotation) - Middle(text)), 12, 18);
        }

        // The closing mark that the line may not end before went over the foot of the page, and the document got a page with nothing on it.
        [Fact]
        public async Task AVerticalLineTakesWhatItMayNotEndBeforeToTheNext()
        {
            var (measured, _) = await LayoutAsync(Wrap($"<p style='{Style}'>あ</p>"));
            var room = Word(measured, "あ").Width * 5.5;
            var (root, _) = await LayoutAsync(Wrap(System.FormattableString.Invariant($"<p id=p style='{Style};height:{room}pt;writing-mode:vertical-rl'>ああああい」</p>")));

            Assert.InRange(System.Math.Abs(Word(root, "い").Left - Word(root, "」").Left), 0, 3);
            Assert.True(Word(root, "い").Left < Word(root, "あ").Left);
            Assert.True(Word(root, "」").Bottom <= FindById(root, "p")!.ActualBottom);
        }

        // css-break-3 section 4.4: only what is higher than a page is cut. The letters of a ruby may reach a little below a tight line with a picture in it, and where that was the last of a page both pages drew the ruby.
        [Fact]
        public async Task ARubyAtTheFootOfAPageIsDrawnOnce()
        {
            for (var height = 90d; height < 150; height += 0.125)
            {
                var (_, container) = await LayoutAsync(
                    Wrap(System.FormattableString.Invariant($"<div style='height:{height}pt'></div><p style='margin:0;font:12px/1.3 serif;orphans:1;widows:1'>a<br>b<br><span style='display:inline-block;width:20px;height:40px'></span><ruby>base<rt>r</rt></ruby> c<br>d<br>e</p>")),
                    pageHeight: 200, margin: 10);

                Assert.Equal(1, container.FragmentTree!.Fragmentainers.Sum(page => page.Root is null ? 0 : CountOf(page.Root)));
            }

            static int CountOf(PeachBrackets.Html.Fragments.BoxFragment box) => box.Words.Count(word => word.Word.Text == "base") + box.Children.Sum(CountOf);
        }
    }
}

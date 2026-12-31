using PeachBrackets.Css;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using PeachPDF.Rendering;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What stands in a book of vertical text beside its paragraphs: list marks, pictures, tables and rows of boxes. Every length along the lines of such a book is a height and every
    /// thickness a width (css-writing-modes-4 section 7.1). The sheet is 400 by 300 with margins of 20.
    /// </summary>
    public class VerticalBookPartsTests
    {
        private const string Base = "<style>html{writing-mode:vertical-rl;font:10pt/20pt 'Source Sans 3','Noto Sans JP'}body,p,ul,ol,figure{margin:0}ul,ol{padding:0;padding-inline-start:30pt}</style>";

        private static async Task<(CssBox Root, HtmlContainerInt Container)> LayoutAsync(string body, string css = "") =>
            await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(Base + "<style>" + css + "</style>" + body), pageWidth: 400, pageHeight: 300, configureRenderContext: RegisterFontsAsync);

        private static async Task RegisterFontsAsync(HtmlRenderContext context)
        {
            await BundledFonts.RegisterFont(context, BundledFonts.Ttf, "Source Sans 3");
            await BundledFonts.RegisterFont(context, BundledFonts.Cjk, "Noto Sans JP");
        }

        private static CssBox Of(CssBox root, string id) => LayoutHarness.FindById(root, id)!;

        private static CssBoxMarker MarkerOf(CssBox item) => LayoutHarness.Descendants(item).OfType<CssBoxMarker>().First();

        private static CssRect FirstWord(CssBox box) => LayoutHarness.Descendants(box).Prepend(box).Where(b => b is not CssBoxMarker).SelectMany(b => b.Words).First(w => !string.IsNullOrWhiteSpace(w.Text));

        [Theory]
        [InlineData("disc")]
        [InlineData("decimal")]
        [InlineData("cjk-decimal")]
        public async Task TheMarkOfAnItem_StandsBeforeTheStartOfItsLine(string style)
        {
            var (root, _) = await LayoutAsync("<ol><li id=item>text</li></ol>", $"ol{{list-style-type:{style}}}");

            var marker = MarkerOf(Of(root, "item"));
            var word = FirstWord(Of(root, "item"));
            Assert.All(marker.Words, part => Assert.True(part.Bottom <= word.Top + 0.01 && part.Top >= 20, $"the mark is at {part.Rectangle}, the text at {word.Rectangle}"));
            Assert.All(marker.Words, part => Assert.Equal((word.Left + word.Right) / 2, (part.Left + part.Right) / 2, 0.8));
        }

        [Theory]
        [InlineData("horizontal-tb")]
        [InlineData("vertical-rl")]
        public async Task ANumberInLettersTheTextFontLacks_ComesFromAnotherFont(string mode)
        {
            // css-counter-styles-3 section 6.1: "一" with the suffix "、". The first font has no such letters, and the number was printed as nothing at all.
            var (root, container) = await LayoutAsync("<ol><li id=item>text</li></ol>", $"html{{writing-mode:{mode}}}ol{{list-style-type:cjk-decimal}}");

            using var graphics = new TestRecordingGraphics();
            FragmentPaintHarness.PaintPage(container, graphics);
            var drawn = string.Concat(graphics.DrawStringCalls.Select(call => call.Text));

            Assert.Contains("一", drawn);
            Assert.Contains("、", drawn);
            Assert.All(graphics.DrawStringCalls.Where(call => call.Text.Any(c => c is '一' or '、')), call => Assert.True(call.Font.HasGlyph(new System.Text.Rune('一'))));
            Assert.NotNull(MarkerOf(Of(root, "item")));
        }

        [Fact]
        public async Task AMarkInsideTheItem_IsTheBeginningOfItsLine()
        {
            var (root, _) = await LayoutAsync("<ol><li id=item>text</li></ol>", "ol{list-style:inside decimal}");

            var word = FirstWord(Of(root, "item"));
            var mark = Assert.Single(MarkerOf(Of(root, "item")).Words, part => !string.IsNullOrWhiteSpace(part.Text));
            Assert.Equal(50, mark.Top, 1);
            Assert.True(mark.Bottom <= word.Top && word.Top < 80, $"the mark is at {mark.Rectangle}, the text at {word.Rectangle}");
        }

        [Theory]
        [InlineData("width:60pt", 60, 30)]
        [InlineData("height:20pt", 40, 20)]
        [InlineData("max-height:50%", 160, 80)]
        public async Task APicture_KeepsItsProportions(string css, double width, double height)
        {
            // An SVG picture of 160 by 80 points in a block of 160 along the lines.
            const string Picture = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='160pt' height='80pt' viewBox='0 0 160 80'/%3E";
            var (root, _) = await LayoutAsync($"<div style='height:160pt'><img id=i src=\"{Picture}\"></div>", $"img{{{css}}}");

            var word = LayoutHarness.Descendants(root).SelectMany(box => box.Words).Single(w => w.IsImage);
            Assert.Equal((width, height), (Math.Round(word.Width, 1), Math.Round(word.Height, 1)));
        }

        [Fact]
        public async Task ARowOfBoxes_StandsAlongTheLines_AndIsAsThickAsItsContent()
        {
            var (root, _) = await LayoutAsync("<div id=row><p id=a>one</p><p id=b>two</p></div><p id=next>next</p>", "#row{display:flex}#a,#b{width:25pt}");

            Assert.True(Of(root, "b").Location.Y >= Of(root, "a").ActualBottom - 0.01, "the second box is below the first");
            Assert.Equal(Of(root, "a").ActualRight, Of(root, "b").ActualRight, 1);
            Assert.Equal(25, Of(root, "row").ActualRight - Of(root, "row").Location.X, 1);
            Assert.Equal(Of(root, "row").Location.X, Of(root, "next").ActualRight, 1);
        }

        [Fact]
        public async Task ATableInATable_AndSpannedRows_KeepTheirPlace()
        {
            var (root, _) = await LayoutAsync(
                "<table id=outer><tr><td id=two rowspan=2>a</td><td id=one>b</td></tr><tr><td id=in><table id=inner><tr><td id=x>c</td></tr><tr><td id=y>d</td></tr></table></td></tr></table>",
                "table{border-spacing:0}td{padding:2pt}");

            // Rows follow each other to the left and cells downwards.
            Assert.True(Of(root, "one").Location.Y >= Of(root, "two").ActualBottom - 0.01);
            Assert.True(Of(root, "in").ActualRight <= Of(root, "one").Location.X + 0.01);
            Assert.Equal(Of(root, "two").Location.X, Of(root, "in").Location.X, 1);
            Assert.True(Of(root, "y").ActualRight <= Of(root, "x").Location.X + 0.01);
            Assert.True(Of(root, "inner").Location.X >= Of(root, "in").Location.X && Of(root, "inner").ActualBottom <= Of(root, "in").ActualBottom + 0.01);
        }

        [Fact]
        public async Task ATableBehindALotOfText_HasItsOwnWidth()
        {
            // Text goes on to the left past x = 0 before it is cut into pages, and what was there got the width of the way back to the page.
            var text = string.Join(' ', Enumerable.Range(0, 700).Select(i => $"w{i}"));
            var (root, _) = await LayoutAsync($"<table id=near><tr><td>a</td></tr></table><p>{text}</p><table id=far><tr><td>a</td></tr></table>");

            Assert.Equal(Of(root, "near").ActualRight - Of(root, "near").Location.X, Of(root, "far").ActualRight - Of(root, "far").Location.X, 1);
        }

        [Theory]
        [InlineData("text-align:right")]
        [InlineData("display:flex;justify-content:flex-end")]
        public async Task TheCollapsedBordersOfATable_FollowIt_WithThoseOfItsHeader(string css)
        {
            // Horizontal text: the table is laid out at the left and moved afterwards. Its lines stayed behind, those of the header even when the others came along.
            var (root, container) = await LayoutAsync(
                "<div id=d><div style='display:inline-block'><table id=t><thead><tr><th>head</th></tr></thead><tr><td>cell</td></tr></table></div></div>",
                $"html{{writing-mode:horizontal-tb}}table{{border-collapse:collapse}}td,th{{border:2pt solid}}#d{{{css}}}");

            var table = Of(root, "t");
            Assert.True(table.Location.X > 200, "the table was moved");

            var segments = LayoutHarness.Descendants(table).Prepend(table).SelectMany(box => box.CollapsedBorderSegments ?? []).ToList();
            Assert.True(segments.Count >= 6);
            Assert.All(segments, segment => Assert.True(
                segment.Rect.Left >= table.Location.X - 1.1 && segment.Rect.Right <= table.ActualRight + 1.1 && segment.Rect.Top >= table.Location.Y - 1.1 && segment.Rect.Bottom <= table.ActualBottom + 1.1,
                $"a line is at {segment.Rect}, the table at {table.Location}"));
            Assert.NotNull(container.FragmentTree);
        }

        [Fact]
        public async Task TheHiddenParenthesesOfRuby_DoNotChangeTheSpaceBehindIt()
        {
            // css-ruby-1 section 4.1: rp is not displayed.
            async Task<double> DistanceAsync(string ruby)
            {
                var (root, _) = await LayoutAsync($"<p id=p>漢<ruby>字{ruby}</ruby>所</p>");
                var words = LayoutHarness.Descendants(root).SelectMany(box => box.Words).ToList();
                return words.First(word => word.Text == "所").Top - words.First(word => word.Text == "字").Bottom;
            }

            Assert.Equal(await DistanceAsync("<rt>かかかか</rt>"), await DistanceAsync("<rp>(</rp><rt>かかかか</rt><rp>)</rp>"), 2);
        }

        [Fact]
        public async Task TextLaidOutAgain_KeepsTheRoomOfItsAnnotations()
        {
            // A box that is laid out twice (one that is as long as the longest of its blocks) measured the annotations by their thickness the second time.
            const string Text = "<p>漢<ruby>字<rt>かかかか</rt></ruby>所</p>";
            var (once, _) = await LayoutAsync($"<div id=d>{Text}</div>");
            var (twice, _) = await LayoutAsync($"<div id=d>{Text}<p>かかかかかか</p></div>", "html{writing-mode:horizontal-tb}#d{writing-mode:vertical-rl;float:left}");

            static double Length(CssBox root)
            {
                var words = LayoutHarness.Descendants(root).SelectMany(box => box.Words).Where(word => word.Text is "漢" or "所").ToList();
                return words.Max(word => word.Bottom) - words.Min(word => word.Top);
            }

            Assert.Equal(Length(once), Length(twice), 2);
        }

        [Fact]
        public async Task TheTextOfAPageHeader_IsSplitWhereItsFontHasNoLetters()
        {
            // As the text of the page is (css-fonts-4 section 5.3): the letters its font lacks came out as empty boxes.
            var context = new HtmlRenderContext();
            await BundledFonts.RegisterFont(context, BundledFonts.Ttf, "Source Sans 3");
            await BundledFonts.RegisterFont(context, BundledFonts.Cjk, "Noto Sans JP");

            var sheet = new StylesheetParser().Parse("p{font-family:'Source Sans 3','Noto Sans JP';font-size:10pt}");
            var style = sheet.StyleRules.Cast<StyleRule>().Single().Style;
            var font = MarginBoxTextHarness.FontOf(style, null, context);
            var runs = await MarginBoxTextHarness.DrawnAsync("Chapter 漢字, 1", style, null, context);

            Assert.Equal(["Chapter", "漢", "字", ",", "1"], runs.Select(run => run.Text));
            Assert.True(runs[1].Font.HasGlyph(new System.Text.Rune('漢')) && !font.HasGlyph(new System.Text.Rune('漢')));
            Assert.Equal(runs[1].Font.FaceKey, runs[2].Font.FaceKey);
            Assert.All([runs[0], runs[3], runs[4]], run => Assert.Equal(font.FaceKey, run.Font.FaceKey));
        }

        [Fact]
        public async Task PartsOfALineFromDifferentFonts_StandOnOneBaseline()
        {
            var (_, container) = await LayoutAsync("<p>text漢字</p>", "html{writing-mode:horizontal-tb;font-size:11.3pt}");

            using var graphics = new TestRecordingGraphics();
            FragmentPaintHarness.PaintPage(container, graphics);
            var baselines = graphics.DrawStringCalls.Where(call => !string.IsNullOrWhiteSpace(call.Text)).Select(call => call.PaintPoint.Y + call.Font.TextBaselineOffset).ToList();

            Assert.True(baselines.Count > 1);
            Assert.All(baselines, baseline => Assert.Equal(baselines[0], baseline, 2));
        }
    }
}

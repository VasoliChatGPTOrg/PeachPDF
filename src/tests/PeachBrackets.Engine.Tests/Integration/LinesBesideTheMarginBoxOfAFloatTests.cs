using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The lines beside a float are shortened by its margin box (CSS 2.1 section 9.5: "the current and subsequent line boxes created next to the float are
    /// shortened as necessary to make room for the margin box of the float"). They used to go by its border box at the top, and by either box at the bottom.
    /// The expected counts were read off Chromium's print of the same documents.
    /// </summary>
    public class LinesBesideTheMarginBoxOfAFloatTests
    {
        private const string Text = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty "
            + "one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty";

        private const string Style = "<style>body{margin:0;font:10pt/14pt Arial}p{margin:0;width:240pt;orphans:1;widows:1}i{display:block;float:left;width:60pt;height:40pt;background:#fbb}</style>";

        /// <summary>For each line of the text, whether it begins or ends at the edge the float leaves it.</summary>
        private static List<bool> LinesBesideTheFloat(CssBox p, bool right)
        {
            var words = Descendants(p).Where(b => !b.IsFloated).SelectMany(b => b.Words).Where(w => !w.IsLineBreak && w.Width > 0);

            return words.GroupBy(w => System.Math.Round(w.Top)).OrderBy(g => g.Key)
                .Select(g => right ? g.Max(w => w.Right) <= p.Location.X + 180 : g.Min(w => w.Left) >= p.Location.X + 59).ToList();
        }

        public static TheoryData<string, int> Margins => new()
        {
            { "margin:0 8pt 0 0", 3 },
            { "margin:12pt 8pt 0 0", 4 },
            { "margin:18pt 8pt 18pt 0", 6 },
            { "margin:0 8pt 12pt 0", 4 },
            { "margin:0 8pt -14pt 0", 2 },
            { "margin:-8pt 8pt 4pt 0", 3 },
        };

        [Theory]
        [MemberData(nameof(Margins))]
        public async Task LinesAreShortBesideTheMarginBox_WhetherTheFloatIsInTheParagraphOrBeforeIt(string margin, int expected)
        {
            foreach (var body in new[] { $"<p id='p'><i style='{margin}'></i>{Text}</p>", $"<i style='{margin}'></i><p id='p'>{Text}</p>" })
            {
                var (root, _) = await LayoutAsync(Wrap(Style + body));
                var beside = LinesBesideTheFloat(FindById(root, "p")!, right: false);

                Assert.Equal(Enumerable.Range(0, beside.Count).Select(i => i < expected), beside);
            }
        }

        [Theory]
        [InlineData("margin:12pt 0 0 8pt", 4)]
        [InlineData("margin:18pt 0 18pt 8pt", 6)]
        [InlineData("margin:0 0 -14pt 8pt", 2)]
        public async Task ARightFloatShortensTheSameLines(string margin, int expected)
        {
            var (root, _) = await LayoutAsync(Wrap($"{Style}<div style='width:240pt'><i style='float:right;{margin}'></i><p id='p'>{Text}</p></div>"));
            var beside = LinesBesideTheFloat(FindById(root, "p")!, right: true);

            Assert.All(beside.Take(expected), Assert.True);
            Assert.False(beside[expected]);
        }

        // css-break-3 section 5.2: what is left of a margin at a page boundary is cut off, so the first line of the next page is not beside the float. The float begins
        // the page: with text above it, one whose margin has no room is taken to the next page (ThatHasNoRoomForItsMargin_BeginsTheNextPage), as Chromium does.
        [Theory]
        [InlineData("left", true)]
        [InlineData("left", false)]
        [InlineData("right", true)]
        [InlineData("right", false)]
        public async Task TheMarginBelowAFloatDoesNotShortenTheLinesOfTheNextPage(string side, bool inside)
        {
            var (beside, onFirstPage) = await LinesOverThePageFoot(0, $"<i style='float:{side};height:130pt;margin:0 8pt 30pt'></i>", side, inside);

            Assert.Equal(10, onFirstPage);
            Assert.All(beside.Take(10), Assert.True);
            Assert.False(beside[10]);
        }

        // The places Chromium prints the same documents with: the float goes to the next page with its margin, and the three lines of this page have their whole length.
        [Theory]
        [InlineData("left", true)]
        [InlineData("left", false)]
        [InlineData("right", true)]
        [InlineData("right", false)]
        public async Task AFloatBelowText_ThatHasNoRoomForItsMargin_BeginsTheNextPage(string side, bool inside)
        {
            var (beside, onFirstPage) = await LinesOverThePageFoot(100, $"<i style='float:{side};margin:0 8pt 30pt'></i>", side, inside);

            Assert.Equal(3, onFirstPage);
            Assert.All(beside.Take(3), Assert.False);
            Assert.All(beside.Skip(3).Take(4), Assert.True);
        }

        private static async Task<(List<bool> Beside, int OnFirstPage)> LinesOverThePageFoot(int above, string floated, string side, bool inside)
        {
            const string text = $"{Text} {Text}";
            var (root, container) = await LayoutAsync(Wrap($"{Style}<div style='height:{above}pt'></div><div style='width:240pt'>"
                + (inside ? $"<p id='p'>{floated}{text}</p>" : $"{floated}<p id='p'>{text}</p>") + "</div>"), pageHeight: 184);

            var p = FindById(root, "p")!;
            var onFirstPage = Descendants(p).SelectMany(b => b.Words).Where(w => w.Width > 0 && container.SlotStartingAt(w.Top) == 0)
                .Select(w => System.Math.Round(w.Top)).Distinct().Count();

            return (LinesBesideTheFloat(p, side == "right"), onFirstPage);
        }

        // CSS 2.1 Appendix E steps 5 and 7: text goes over a float. A line that a negative margin lets run over the float used to disappear under it.
        [Theory]
        [InlineData("margin-bottom:-14pt")]
        [InlineData("margin:0 -20pt 0 0")]
        public async Task TextThatRunsOverAFloatIsPaintedOverIt(string margin)
        {
            var (_, container) = await LayoutAsync(Wrap($"{Style}<p>before</p><p style='background:#eee'><i style='{margin}'></i>{Text}</p>"));
            var recording = new RecordingGraphics(new PeachPDF.Rendering.HtmlRenderContext());
            FragmentPaintHarness.PaintPage(container, recording);

            var fills = recording.Log.Select((op, at) => (op, at)).Where(x => x.op.Kind != PaintOpKind.DrawString && x.op.Brush is not null).Select(x => x.at).ToList();
            var firstWord = recording.Log.Select((op, at) => (op, at)).First(x => x.op.Text == "one").at;

            Assert.Equal(2, fills.Count);
            Assert.All(fills, at => Assert.True(at < firstWord));
        }

        // A float that hangs out of its block stays with the stacking context, which paints it over the background of the block after it.
        [Fact]
        public async Task AFloatThatHangsOutOfItsBlockIsPaintedOverTheNextBackground()
        {
            var (_, container) = await LayoutAsync(Wrap($"{Style}<p><i style='margin-right:-4pt;background:#f00'></i>short</p><p style='background:#eee'>next</p>"));
            var recording = new RecordingGraphics(new PeachPDF.Rendering.HtmlRenderContext());
            FragmentPaintHarness.PaintPage(container, recording);

            var fills = recording.Log.Where(op => op.Kind != PaintOpKind.DrawString && op.Brush is not null).Select(op => op.Bounds.Width).ToList();

            Assert.Equal(2, fills.Count);
            Assert.True(fills[0] > fills[1], "the paragraph's background comes first and the float after it");
        }
    }
}

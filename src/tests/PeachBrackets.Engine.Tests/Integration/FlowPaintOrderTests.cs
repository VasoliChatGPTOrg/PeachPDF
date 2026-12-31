using PeachBrackets.Html.Paint;
using PeachDrawing;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The order in-flow content is painted in is the order a reader finds the page's text in. A block that holds blocks used to be painted with
    /// its text ahead of every plain paragraph before it (CSS 2.1 Appendix E paints only its background there). Where nothing overlaps, the
    /// content is painted in document order; where something does, the backgrounds of all blocks come first, then the floats, then the text of all blocks in document
    /// order (Appendix E steps 4, 5 and 7).
    /// </summary>
    public class FlowPaintOrderTests
    {
        private static async Task<List<object>> PaintAsync(string css, string body)
        {
            var (_, container) = await LayoutAsync(
                "<style>body{margin:0}p,li,td{font:10pt/12pt sans-serif}" + css + "</style><body>" + body + "</body>",
                pageWidth: 400, pageHeight: 600, margin: 20);

            var g = new TestRecordingGraphics();
            new FragmentPainter(container).Paint(g, container.FragmentTree!.Fragmentainers[0]);
            return [.. g.Log];
        }

        private static List<string> TextOf(IEnumerable<object> log) =>
            [.. log.OfType<TestRecordingGraphics.DrawStringCall>().Select(d => d.Text).Where(t => t is "one" or "two" or "three" or "four")];

        [Theory]
        [InlineData("<p>one</p><div><p>two</p></div><p>three</p>")]
        [InlineData("<p>one</p><ul><li><p>two</p></li><li>three</li></ul><p>four</p>")]
        [InlineData("<p>one</p><table><tr><td>two</td><td><p>three</p></td></tr></table><p>four</p>")]
        [InlineData("<p>one</p><blockquote style='background:#eee;border:1pt solid;margin:0'><p>two</p></blockquote><p>three</p>")]
        [InlineData("<style>p{margin:0;line-height:16pt}</style><p>one</p><div style='background:#eee'><p>two</p></div><p>three</p>")]
        [InlineData("<style>p{margin:0;line-height:8pt}</style><p>one</p><div><p>two</p></div><p>three</p>")]
        [InlineData("<style>p,ul,li{margin:0;padding:0;line-height:8pt}</style><p>one</p><ul><li><p>two</p></li></ul><p>three</p>")]
        [InlineData("<div><p>one</p><div><p>two</p><div><p>three</p></div></div></div><p>four</p>")]
        [InlineData("one<div><p>two</p></div>three")]
        public async Task ContentThatDoesNotOverlap_IsPaintedInDocumentOrder(string body)
        {
            var words = TextOf(await PaintAsync("", body));
            string[] all = ["one", "two", "three", "four"];
            Assert.Equal(all.Take(words.Count), words);
            Assert.True(words.Count >= 3);
        }

        [Theory]
        [InlineData("margin-top:-10pt")]
        [InlineData("box-shadow:0 0 0 14pt red")]
        public async Task ABlockThatReachesOverTheTextBeforeIt_StaysUnderIt(string style)
        {
            var log = await PaintAsync("p{margin:0}", $"<p>one</p><div style='background:red;{style}'><p>two</p></div>");

            // This asked for "two" before "one" while a block was painted with its text: only its background belongs under the text before it.
            Assert.Equal(["one", "two"], TextOf(log));
            Assert.True(FillOf(log, PaintColor.FromArgb(255, 0, 0)) < log.FindIndex(call => call is TestRecordingGraphics.DrawStringCall { Text: "one" }));
        }

        [Fact]
        public async Task AnOutlineOverTheTextBeforeIt_LeavesTheOrderOfTheText()
        {
            Assert.Equal(["one", "two"], TextOf(await PaintAsync("p{margin:0}", "<p>one</p><div style='background:red;outline:14pt solid red'><p>two</p></div>")));
        }

        [Fact]
        public async Task AFloatThatMeetsTheTextIsPaintedBetweenTheBackgroundsAndTheText()
        {
            // The float belongs above the block and under the text of all paragraphs (Appendix E, steps 4 to 7). The paragraphs are in document order among themselves.
            var log = await PaintAsync("p{margin:0}",
                "<div style='position:relative'><p>one</p><div><p>two</p></div><p style='float:left;margin-top:-20pt;background:blue'>three</p><p style='background:red'>four</p></div>");

            Assert.Equal(["three", "one", "two", "four"], TextOf(log));
            Assert.True(FillOf(log, PaintColor.FromArgb(255, 0, 0)) < FillOf(log, PaintColor.FromArgb(0, 0, 255)));
        }

        [Fact]
        public async Task AFloatBesideTheTextIsPaintedAfterIt()
        {
            Assert.Equal(["one", "two", "four", "three"], TextOf(await PaintAsync("p{margin:0}",
                "<div style='position:relative'><p>one</p><div><p>two</p></div><p style='float:left'>three</p><p>four</p></div>")));
        }

        /// <summary>What runs over the edge of its block is seen over the block after it, wherever the two are in the tree.</summary>
        [Theory]
        [InlineData("<p style='height:5pt'>one<br>two</p><p style='background:red'>three</p>")]
        [InlineData("<div style='height:5pt'><p>one<br>two</p></div><div><div style='background:red'><p>three</p></div></div>")]
        [InlineData("<div style='height:5pt'><table><tr><td>one<br>two</td></tr></table></div><div style='background:red'><p>three</p></div>")]
        [InlineData("<div style='height:5pt'><p><span style='display:inline-block'>one<br>two</span></p></div><div style='background:red'><p>three</p></div>")]
        [InlineData("<div style='display:flex'><div><p style='height:5pt'>one<br>two</p><p style='background:red'>three</p></div></div>")]
        [InlineData("<div style='float:left'><p style='height:5pt'>one<br>two</p><p style='background:red'>three</p></div>")]
        [InlineData("<div style='columns:1'><p style='height:5pt'>one<br>two</p><p style='background:red'>three</p></div>")]
        public async Task TextThatRunsOverItsBlock_IsNotCoveredByTheNextOne(string body)
        {
            var log = await PaintAsync("p,div,table{margin:0}", body);

            Assert.Equal(["one", "two", "three"], TextOf(log));
            Assert.True(FillOf(log, PaintColor.FromArgb(255, 0, 0)) < log.FindIndex(call => call is TestRecordingGraphics.DrawStringCall { Text: "one" }));
        }

        /// <summary>A block inside a float, an inline block or a flex item is painted with that, over the text before it.</summary>
        [Theory]
        [InlineData("<p style='height:5pt'>one<br>two</p><div style='display:flex'><p style='background:red'>three</p></div>")]
        [InlineData("<p style='height:5pt'>one<br>two</p><div><span style='display:inline-block;background:red'>three</span></div>")]
        public async Task ABoxThatPaintsAsOneUnit_CoversTheTextBeforeIt(string body)
        {
            var log = await PaintAsync("p,div{margin:0}", body);

            Assert.Equal(["one", "two", "three"], TextOf(log));
            Assert.True(FillOf(log, PaintColor.FromArgb(255, 0, 0)) > log.FindIndex(call => call is TestRecordingGraphics.DrawStringCall { Text: "two" }));
        }

        private static int FillOf(List<object> log, PaintColor color)
        {
            var fill = log.FindIndex(call => call is TestRecordingGraphics.DrawRectCall drawn && drawn.PaintColor == color);
            Assert.True(fill >= 0, "the background is painted");
            return fill;
        }
    }
}

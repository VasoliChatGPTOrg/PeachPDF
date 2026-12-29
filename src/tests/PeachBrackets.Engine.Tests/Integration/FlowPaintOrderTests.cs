using PeachBrackets.Html.Paint;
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
    /// content is painted in document order; where something does, the passes of Appendix E still decide what is on top.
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
        [InlineData("outline:14pt solid red")]
        public async Task ABlockThatReachesOverTheTextBeforeIt_StaysUnderIt(string style)
        {
            var words = TextOf(await PaintAsync("p{margin:0}", $"<p>one</p><div style='background:red;{style}'><p>two</p></div>"));
            Assert.Equal(["two", "one"], words);
        }

        [Fact]
        public async Task AFloatKeepsThePasses()
        {
            // The float belongs above the block and under the text of both paragraphs (Appendix E, steps 4 to 7).
            var words = TextOf(await PaintAsync("p{margin:0}",
                "<div style='position:relative'><p>one</p><div><p>two</p></div><p style='float:left'>three</p><p>four</p></div>"));
            Assert.Equal(["two", "three", "one", "four"], words);
        }
    }
}

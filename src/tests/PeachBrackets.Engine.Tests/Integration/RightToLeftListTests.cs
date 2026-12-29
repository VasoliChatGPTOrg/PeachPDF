using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Paint;
using PeachPDF.Tests.TestSupport;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A list is indented at its inline start (HTML Standard §15.3.8, <c>padding-inline-start: 40px</c>) and its markers stand there: on the right in a list
    /// that runs right to left. The indent was a left margin, so such a list had it on the wrong side, with the markers at the far end of its lines.
    /// </summary>
    public class RightToLeftListTests
    {
        private static Task<(CssBox Root, PeachBrackets.Html.HtmlContainerInt Container)> LayoutPageAsync(string body, string css = "") =>
            LayoutAsync("<style>body{margin:0}ul,ol{margin:0}li,p{font:10pt/12pt sans-serif;margin:0}" + css + "</style><body>" + body + "</body>",
                pageWidth: 300, pageHeight: 400, margin: 20);

        private static CssBox MarkerOf(CssBox li) => li.Boxes.Single(b => b.IsMarkerPseudoElement);

        [Theory]
        [InlineData("<ul dir='rtl' id='list'><li id='li'>שלום</li></ul>")]
        [InlineData("<div dir='rtl'><ol id='list'><li id='li'>שלום</li></ol></div>")]
        [InlineData("<ul style='direction:rtl' id='list'><li id='li'>text</li></ul>")]
        public async Task TheIndentAndTheMarker_AreOnTheRight(string body)
        {
            var (root, _) = await LayoutPageAsync(body);
            var list = FindById(root, "list")!;
            var li = FindById(root, "li")!;
            var marker = MarkerOf(li);

            Assert.Equal(list.Location.X, li.Location.X, 1);
            Assert.Equal(list.ActualRight - 30, li.ActualRight, 1);
            Assert.True(marker.Words[0].Left >= li.ActualRight, "the marker is not outside the right edge of its item");
            Assert.True(marker.Words[0].Right <= list.ActualRight, "the marker is outside the list");
        }

        [Fact]
        public async Task ALeftToRightList_HasBothOnTheLeft_AndKeepsTheIndentWithoutItsMargin()
        {
            var (root, _) = await LayoutPageAsync("<ul id='list'><li id='li'>text</li></ul>");
            var list = FindById(root, "list")!;
            var li = FindById(root, "li")!;

            // The rule above gives the list no margin; the indent is padding and stays, as in a browser.
            Assert.Equal(list.Location.X + 30, li.Location.X, 1);
            Assert.True(MarkerOf(li).Words[0].Right <= li.Location.X);
        }

        [Theory]
        [InlineData("decimal", ".|1")]
        [InlineData("hebrew", ".|א")]
        [InlineData("'(a) '", "(|a|)")]
        [InlineData("'אב גד '", "גד|אב")]
        // The words of the marker as they stand, from left to right (UAX #9 L2): a letter that the font does not have is a word of its own, in the font that has it.
        public async Task TheTextOfTheMarker_IsDrawnInDisplayOrder(string style, string pieces)
        {
            var (_, container) = await LayoutPageAsync("<ol dir='rtl'><li>שלום</li></ol>", "ol{list-style-type:" + style + "}");
            var g = new TestRecordingGraphics();
            new FragmentPainter(container).Paint(g, container.FragmentTree!.Fragmentainers[0]);

            var drawn = g.Log.OfType<TestRecordingGraphics.DrawStringCall>().Where(call => !call.Text.Contains('ש')).OrderBy(call => call.PaintPoint.X).ToList();
            Assert.Equal(pieces.Split('|'), drawn.Select(call => call.Text));
            Assert.All(drawn.Zip(drawn.Skip(1)), pair => Assert.True(pair.First.PaintPoint.X + pair.First.Size.Width <= pair.Second.PaintPoint.X + 0.01, "the words overlap"));
        }

        [Theory]
        [InlineData("<ul dir='rtl' style='list-style-position:inside'><li id='box'>שלום</li></ul>", "")]
        [InlineData("<p dir='rtl' id='box'>שלום</p>", "p::before{content:'9';margin-left:4pt}")]
        public async Task AMarkerOrGeneratedContentInTheLine_KeepsItsMargin(string body, string css)
        {
            var (root, _) = await LayoutPageAsync(body, css);
            var words = FindById(root, "box")!.LineBoxes[0].Words;

            Assert.Equal(2, words.Count);
            Assert.True(words[0].Left - words[1].Right > 3, $"{words[0].Left - words[1].Right} between the text and what is before it");
        }

        /// <summary>
        /// The box around generated content reaches over its padding and border (CSS 2.1 §8.1), on the lines it opens and closes on.
        /// </summary>
        [Fact]
        public async Task TheBoxOfGeneratedContent_HoldsItsPadding()
        {
            var (root, _) = await LayoutPageAsync("<p id='p'>text</p>", "p::before{content:'note';padding:0 6pt;border:1pt solid;margin-right:3pt}");
            var p = FindById(root, "p")!;
            var before = p.Boxes.Single(b => b.IsBeforePseudoElement);
            var rect = p.LineBoxes[0].Rectangles[before];

            Assert.Equal(before.Words[0].Left - 7, rect.Left, 1);
            Assert.Equal(before.Words[^1].Right + 7, rect.Right, 1);
            Assert.True(p.LineBoxes[0].Words[^1].Left >= rect.Right + 3 - 0.1);
        }

        /// <summary>Only a list item has a marker (CSS Lists 3 §3), whatever a <c>::marker</c> selector matches.</summary>
        [Theory]
        [InlineData("<ul><li id='box'>text</li></ul>", "li{display:inline;list-style-position:inside}")]
        [InlineData("<ul><li id='box'>text</li></ul>", "li{display:block;list-style-position:inside}")]
        [InlineData("<p id='box'>text</p>", "p{list-style-position:inside}p::marker{color:red}")]
        public async Task ABoxThatIsNoListItem_HasNoMarker(string body, string css)
        {
            var (root, _) = await LayoutPageAsync(body, css);

            Assert.DoesNotContain(FindById(root, "box")!.Boxes, b => b.IsMarkerPseudoElement);
        }
    }
}

using System.Linq;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The edges of an inline box stand on the line where the box begins and where it ends (CSS 2.1 sections 8.1 and 9.4.2), so a line has to have room for them
    /// beside the content: a word with the closing padding of its <c>code</c> goes to the next line when the two do not fit together, and
    /// the opening edges go with what they stand before. The places are Chromium's.
    /// </summary>
    public class InlineEdgesAtLineEndsTests
    {
        private const string Before = "<span style='display:inline-block;width:40px;height:5px'></span>";
        private const string Inside = "<span id='w' style='display:inline-block;width:40px;height:5px'></span>";

        [Theory]
        [InlineData(92, "<b style='padding:0 6px'>" + Inside + "</b>", 46, false)]
        [InlineData(90, "<b style='padding:0 6px'>" + Inside + "</b>", 6, true)]
        [InlineData(90, "<b style='margin:0 2px 0 6px'><i style='padding-right:4px'>" + Inside + "</i></b>", 6, true)]
        [InlineData(90, "<b style='padding:0 6px'>" + Inside + " " + Before + "</b>", 46, false)]
        [InlineData(82, "<b style='padding:0 2px 0 9px'><i style='margin-left:3px'>" + Inside + "</i></b>", 12, true)]
        public async Task AnInlineBoxHasItsEdgesOnTheLineOfItsContent(double width, string content, double left, bool onTheNextLine)
        {
            var (root, _) = await LayoutAsync(Wrap($"<div id='p' style='width:{width}px'>{Before}{content}</div>"));

            var (paragraph, box) = (FindById(root, "p")!, FindById(root, "w")!);
            Assert.Equal(left * 0.75, box.Location.X - paragraph.Location.X, 1);
            Assert.Equal(onTheNextLine, box.Location.Y > paragraph.Location.Y + 10);
        }

        [Theory]
        [InlineData("<b style='padding-right:12px'>mm</b>")]
        [InlineData("<b style='padding-right:12px'>mm<a id='x'></a></b>")]
        [InlineData("<b style='padding-right:12px;white-space:nowrap'>mm</b>")]
        [InlineData("<b style='padding-right:12px;box-decoration-break:clone'>mm</b>")]
        public async Task AWordGoesToTheNextLineWithTheClosingEdgeThatDoesNotFit(string second)
        {
            // Wide enough for `mm mm` and 8 of the 12 pixels of padding.
            var (measured, _) = await LayoutAsync(Wrap("<div id='p' style='width:max-content'>mm <b>mm</b></div>"));
            var words = FindById(measured, "p")!;
            var width = (words.ActualRight - words.Location.X) / 0.75 + 8;

            var (root, _) = await LayoutAsync(Wrap($"<div id='p' style='width:{width.ToString(System.Globalization.CultureInfo.InvariantCulture)}px'>mm {second}</div>"));

            Assert.Equal(2, FindById(root, "p")!.LineBoxes.Count(line => line.Words.Any(word => word.Text == "mm")));
        }

        [Fact]
        public async Task AClonedEdgeIsOpenedOnceWhereItsBoxBeginsALine()
        {
            var (root, _) = await LayoutAsync(Wrap($"<div id='p' style='width:82px'>{Before}<b style='padding:0 6px;box-decoration-break:clone'>{Inside}</b></div>"));

            Assert.Equal(6 * 0.75, FindById(root, "w")!.Location.X - FindById(root, "p")!.Location.X, 1);
        }

        [Fact]
        public async Task AWordThatGoesOnInAnotherBoxIsHyphenatedOnALineOfItsOwn()
        {
            // `hyphen` has room on the line and `ation`, which a line may not begin with, does not: css-text-3 section 5.1.
            var (root, _) = await LayoutAsync(Wrap("<p id='p' lang='en' style='width:60px;margin:0;hyphens:auto;font-size:16px'>hyphen<i>ation</i></p>"));

            var lines = FindById(root, "p")!.LineBoxes;
            Assert.Equal(2, lines.Count);
            Assert.StartsWith("hy", lines[0].Words[0].Text);
            Assert.StartsWith("phen", lines[1].Words[0].Text);
        }
    }
}

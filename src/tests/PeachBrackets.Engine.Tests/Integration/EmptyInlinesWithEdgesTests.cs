using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An inline element with no content is on its line all the same: its margins, borders and padding take room and are drawn (CSS 2.1 sections 9.4.2 and 10.8.1). The places were measured
    /// in Chromium. Protects the fill-in lines and boxes of forms and the generated content with an empty <c>content</c>, of which nothing was drawn.
    /// </summary>
    public class EmptyInlinesWithEdgesTests
    {
        private static async Task<CssBox> LayOut(string body, double pageWidth = 400) =>
            (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: pageWidth, pageHeight: 600, margin: 30)).Root;

        private static CssRect Word(CssBox root, string text) => LayoutHarness.Descendants(root).SelectMany(box => box.Words).Single(word => word.Text == text);

        [Theory]
        [InlineData("padding:0 20pt")]
        [InlineData("border-left:40pt solid")]
        [InlineData("padding-right:30pt;border-right:10pt solid")]
        public async Task ItStandsBetweenTheWordsBesideIt(string style)
        {
            var root = await LayOut($"<div>ab<span id='e' style='{style}'></span>cd</div>");
            var rectangle = LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single();

            Assert.Equal(40, rectangle.Width, 1);
            Assert.Equal(Word(root, "ab").Right, rectangle.Left, 1);
            Assert.Equal(Word(root, "cd").Left, rectangle.Right, 1);
        }

        [Fact]
        public async Task ItsMarginsAreAroundIt()
        {
            var root = await LayOut("<div>ab<span id='e' style='margin:0 5pt;padding:0 20pt'></span>cd</div>");
            var rectangle = LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single();

            Assert.Equal(5, rectangle.Left - Word(root, "ab").Right, 1);
            Assert.Equal(40, rectangle.Width, 1);
            Assert.Equal(5, Word(root, "cd").Left - rectangle.Right, 1);
        }

        [Fact]
        public async Task ALineHoldingNothingElseIsThere()
        {
            var root = await LayOut("<div id='c'><span id='e' style='padding:0 20pt'></span></div>");

            Assert.Equal(40, LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single().Width, 1);
            Assert.InRange(LayoutHarness.FindById(root, "c")!.ActualBottom - LayoutHarness.FindById(root, "c")!.Location.Y, 8, 40);
        }

        [Fact]
        public async Task GeneratedContentWithoutTextHasItsEdges()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><style>body{margin:0}.q::before{content:\"\";padding:0 20pt;border-bottom:1pt solid}</style></head><body><div class='q'>ab</div><div>cd</div></body></html>",
                pageWidth: 400, pageHeight: 600, margin: 30);

            Assert.Equal(40, Word(root, "ab").Left - Word(root, "cd").Left, 1);
        }

        // The spaces on both sides of it are one space, before it (css-text-3 section 4.1.1), and one at the start of the line is none.
        [Fact]
        public async Task SpacesAroundItCollapse()
        {
            var root = await LayOut("<div>ab <span id='e' style='padding:0 20pt'></span> cd</div><div>ab <i>cd</i></div><div> <span id='f' style='padding:0 20pt'></span> ef</div>");
            var words = LayoutHarness.Descendants(root).SelectMany(box => box.Words).Where(word => word.Text == "cd").ToList();
            var rectangle = LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single();
            var atStart = LayoutHarness.FindById(root, "f")!.Rectangles.Values.Single();

            Assert.Equal(words[1].Left + 40, words[0].Left, 1);
            Assert.Equal(words[0].Left, rectangle.Right, 1);
            Assert.Equal(30, atStart.Left, 1);
            Assert.True(Word(root, "ef").Left > atStart.Right - 0.1);
        }

        // It goes with the text before it: a line does not end between them, and may end after it where there is a space.
        [Fact]
        public async Task ALineMayEndBehindItAndNotBeforeIt()
        {
            var root = await LayOut("<div style='width:60pt'>abcdef<span id='e' style='padding:0 20pt'></span> gh</div>");
            var rectangle = LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single();

            Assert.Equal(Word(root, "abcdef").Right, rectangle.Left, 1);
            Assert.True(Word(root, "gh").Top > Word(root, "abcdef").Top + 5);
            Assert.Equal(Word(root, "abcdef").Left, Word(root, "gh").Left, 1);
        }

        [Fact]
        public async Task FromRightToLeftItStandsToTheLeftOfTheWordBeforeIt()
        {
            var root = await LayOut("<div dir='rtl'>אב<span id='e' style='padding:0 20pt'></span>גד</div>");
            var rectangle = LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single();

            Assert.Equal(Word(root, "אב").Left, rectangle.Right, 1);
            Assert.Equal(Word(root, "גד").Right, rectangle.Left, 1);
        }

        // A line break at the end of an inline: its end edge is in the line it ends, not alone at the start of the next.
        [Fact]
        public async Task TheEndEdgeOfAnInlineThatEndsInALineBreakIsInThatLine()
        {
            var root = await LayOut("<div>x<span id='e' style='padding:0 10pt'>ab<br></span>cd</div>");

            Assert.Equal(Word(root, "x").Left, Word(root, "cd").Left, 1);
            Assert.Equal(Word(root, "ab").Right + 10, LayoutHarness.FindById(root, "e")!.Rectangles.Values.First().Right, 1);
        }

        [Fact]
        public async Task InVerticalTextItStandsBetweenTheWordsAboveAndBelow()
        {
            var root = await LayOut("<div style='writing-mode:vertical-rl;height:200pt'>ab<span id='e' style='padding:20pt 0'></span>cd</div>");

            Assert.Equal(40, Word(root, "cd").Top - Word(root, "ab").Bottom, 1);
            Assert.Equal(40, LayoutHarness.FindById(root, "e")!.Rectangles.Values.Single().Height, 1);
        }
    }
}

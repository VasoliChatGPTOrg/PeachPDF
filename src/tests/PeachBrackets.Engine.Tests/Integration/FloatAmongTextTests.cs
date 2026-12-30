using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A float that stands among the words of a paragraph, above all a picture: the space and the line it stands in, the indent of the line beside it, what is
    /// written together around it, and the margins it is placed by. The expected places are those of Chromium.
    /// </summary>
    public class FloatAmongTextTests
    {
        private const string Gif = "src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'";

        private static async Task<CssBox> LayoutAsync(string html) => (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
            "<style>body{margin:0;font:14px/20px DejaVu Serif,serif}p{margin:0}</style>" + html), pageWidth: 400, pageHeight: 600)).Root;

        private static string Lines(CssBox root) => string.Join('|', LayoutHarness.FindById(root, "a")!.LineBoxes
            .Select(line => string.Join(' ', line.Words.Select(word => word.Text).Where(text => !string.IsNullOrEmpty(text)))));

        private static CssRect Word(CssBox root, string text) => LayoutHarness.FindById(root, "a")!.LineBoxes.SelectMany(line => line.Words).Single(word => word.Text == text);

        /// <summary>A blockified picture was given a block of its own among the text, which ended the line before it and began another after it.</summary>
        [Theory]
        [InlineData("<img " + Gif + " style='float:right;width:40px;height:30px'>")]
        [InlineData("<img " + Gif + " style='float:right;width:40px;height:30px;display:block'>")]
        [InlineData("<svg style='float:right;width:40px;height:30px' viewBox='0 0 4 3'></svg>")]
        [InlineData("<a href='#x'><img " + Gif + " style='float:right;width:40px;height:30px'></a>")]
        [InlineData("<span style='float:right;width:40px;height:30px'></span>")]
        public async Task APictureDoesNotEndTheLine(string floated)
        {
            var root = await LayoutAsync($"<p id=a style='width:200px'>aaaa bbbb {floated} cccc dddd eeee ffff</p>");

            Assert.Equal("aaaa bbbb cccc dddd|eeee ffff", Lines(root));
        }

        /// <summary>css-text-3 section 1.5: boxes that are not of the flow are ignored where white space is concerned, so the words around one are a space apart.</summary>
        [Theory]
        [InlineData("<i>aaaa</i> {0} bbbb", "float:left;")]
        [InlineData("<i>aaaa</i> {0}bbbb", "float:left;")]
        [InlineData("<i>aaaa</i>{0} bbbb", "float:left;")]
        [InlineData("aaaa{0} bbbb", "float:right;")]
        [InlineData("<i>aaaa</i> {0} <b>bbbb</b>", "float:left;")]
        [InlineData("<i>aaaa</i> {0} {0} <b>bbbb</b>", "float:left;")]
        [InlineData("<i>aaaa</i>{0} <b>bbbb</b>", "float:right;")]
        [InlineData("<i>aaaa</i><u>{0} bbbb</u>", "float:left;")]
        [InlineData("<i>aaaa</i> {0} <b>bbbb</b>", "position:absolute;")]
        [InlineData("<i>aaaa</i> {0} <b>bbbb</b>", "display:none;")]
        public async Task TheSpaceBesideIt_IsKept(string html, string style)
        {
            var root = await LayoutAsync($"<p id=a style='font-family:DejaVu Serif'>{html.Replace("{0}", $"<span style='{style}width:20px;height:10px'></span>")}</p>"
                + "<p id=b>aaaa bbbb</p>");
            var words = LayoutHarness.FindById(root, "b")!.LineBoxes[0].Words;

            Assert.Equal(words[^1].Left - words[0].Right, Word(root, "bbbb").Left - Word(root, "aaaa").Right, 1);
        }

        /// <summary>White space between a block and a float is still none.</summary>
        [Fact]
        public async Task BetweenBlocks_ThereIsNoSpace()
        {
            var root = await LayoutAsync("<div id=c><p>aaaa</p> <span style='float:left;width:20px;height:10px'></span> <span style='float:left;width:20px;height:10px'></span> <p>bbbb</p></div>");

            Assert.DoesNotContain(LayoutHarness.FindById(root, "c")!.Boxes, box => box is { IsFloated: false, HtmlTag: null });
        }

        /// <summary>CSS 2.1 section 9.5: the line box begins at the float, so the indent of the first line is measured from it.</summary>
        [Theory]
        [InlineData("ltr", "left", "")]
        [InlineData("ltr", "left", "aa ")]
        [InlineData("rtl", "right", "")]
        [InlineData("rtl", "right", "aa ")]
        public async Task TheIndent_IsMeasuredFromTheFloat(string direction, string side, string before)
        {
            var root = await LayoutAsync($"<p id=a dir={direction} style='width:200pt;text-indent:20pt'>{before}<span id=f style='float:{side};width:60pt;height:30pt'></span>bb cc</p>");
            var floated = LayoutHarness.FindById(root, "f")!;
            var words = LayoutHarness.FindById(root, "a")!.LineBoxes[0].Words;

            Assert.Equal(20, side == "left" ? words.Min(word => word.Left) - floated.ActualRight : floated.Location.X - words.Max(word => word.Right), 1);
        }

        /// <summary>The indent is a part of what the line has to have room for beside the float.</summary>
        [Fact]
        public async Task AnIndentWithNoRoomBesideTheFloat_SendsTheLineBelow()
        {
            var root = await LayoutAsync("<p id=a style='width:150pt;text-indent:45pt'><span style='float:left;width:90pt;height:30pt'></span>mmmm bb</p>");

            Assert.Equal(LayoutHarness.FindById(root, "a")!.Location.Y + 30, Word(root, "mmmm").OwnerBox.ContainingBlock.LineBoxes[0].LineTop, 1);
        }

        /// <summary>What is written together around a float goes to the next line together when the float leaves it no room, and stays when the float does not come beside the line.</summary>
        [Theory]
        [InlineData("aaaa bbbb cccc<span style='float:left;width:40px;height:10px'></span>dddd eeee", "aaaa bbbb|cccc dddd eeee")]
        [InlineData("aaaa bbbb cccc<span style='float:right;width:40px;height:10px'></span>dddd eeee", "aaaa bbbb|cccc dddd eeee")]
        [InlineData("aaaa bbbb cccc<span style='float:left;width:20px;height:10px'></span>dddd eeee", "aaaa bbbb cccc dddd|eeee")]
        [InlineData("aaaa bbbb cccc<span style='float:left;width:120px;height:10px'></span>dddd eeee", "aaaa bbbb cccc dddd|eeee")]
        public async Task WhatIsWrittenTogetherAroundIt_StaysTogether(string html, string lines) =>
            Assert.Equal(lines, Lines(await LayoutAsync($"<p id=a style='width:170px'>{html}</p>")));

        /// <summary>
        /// CSS 2.1 section 9.5.1 rules 1 to 3 speak of the margin edges, so a float is beside an earlier one whose margin box ends below the top of its own, though
        /// the border boxes are clear of each other. The second was placed below the first one's end by its own top margin, in the first one's margin.
        /// </summary>
        [Theory]
        [InlineData("left")]
        [InlineData("right")]
        public async Task FloatsWhoseMarginsOverlap_StandSideBySide(string side)
        {
            var root = await LayoutAsync($"<style>span{{float:{side};margin:4pt;width:40pt;height:23pt}}</style>"
                + "<p id=a style='width:300pt'><span id=f></span>aaaa<br>bbbb</p><p style='width:300pt'><span id=g></span>cccc</p>");
            var (first, second) = (LayoutHarness.FindById(root, "f")!, LayoutHarness.FindById(root, "g")!);

            Assert.Equal(first.Location.Y + 30, second.Location.Y, 1);
            Assert.Equal(side == "left" ? first.Location.X + 48 : first.Location.X - 48, second.Location.X, 1);
        }

        /// <summary>
        /// CSS 2.1 section 8.3.1: a picture that floats is not between the top margin of a box and that of its first block, so the two are one margin, and the
        /// picture is at the top of the box below it. The block around the picture kept them apart: the picture stood too high and the text too low.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public async Task APictureBeforeTheFirstBlock_LeavesTheMarginsOne(int pictures)
        {
            var html = string.Concat(Enumerable.Repeat("<img " + Gif + " style='float:left;width:40pt;height:30pt'>", pictures));
            var root = await LayoutAsync($"<p id=b style='margin:0 0 10pt'>x</p><div id=c>{html}<p id=a style='margin:24pt 0'>aaaa</p></div>");
            var top = LayoutHarness.FindById(root, "b")!.ActualBottom + 24;
            var box = LayoutHarness.FindById(root, "c")!;

            Assert.Equal(top, box.Location.Y, 1);
            Assert.Equal(top, LayoutHarness.FindById(root, "a")!.Location.Y, 1);
            Assert.All(Pictures(box), picture => Assert.Equal(top, picture.Location.Y, 1));
            Assert.Equal(pictures, Pictures(box).Length);

            static CssBox[] Pictures(CssBox box) => [.. box.Boxes.SelectMany(child => child.Boxes.Prepend(child)).Where(child => child.IsFloated)];
        }
    }
}

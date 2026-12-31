using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Entities;
using PeachBrackets.Html.Utils;
using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The attributes of HTML that mean a style mean it on the elements the HTML Standard names (section 15, "Rendering"; the expected values were read from Chromium), and nothing on any
    /// other. Converters from Mobipocket write <c>width</c> and <c>height</c> on every paragraph: taken for real, they printed all lines of a paragraph over each other.
    /// </summary>
    public class PresentationalHintElementsTests
    {
        private static async Task<CssBox> BoxAsync(string body) => LayoutHarness.FindById((await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body))).Item1, "x")!;

        private static async Task<string?> ValueAsync(string body, string property) => CssUtils.GetPropertyValue(await BoxAsync(body), property);

        [Theory]
        [InlineData("<p id='x' height='1em' width='10'>one two three</p>", "height")]
        [InlineData("<p id='x' height='1em' width='10'>one two three</p>", "width")]
        [InlineData("<div id='x' height='10'>x</div>", "height")]
        [InlineData("<ul><li id='x' width='10'>x</ul>", "width")]
        [InlineData("<hr id='x' height='10'>", "height")]
        [InlineData("<input id='x' height='90' value='x'>", "height")]
        [InlineData("<div id='x' bgcolor='red'>x</div>", "background-color")]
        [InlineData("<div id='x' color='red'>x</div>", "color")]
        [InlineData("<div id='x' border='3'>x</div>", "border-top-style")]
        [InlineData("<div id='x' hspace='3'>x</div>", "margin-left")]
        [InlineData("<div id='x' valign='top'>x</div>", "vertical-align")]
        [InlineData("<div id='x' nowrap>x</div>", "text-wrap-mode")]
        [InlineData("<table id='x' align='justify'><tr><td>x</table>", "float")]
        public async Task AttributeOfAnotherElement_MeansNothing(string body, string property)
        {
            var without = System.Text.RegularExpressions.Regex.Replace(body, "(id='x').*?>", "$1>");

            Assert.NotEqual(without, body);
            Assert.Equal(await ValueAsync(without, property), await ValueAsync(body, property));
        }

        // HTML Standard 2.3.4.4, "rules for parsing dimension values".
        [Theory]
        [InlineData("50", "50px")]
        [InlineData("50.5", "50.5px")]
        [InlineData("50%", "50%")]
        [InlineData(" 50px", "50px")]
        [InlineData("5em", "5px")]
        [InlineData("50.", "50px")]
        [InlineData("0", "auto")]
        [InlineData("2*", "auto")]
        [InlineData("-5", "auto")]
        [InlineData("+5", "auto")]
        [InlineData("wide", "auto")]
        [InlineData("", "auto")]
        public async Task Width_IsTheNumberItBeginsWith(string width, string expected) =>
            Assert.Equal(expected, await ValueAsync($"<table id='x' width='{width}'><tr><td>x</table>", "width"));

        // HTML Standard 2.3.6, "rules for parsing a legacy colour value".
        [Theory]
        [InlineData("red", "rgb(255, 0, 0)")]
        [InlineData(" RED ", "rgb(255, 0, 0)")]
        [InlineData("#0f0", "rgb(0, 255, 0)")]
        [InlineData("0f0", "rgb(0, 15, 0)")]
        [InlineData("ffcc00", "rgb(255, 204, 0)")]
        [InlineData("#abcdefabc", "rgb(171, 222, 171)")]
        [InlineData("rgb(1,2,3)", "rgb(0, 16, 48)")]
        [InlineData("chucknorris", "rgb(192, 0, 0)")]
        [InlineData("transparent", "rgb(0, 0, 255)")]
        [InlineData("", "rgb(0, 0, 255)")]
        public async Task Color_IsReadAsBrowsersReadIt(string color, string expected)
        {
            var actual = (await BoxAsync($"<p style='color:rgb(0,0,255)'><font id='x' color='{color}'>x</font></p>")).ActualColor;

            Assert.Equal(expected, $"rgb({actual.R}, {actual.G}, {actual.B})");
        }

        [Fact]
        public async Task Body_GivesItsMarginsAndTheColorsOfTextAndLinks()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><body id='b' text='red' link='#00ff00' leftmargin='30' marginheight='12' topmargin='50'>t <a id='a' href='#b'>l</a> <a id='n'>n</a></body></html>");
            var body = LayoutHarness.FindById(root, "b")!;

            Assert.Equal(("30px", "30px", "12px", "12px"), (body.MarginLeft.ToString(), body.MarginRight.ToString(), body.MarginTop.ToString(), body.MarginBottom.ToString()));
            Assert.Equal((255, 0), RedAndGreenOf(body));
            Assert.Equal((0, 255), RedAndGreenOf(LayoutHarness.FindById(root, "a")!));
            Assert.Equal((255, 0), RedAndGreenOf(LayoutHarness.FindById(root, "n")!));

            static (int, int) RedAndGreenOf(CssBox box) => (box.ActualColor.R, box.ActualColor.G);
        }

        // The name of a file is not the same in small letters on every disk; the attribute used to be read so.
        [Fact]
        public async Task Background_KeepsTheLettersOfTheAddress() =>
            Assert.Equal("Images/Paper.PNG", Assert.IsType<CssImage.Url>(Assert.Single((await BoxAsync("<table id='x' background=' Images/Paper.PNG '><tr><td>x</table>")).BackgroundImages!)).Href);

        [Theory]
        [InlineData("border", "solid", "1px")]
        [InlineData("border='3'", "solid", "3px")]
        [InlineData("border='0'", "none", "0px")]
        [InlineData("rules='all' border='2'", "solid", "2px")]
        [InlineData("frame='void' border='2'", "hidden", "2px")]
        [InlineData("frame='hsides'", "solid", "1px")]
        [InlineData("frame='below' border='4'", "hidden", "4px")]
        public async Task TheTopEdgeOfATable_IsWhatBorderFrameAndRulesSay(string attributes, string style, string width)
        {
            var body = $"<table id='x' {attributes}><tr><td>x</table>";

            Assert.Equal(style, await ValueAsync(body, "border-top-style"));
            Assert.Equal(width, await ValueAsync(body, "border-top-width"));
        }

        // The lines of the cells for every value of rules (HTML Standard 15.3.8); border alone draws them all.
        [Theory]
        [InlineData("border='2'", "solid", "solid")]
        [InlineData("rules='none' border='2'", "none", "none")]
        [InlineData("rules='groups' border='2'", "none", "none")]
        [InlineData("rules='rows'", "solid", "none")]
        [InlineData("rules='COLS'", "none", "solid")]
        [InlineData("rules='all'", "solid", "solid")]
        [InlineData("rules='some' border='0'", "none", "none")]
        public async Task TheLinesOfACell_AreWhatRulesSays(string attributes, string horizontal, string vertical)
        {
            var body = $"<table {attributes}><tr><td id='x'>x</table>";

            Assert.Equal((horizontal, vertical), (await ValueAsync(body, "border-bottom-style"), await ValueAsync(body, "border-right-style")));
        }

        [Theory]
        [InlineData("border='1'", 128)]
        [InlineData("border='1' bordercolor='#0a0a0a'", 10)]
        [InlineData("rules='all'", 0)]
        public async Task TheLinesOfACell_HaveTheColorOfTheTable(string attributes, int red) =>
            Assert.Equal(red, (await BoxAsync($"<table {attributes}><tr><td id='x'>x</table>")).ActualBorderTopColor.R);
    }
}

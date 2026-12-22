using PeachBrackets.Svg;
using PeachDrawing.Core;
using PeachPDF.Rendering;
using PeachPDF.Tests.TestSupport;
using System;
using System.Linq;
using System.Xml.Linq;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>
    /// <c>text-anchor</c> is inherited (SVG 2 §11.10.2) and is applied to every text chunk on its own (§11.5): to the characters from one with an absolute position up to the next such one.
    /// The recording canvas makes every character 0.6 em wide, 12 units here.
    /// </summary>
    public class SvgTextAnchorTests
    {
        private static readonly HtmlRenderContext RenderContext = new() { PixelsPerPoint = 1.0 };

        private static TestRecordingGraphics Render(string content)
        {
            var markup = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 100" font-size="20"><path id="line" d="M0,50 L400,50" fill="none"/>{content}</svg>""";
            var canvas = new TestRecordingGraphics();
            SvgRenderer.RenderInto(canvas, SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), RenderContext), new Rect(0, 0, 400, 100));
            return canvas;
        }

        private static (string Text, double X)[] Drawn(string content) => [.. Render(content).DrawStringCalls.Select(call => (call.Text, Math.Round(call.PaintPoint.X, 3)))];

        [Theory]
        [InlineData("""<text text-anchor="middle" x="100" y="50">abcd</text>""", 76)]
        [InlineData("""<g text-anchor="middle"><text x="100" y="50">abcd</text></g>""", 76)]
        [InlineData("""<g style="text-anchor: end"><g><text x="100" y="50">abcd</text></g></g>""", 52)]
        [InlineData("""<text text-anchor="middle" y="50"><tspan x="100">abcd</tspan></text>""", 76)]
        [InlineData("""<g text-anchor="end"><text text-anchor="start" x="100" y="50">abcd</text></g>""", 100)]
        [InlineData("""<g text-anchor="end"><text text-anchor="initial" x="100" y="50">abcd</text></g>""", 100)]
        [InlineData("""<g text-anchor="end"><text text-anchor="inherit" x="100" y="50">abcd</text></g>""", 52)]
        [InlineData("""<g text-anchor="end"><text text-anchor="center" x="100" y="50">abcd</text></g>""", 52)]
        public void TheAnchor_IsInherited(string content, double x)
        {
            Assert.Equal([("abcd", x)], Drawn(content));
        }

        [Fact]
        public void EveryLineOfACenteredText_IsCentered()
        {
            var drawn = Drawn("""
                <text text-anchor="middle">
                  <tspan x="100" y="40">One</tspan>
                  <tspan x="100" dy="20">Longer</tspan>
                </text>
                """);

            Assert.Equal([("One", 82), ("Longer", 64)], drawn.Where(call => call.Text != " "));
        }

        [Fact]
        public void AChunkIsPlaced_ByTheAnchorOfItsFirstCharacter()
        {
            Assert.Equal([("One", 82), ("Two", 100)], Drawn("""<text text-anchor="middle" x="100" y="40">One<tspan x="100" dy="20" text-anchor="start">Two</tspan></text>"""));
        }

        [Fact]
        public void TextOnAPath_TakesTheAnchorOfTheTextAroundIt()
        {
            static double[] Places(string attributes, string pathAttributes) =>
                [.. Render($"""<text {attributes}><textPath href="#line" startOffset="50%" {pathAttributes}>abcd</textPath></text>""").PushTransformCalls.Select(matrix => Math.Round((double)matrix.M31, 3)).Where(x => x > 0)];

            Assert.Equal([182, 194, 206, 218], Places("""text-anchor="middle" """, ""));
            Assert.Equal([206, 218, 230, 242], Places("""text-anchor="middle" """, """text-anchor="start" """));
        }

        [Theory]
        [InlineData("start", 152)]
        [InlineData("middle", 176)]
        [InlineData("end", 200)]
        public void TheStartOfTextFromRightToLeft_IsItsRightEnd(string anchor, double x)
        {
            Assert.Equal([("\u05E9\u05DC\u05D5\u05DD", x)], Drawn($"""<text direction="rtl" text-anchor="{anchor}" x="200" y="50">&#x5E9;&#x5DC;&#x5D5;&#x5DD;</text>"""));
        }

        [Fact]
        public void EveryChunkOfTextFromRightToLeft_StandsAtItsOwnPosition()
        {
            Assert.Equal([("\u05D0\u05D1", 176), ("\u05D2", 88)], Drawn("""<text direction="rtl" y="50"><tspan x="200">&#x5D0;&#x5D1;</tspan><tspan x="100">&#x5D2;</tspan></text>"""));
        }

        [Fact]
        public void AShiftAlongALineFromRightToLeft_MovesWhatIsReadAfterIt()
        {
            // The second letter stands left of the first one, and a dx of 10 takes it that much to the right again.
            var drawn = Drawn("""<text direction="rtl" x="200" dx="0 10" y="50">&#x5D0;&#x5D1;</text>""");

            Assert.Equal([("\u05D0", 188), ("\u05D1", 186)], drawn.OrderBy(call => call.Text, StringComparer.Ordinal));
        }
    }
}

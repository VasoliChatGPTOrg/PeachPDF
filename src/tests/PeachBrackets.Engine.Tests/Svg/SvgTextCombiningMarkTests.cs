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
    /// A letter and the combining marks after it are one typographic character of SVG text (SVG 2 §11.5): they are measured, placed, turned and drawn together. What the lists of
    /// positions say for a mark counts for nothing, but for its <c>dx</c> and <c>dy</c>, which move the character after it.
    /// </summary>
    public class SvgTextCombiningMarkTests
    {
        private static readonly HtmlRenderContext RenderContext = new() { PixelsPerPoint = 1.0 };

        private const string Accented = "q\u030C";

        private static TestRecordingGraphics Render(string textAttributes, string content)
        {
            var markup = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 100"><path id="line" d="M0,50 L400,50"/><text y="50" font-size="20" {textAttributes}>{content}</text></svg>""";
            var canvas = new TestRecordingGraphics();
            SvgRenderer.RenderInto(canvas, SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), RenderContext), new Rect(0, 0, 400, 100));
            return canvas;
        }

        private static (string Text, double X)[] Drawn(TestRecordingGraphics canvas) => [.. canvas.DrawStringCalls.Select(call => (call.Text, Math.Round(call.PaintPoint.X, 3)))];

        [Fact]
        public void ThePositionGivenForAMark_IsPassedOver()
        {
            Assert.Equal([("a", 10), (Accented, 60), ("b", 110)], Drawn(Render("""x="10 60 90 110" """, $"a{Accented}b")));
        }

        [Fact]
        public void TheShiftGivenForAMark_MovesTheNextCharacter()
        {
            var plain = Drawn(Render("""x="10 60" dx="0 0 0 1" """, $"a{Accented}b"));
            var shifted = Drawn(Render("""x="10 60" dx="0 0 7 1" """, $"a{Accented}b"));

            Assert.Equal([("a", 10), (Accented, 60), ("b", plain[2].X + 7)], shifted);
        }

        [Fact]
        public void ALetterAndItsMark_AreTurnedTogether()
        {
            var canvas = Render("""x="10" rotate="10 30 50 0" """, $"a{Accented}b");

            Assert.Equal(["a", Accented, "b"], canvas.DrawStringCalls.Select(call => call.Text));
            var angles = canvas.PushTransformCalls.Select(matrix => Math.Round(Math.Atan2(matrix.M12, matrix.M11) * 180 / Math.PI)).Where(angle => angle != 0);
            Assert.Equal([10, 30], angles);
        }

        [Fact]
        public void TextOnAPath_HasOnePlaceForALetterAndItsMark()
        {
            var canvas = Render("", $"""<textPath href="#line">a{Accented}b</textPath>""");

            Assert.Equal(["a", Accented, "b"], canvas.DrawStringCalls.Select(call => call.Text));
        }

        [Fact]
        public void TextLength_LeavesNoGapBetweenALetterAndItsMark()
        {
            var canvas = Render("""x="10" textLength="200" """, $"a{Accented}b");

            Assert.Equal(["a", Accented, "b"], canvas.DrawStringCalls.Select(call => call.Text));
            var calls = canvas.DrawStringCalls;
            Assert.Equal(calls[1].PaintPoint.X - calls[0].PaintPoint.X - calls[0].Size.Width, calls[2].PaintPoint.X - calls[1].PaintPoint.X - calls[1].Size.Width, 3);
            Assert.Equal(210, calls[2].PaintPoint.X + calls[2].Size.Width, 3);
        }

        [Fact]
        public void AMarkInAnElementOfItsOwn_KeepsThePaintOfThatElement()
        {
            // A letter in black with a red accent is two elements, and each is drawn with its own paint, in the place the pen has reached.
            var canvas = Render("""x="10" """, """q<tspan fill="red">&#x30C;</tspan>b""");

            Assert.Equal(["q", "\u030C", "b"], canvas.DrawStringCalls.Select(call => call.Text));
        }
    }
}

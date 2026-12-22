using PeachBrackets.Svg;
using PeachDrawing.Core;
using PeachDrawing.Text.Shaping;
using PeachPDF.Rendering;
using PeachPDF.Tests.TestSupport;
using System;
using System.Linq;
using System.Xml.Linq;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>
    /// Text that is painted as one string is kerned by the font, so the places of its characters and its width have the kerning in them: otherwise centered text is off its center, and the
    /// element after it stands apart from it. The canvas of these tests makes every character 12 units wide and sets the two characters of the named pairs 4 units closer together.
    /// </summary>
    public class SvgTextKerningTests
    {
        private static readonly HtmlRenderContext RenderContext = new() { PixelsPerPoint = 1.0 };

        private sealed class KerningCanvas(string[] pairs) : TestRecordingGraphics
        {
            public override Size MeasureString(string str, Font font, ShapeSettings? features = null)
            {
                var size = base.MeasureString(str, font, features);
                var kerned = pairs.Sum(pair => str.Split(pair).Length - 1);
                return new Size(size.Width - 4 * kerned, size.Height);
            }
        }

        private static KerningCanvas Render(string content, params string[] pairs)
        {
            var markup = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 100" font-size="20"><path id="line" d="M0,50 L400,50" fill="none"/>{content}</svg>""";
            var canvas = new KerningCanvas(pairs);
            SvgRenderer.RenderInto(canvas, SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), RenderContext), new Rect(0, 0, 400, 100));
            return canvas;
        }

        private static (string Text, double X)[] Drawn(string content, params string[] pairs) => [.. Render(content, pairs).DrawStringCalls.Select(call => (call.Text, Math.Round(call.PaintPoint.X, 3)))];

        [Theory]
        [InlineData("middle", 80)]
        [InlineData("end", 60)]
        public void AnchoredText_IsPlacedByTheWidthItIsPaintedWith(string anchor, double x)
        {
            Assert.Equal([("AVAV", x)], Drawn($"""<text x="100" y="50" text-anchor="{anchor}">AVAV</text>""", "AV"));
        }

        [Fact]
        public void TheNextElement_StandsWhereKernedTextEnds()
        {
            Assert.Equal([("AV", 10), ("B", 30)], Drawn("""<text x="10" y="50">AV<tspan>B</tspan></text>""", "AV"));
        }

        [Theory]
        [InlineData("""<text x="10" y="50">A<tspan>V</tspan></text>""", 22)]
        [InlineData("""<text x="10" dx="0 3" y="50">AV</text>""", 25)]
        [InlineData("""<text x="10" dy="0 3" y="50">AV</text>""", 22)]
        [InlineData("""<text x="10 40" y="50">AV</text>""", 40)]
        [InlineData("""<text x="10" y="50" rotate="0 30">AV</text>""", 22)]
        public void CharactersThatArePaintedApart_AreNotKerned(string content, double x)
        {
            Assert.Equal([("A", 10), ("V", x)], Drawn(content, "AV"));
        }

        [Fact]
        public void TextLength_SpreadsKernedText()
        {
            Assert.Equal([("A", 10), ("V", 52), ("B", 98)], Drawn("""<text x="10" y="50" textLength="100">AVB</text>""", "AV"));
        }

        [Fact]
        public void TextOnAPath_IsKerned()
        {
            var canvas = Render("""<text><textPath href="#line">AVB</textPath></text>""", "AV");

            var starts = canvas.PushTransformCalls.Select(matrix => (double)matrix.M31).Where(x => x > 0).Zip(canvas.DrawStringCalls, (x, call) => Math.Round(x + call.PaintPoint.X, 3));
            Assert.Equal([0, 8, 20], starts);
        }

        [Fact]
        public void LettersTurnedRoundByAnOverride_AreKernedAsTheyStand()
        {
            // What is drawn for "VA" is an A with a V after it, and that is the pair the font has.
            const string attributes = """x="100" y="50" direction="rtl" unicode-bidi="bidi-override" """;

            Assert.Equal([("AV", 80)], Drawn($"<text {attributes}>VA</text>", "AV"));
            Assert.Equal([("VA", 76)], Drawn($"<text {attributes}>AV</text>", "AV"));
        }

        [Fact]
        public void LettersReadFromRightToLeft_AreKernedInTheOrderTheyAreRead()
        {
            const string letters = "&#x5D0;&#x5D1;", pair = "\u05D0\u05D1";

            Assert.Equal([("\u05D0\u05D1", 80)], Drawn($"""<text x="100" y="50" direction="rtl">{letters}</text>""", pair));
            Assert.Equal([("\u05D1\u05D0", 76)], Drawn($"""<text x="100" y="50" text-anchor="end" unicode-bidi="bidi-override">{letters}</text>""", pair));
        }

        [Fact]
        public void TextOfTwoDirections_IsNotKernedWhereTheyMeet()
        {
            // The space after the Latin letter belongs to the Hebrew text around it and stands on the other side of the letter.
            var drawn = Drawn("""<text x="200" y="50" direction="rtl">&#x5D0;A &#x5D1;</text>""", "A ");

            Assert.Equal(152, drawn.Min(call => call.X));
        }
    }
}

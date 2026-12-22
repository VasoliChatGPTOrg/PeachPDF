using PeachPDF.Rendering;
using PeachDrawing.PDF;
using PeachDrawing.Core;
using PeachBrackets.Svg;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>Whitespace handling in SVG text: default collapsing, <c>xml:space="preserve"</c>, and <c>white-space</c> with <c>tab-size</c>.</summary>
    public class SvgTextWhitespaceTests
    {
        private static readonly HtmlRenderContext RenderContext = new() { PixelsPerPoint = 1.0 };

        private static TestRecordingGraphics Render(string textAttrs, string content, string svgAttrs = "")
        {
            var markup = $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 100" {svgAttrs}><text x="10" y="50" font-size="20" {textAttrs}>{content}</text></svg>""";
            var document = SvgTreeBuilder.Build(new XElementSvgSourceNode(XDocument.Parse(markup).Root!), RenderContext);
            var g = new TestRecordingGraphics();
            SvgRenderer.RenderInto(g, document, new Rect(0, 0, 200, 100));
            return g;
        }

        private static string Painted(string textAttrs, string content, string svgAttrs = "") => string.Concat(Render(textAttrs, content, svgAttrs).DrawStringCalls.Select(c => c.Text));

        private static (string Text, double X)[] Placed(string content) => [.. Render("", content).DrawStringCalls.Select(c => (c.Text, System.Math.Round(c.PaintPoint.X, 3)))];

        [Fact]
        public void Default_CollapsesAndTrims() => Assert.Equal("a b c", Painted("", "  a   b\n  c  "));

        [Fact]
        public void XmlSpacePreserve_KeepsEverySpace_AndTurnsNewlinesAndTabsIntoSpaces() =>
            Assert.Equal("  a   b    c  ", Painted("""xml:space="preserve" """, "  a   b\n\t  c  ").Replace("\t", "<tab>"));

        [Fact]
        public void XmlSpaceDefault_ResetsInheritedPreserve() =>
            Assert.Equal("a b", Painted("""xml:space="default" """, "  a    b  ", """xml:space="preserve" """));

        [Fact]
        public void XmlSpace_IsInherited() => Assert.Equal(" a  b ", Painted("", " a  b ", """xml:space="preserve" """));

        [Theory]
        [InlineData("pre")]
        [InlineData("pre-wrap")]
        [InlineData("break-spaces")]
        public void WhiteSpace_PreserveValues_KeepSpaces(string value) =>
            Assert.Equal(" a  b ", Painted($"style=\"white-space: {value}\" ", " a  b "));

        [Theory]
        [InlineData("normal")]
        [InlineData("nowrap")]
        [InlineData("pre-line")]
        public void WhiteSpace_CollapsingValues_Collapse(string value) =>
            Assert.Equal("a b", Painted($"style=\"white-space: {value}\" ", " a  b "));

        [Fact]
        public void WhiteSpacePre_TabBecomesTabSizeSpaces() =>
            Assert.Equal("a" + new string(' ', 4) + "b", Painted("""style="white-space: pre; tab-size: 4" """, "a\tb"));

        [Fact]
        public void WhiteSpacePre_DefaultTabSizeIsEight() =>
            Assert.Equal("a" + new string(' ', 8) + "b", Painted("""style="white-space: pre" """, "a\tb"));

        // The space that is left of white space around the start tag of an element is the first one, which stands before the tag (CSS Text 3 §4.1.1). It must not be the first character of the
        // element, as that is the one its x is for: every line of a text written as a tspan for each line began a space too far to the right.
        [Fact]
        public void WhiteSpaceBetweenLines_DoesNotMoveThem() =>
            Assert.Equal([("One ", 10), ("Two", 10), ("Three", 10)], Placed("""
                One
                <tspan x="10" dy="20">Two</tspan>
                <tspan x="10" dy="20">Three</tspan>
                """).Where(call => call.Text != " "));

        [Fact]
        public void AListOfPositions_BeginsWithTheFirstLetterOfItsElement() =>
            Assert.Equal([("ab ", 10), ("c", 100), ("d", 150)], Placed("""ab <tspan x="100 150">cd</tspan>"""));

        [Fact]
        public void WhiteSpaceOnBothSidesOfATag_IsOneSpaceInFrontOfIt() =>
            Assert.Equal([("ab ", 10), ("cd ", 46), ("ef", 82)], Placed("ab <tspan> cd </tspan> ef"));

        [Fact]
        public void TheLastSpaceOfTheText_GoesFromTheElementItIsIn() =>
            Assert.Equal([("ab ", 10), ("cd", 46)], Placed("ab <tspan>cd <tspan> </tspan></tspan> "));

        [Fact]
        public void PreservedWhitespace_SpansTspanBoundaries() =>
            Assert.Equal("a  b", Painted("""xml:space="preserve" """, "a <tspan> </tspan>b"));
    }
}

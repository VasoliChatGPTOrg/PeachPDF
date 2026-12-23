using PeachBrackets.Building;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.Utils;
using PeachBrackets.Svg;
using PeachDrawing.Core;
using PeachPDF;
using PeachPDF.Rendering;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The style sheet the host passes (<see cref="HtmlDocumentOptions.UserStyleSheet"/>, <see cref="HtmlDocumentOptions.StyleSheet"/>) against the document's own. What it declares
    /// <c>!important</c> is a user style sheet's important declaration (CSS Cascade 4 §6.1): it holds over every declaration of the document, its important ones and the important ones of a
    /// <c>style</c> attribute included. Its normal declarations are those of an author style sheet before the document's first.
    /// </summary>
    public class HostStyleSheetCascadeTests
    {
        private const string Blue = "rgb(0, 0, 255)";
        private const string Red = "rgb(255, 0, 0)";

        /// <summary>Every document below has a paragraph <c>#t</c>, which the host makes blue and the document red.</summary>
        [Theory]
        [InlineData("a later rule of the document", "p { color: blue !important }", "p { color: red !important }", "")]
        [InlineData("a more specific one", "p { color: blue !important }", "p#t.c { color: red !important }", "")]
        [InlineData("the style attribute", "p { color: blue !important }", "", "color: red !important")]
        [InlineData("a rule and the style attribute", "p { color: blue !important }", "#t { color: red !important }", "color: red !important")]
        [InlineData("a rule in a layer, which holds over the document's others", "p { color: blue !important }", "@layer one { p { color: red !important } }", "")]
        [InlineData("a rule in a layer before the host's own", "@layer one, two; @layer two { p { color: blue !important } }", "@layer one { p { color: red !important } }", "")]
        [InlineData("a rule that is imported", "p { color: blue !important }", "@import url('data:text/css,p{color:red!important}');", "")]
        [InlineData("a nested rule", "body { p { color: blue !important } }", "body { & #t { color: red !important } }", "")]
        [InlineData("the custom property the document reads", "p { --c: blue !important }", "p { --c: red !important; color: var(--c) !important }", "--c: red !important")]
        [InlineData("a value that reads a custom property of the document", "p { color: var(--c) !important }", "p { --c: blue; color: red !important }", "")]
        [InlineData("a keyword", "body { color: blue } p { color: inherit !important }", "p { color: red !important }", "")]
        [InlineData("a shorthand", "p { all: unset !important; color: blue !important }", "p { all: revert !important; color: red !important }", "")]
        public async Task AnImportantDeclarationOfTheHostHoldsAgainst(string what, string host, string css, string style)
        {
            var t = await Paragraph(host, css, style);

            Assert.True(Blue == t.Color, $"{what}: {t.Color}");
        }

        /// <summary>Between the host's own important declarations the ones of the cascade within one origin decide: the layer (the first one wins), the specificity, the order.</summary>
        [Theory]
        [InlineData("p { color: green !important } #t { color: blue !important } p { color: teal !important }")]
        [InlineData("p { color: green !important } p { color: blue !important }")]
        [InlineData("@layer one, two; #t { color: green !important } @layer one { p { color: blue !important } } @layer two { #t { color: teal !important } }")]
        [InlineData("p { color: blue !important } #t { color: green }")]
        public async Task TheHostsImportantDeclarationsCascadeAmongThemselves(string host)
        {
            Assert.Equal(Blue, (await Paragraph(host, "p { color: red !important }")).Color);
        }

        [Theory]
        [InlineData("a later rule of the document wins", "p { color: blue }", "p { color: red }", "", Red)]
        [InlineData("a more specific rule of the host's wins", "p#t { color: blue }", "p { color: red }", "", Blue)]
        [InlineData("a less specific one of the document's does not", "p { color: blue }", "* { color: red }", "", Blue)]
        [InlineData("unless the host's has no specificity", ":where(p) { color: blue }", "* { color: red }", "", Red)]
        [InlineData("an important one of the document's wins", "p#t { color: blue }", "p { color: red !important }", "", Red)]
        [InlineData("and the style attribute", "p#t { color: blue }", "", "color: red", Red)]
        public async Task ANormalDeclarationOfTheHostIsOneOfAnAuthorStyleSheetBeforeTheDocuments(string what, string host, string css, string style, string expected)
        {
            var t = await Paragraph(host, css, style);

            Assert.True(expected == t.Color, $"{what}: {t.Color}");
        }

        [Fact]
        public async Task RevertInAnImportantDeclarationOfTheHostGoesBackToTheUserAgent()
        {
            // The user agent's margin of a paragraph is 1em, which is 12pt here, and not what the host or the document declare normally.
            var t = await Paragraph("p { margin: 5pt } p { margin: revert !important }", "p { font-size: 12pt; margin: 40pt } p { margin-top: 60pt !important }", "margin-bottom: 70pt !important");

            Assert.Equal("1em 1em 0", Margins(t));

            // revert-layer has no layer below it to go back to.
            t = await Paragraph("p { margin: 5pt } @layer one { p { margin: revert-layer !important } }", "p { font-size: 12pt; margin: 40pt } p { margin-top: 60pt !important }", "margin-bottom: 70pt !important");

            Assert.Equal("1em 1em 0", Margins(t));
        }

        [Fact]
        public async Task TheHostsImportantDeclarationsHoldForThePseudoElements()
        {
            const string host = "p::before, p::first-letter, p::first-line, p::selection, li::marker { color: blue !important }";
            const string css = "#t::before { content: 'x'; color: red !important } #t::first-line { color: red !important } #t::selection { color: red !important } #l::marker { color: red !important }";

            var document = await Load(host, css, "<p id='t'>text</p><ul><li id='l'>item</li></ul>");
            var t = ById(document, "t");

            Assert.Equal(Blue, Descendants(t).First(box => box.IsBeforePseudoElement).Color);
            Assert.Equal(Blue, t.ResolvedFirstLineStyle!.Color);
            Assert.Equal(Blue, DomParser.ResolveSelectionStyle(document.Container, t)!.Color);
            Assert.Equal(Blue, Descendants(ById(document, "l")).First(box => box.IsMarkerPseudoElement).Color);

            // With generated content before it, the first letter would be that content's.
            document = await Load(host, "#t::first-letter { color: red !important }", "<p id='t'>text</p>");
            Assert.Equal(Blue, Descendants(ById(document, "t")).Single(box => box.IsFirstLetterPseudoElement).Color);
        }

        [Fact]
        public async Task TheHostsImportantDeclarationsHoldOnTheFirstLine()
        {
            // An inline on a first line takes the ::first-line style for its parent's, with its own declarations over it in the order of the cascade.
            var document = await Load("i { color: blue !important }", "p::first-line { color: green } i { color: red !important }", "<p id='t'>one <i id='i' style='color: red !important'>two</i></p>");

            Assert.Equal(Blue, ById(document, "i").FirstLineInlineStyle!.Color);
        }

        /// <summary>The host's sheet is one of every shadow tree's, whose own rules, and those that cross its boundary, it holds over.</summary>
        [Theory]
        [InlineData("a rule of the tree", "i { color: red !important }", "", "i")]
        [InlineData("the :host rule of the tree", ":host { color: red !important }", "", "h")]
        [InlineData("the ::slotted() rule of the tree", "::slotted(b) { color: red !important }", "", "b")]
        [InlineData("the ::part() rule of the document", "", "#h::part(label) { color: red !important }", "i")]
        public async Task TheHostsImportantDeclarationsHoldInAShadowTree(string what, string shadowCss, string css, string id)
        {
            var document = await Load("i, b, #h { color: blue !important }", css,
                $"<div id='h'><template shadowrootmode='open'><style>{shadowCss}</style><i id='i' part='label'>i</i><slot></slot></template><b id='b'>b</b></div>");

            Assert.True(Blue == ById(document, id).Color, $"{what}: {ById(document, id).Color}");
            Assert.Equal(id == "h" ? Blue : Red, await ColorWithout());

            async Task<string> ColorWithout()
            {
                var without = await Load("#h { color: blue }", css,
                    $"<div id='h'><template shadowrootmode='open'><style>{shadowCss.Replace(":host", ":host(.none)")}</style><i id='i' part='label'>i</i><slot></slot></template><b id='b'>b</b></div>");
                return ById(without, id).Color;
            }
        }

        /// <summary>The properties of an inline SVG are looked up by its own builder, in the order of the same cascade.</summary>
        [Theory]
        [InlineData("rect { fill: blue !important }", "rect { fill: red !important }", "", Blue)]
        [InlineData("rect { fill: blue !important }", "", "fill: red !important", Blue)]
        [InlineData("rect { fill: blue !important }", "#r { fill: red !important }", "fill: red !important", Blue)]
        [InlineData("rect { fill: blue }", "", "fill: red", Red)]
        [InlineData("rect { fill: blue }", "rect { fill: red !important }", "", Red)]
        [InlineData("rect { fill: blue }", "rect { fill: lime !important }", "fill: red !important", Red)]
        [InlineData("", "@layer one { rect { fill: red !important } } rect { fill: lime !important }", "", Red)]
        public async Task TheHostsImportantDeclarationsHoldInAnInlineSvg(string host, string css, string style, string expected)
        {
            var document = await Load(host, css, $"<svg id='s' width='10' height='10'><rect id='r' width='10' height='10' fill='white' style='{style}'/></svg>");

            var drawing = SvgTreeBuilder.Build(new CssBoxSvgSourceNode((CssBoxSvg)ById(document, "s")), document.Container.RenderContext);
            var fill = Assert.Single(drawing.Children).Fill!.PaintColor;
            Assert.Equal(expected, $"rgb({fill.R}, {fill.G}, {fill.B})");
        }

        /// <summary>The animation origin is under every important declaration, the host's too, and which animations there are is what the cascade says last.</summary>
        [Theory]
        [InlineData("p { color: blue !important }", "p { animation: k 1s linear both; color: red !important }")]
        [InlineData("p { animation: none !important; color: blue }", "p { animation: k 1s linear both !important }")]
        [InlineData("p { --c: blue !important }", "@keyframes v { from, to { color: var(--c) } } p { --c: red !important; animation: v 1s linear both }")]
        public async Task TheHostsImportantDeclarationsHoldOverAnAnimation(string host, string css)
        {
            var document = await Load(host, "@keyframes k { from, to { color: lime } } " + css, "<p id='t'>text</p>", options => options.AnimationProgress = 0.5);

            Assert.Equal(PaintColor.FromArgb(255, 0, 0, 255), ById(document, "t").ActualColor);
        }

        [Fact]
        public async Task AStyleSheetParsedOnceIsTheHostsInEveryDocumentAndAPagesOwnInADeclarativeOne()
        {
            var context = new HtmlRenderContext();
            var sheet = await StyleSheet.ParseAsync(context, "p { color: blue !important }");
            const string body = "<p id='t' style='color: red !important'>text</p>";

            for (var load = 0; load < 2; load++)
                Assert.Equal(Blue, ById(await Load(null, "p { color: red !important }", body, options => options.StyleSheet = sheet, context), "t").Color);

            // With no style sheet of its own, too.
            Assert.Equal(Blue, ById(await Load(null, "", body, options => options.StyleSheet = sheet, context), "t").Color);

            // Rules added after a document was made of it.
            await sheet.AddAsync("p { font-weight: 800 !important }");
            var later = ById(await Load(null, "p { font-weight: 100 !important }", body, options => options.StyleSheet = sheet, context), "t");
            Assert.Equal((Blue, "800"), (later.Color, CssUtils.GetPropertyValue(later, "font-weight")));

            // The style sheet of a declarative page is the page's own, and so is the one of an HTML fragment in it: an attribute wins there as it does in a document.
            var own = await new PdfGenerator().ParseStyleSheet("p { color: rgb(0, 0, 255) !important }");
            var (root, _) = await DeclarativeHarness.BuildAndLayoutAsync(page => page.Content(content => content.Html(body, own)), own);
            Assert.Equal(Red, Descendants(root).Single(box => box.HtmlTag is { Name: "p" }).Color);
            Assert.Equal(Blue, ById(await Load(null, "", body, options => options.StyleSheet = own.StyleSheet), "t").Color);
        }

        private static string Margins(CssBox box) => string.Join(' ', new[] { "margin-top", "margin-bottom", "margin-left" }.Select(name => CssUtils.GetPropertyValue(box, name)));

        private static async Task<CssBox> Paragraph(string host, string css, string style = "") =>
            ById(await Load(host, css, $"<p id='t' class='c' style='{style}'>text</p>"), "t");

        private static async Task<HtmlDocument> Load(string? host, string css, string body, Action<HtmlDocumentOptions>? adjust = null, RenderContext? context = null)
        {
            var options = new HtmlDocumentOptions { UserStyleSheet = host };
            adjust?.Invoke(options);
            return await HtmlDocument.LoadAsync($"<!DOCTYPE html><html><head><style>{css}</style></head><body>{body}</body></html>", context ?? new HtmlRenderContext(), options);
        }

        private static CssBox ById(HtmlDocument document, string id) => Descendants(document.Container.Root!).First(box => box.HtmlTag?.TryGetAttribute("id") == id);

        private static System.Collections.Generic.IEnumerable<CssBox> Descendants(CssBox root) => LayoutHarness.Descendants(root);
    }
}

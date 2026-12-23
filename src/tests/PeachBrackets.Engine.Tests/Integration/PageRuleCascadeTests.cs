using PeachBrackets;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html;
using PeachDrawing.PDF;
using PeachPDF;
using PeachPDF.Rendering;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The cascade of <c>@page</c> rules is the cascade of style rules (css-page-3 §4.4): each declaration on its own, the important ones over the normal ones, the document's
    /// own normal declarations over those of the sheet the host passes and the host's important ones over all (CSS Cascade 4 §6.1), then the specificity of the selector - a page
    /// name, then <c>:first</c> or <c>:blank</c>, then <c>:left</c> or <c>:right</c> - then the order of the rules.
    /// </summary>
    public class PageRuleCascadeTests
    {
        /// <summary>
        /// What each document of the theory below leaves on its first two pages: the sheet and the left and the top margin, in millimetres. The values are the ones the
        /// declarations state; Chromium 158 prints every one of these documents with them (measured on the text of its pages).
        /// </summary>
        public static TheoryData<string, string, string> AuthorRules => new()
        {
            { "an important base margin is not overridden by a more specific normal one", "@page { size: A5; margin: 20mm !important } @page :first { margin: 40mm }", "A5 20 20 | A5 20 20" },
            { "an important margin is not overridden by a later normal one", "@page { size: A5; margin: 25mm !important } @page { margin: 5mm }", "A5 25 25 | A5 25 25" },
            { "an important size is not overridden by a later normal one", "@page { size: A5 !important; margin: 10mm } @page { size: A4 }", "A5 10 10 | A5 10 10" },
            { "of two important declarations the more specific one decides", "@page { size: A5; margin: 15mm } @page :first { margin-left: 40mm !important } @page { margin-left: 10mm !important }", "A5 40 15 | A5 10 15" },
            { "one side is important and the others are not", "@page { size: A5; margin: 15mm; margin-left: 30mm !important } @page :left { margin: 5mm }", "A5 30 15 | A5 30 5" },
            { "two rules for one page each give it the sides they declare", "@page { size: A5; margin: 20mm } @page :first { margin-top: 50mm } @page :right { margin-left: 40mm }", "A5 40 50 | A5 20 20" },
            { "two rules without a selector each give the page the sides they declare", "@page { size: A5; margin: 10mm } @page { margin-left: 30mm }", "A5 30 10 | A5 30 10" },
            { "a first page keeps its margin whatever a later rule for right pages says", "@page { size: A5; margin: 10mm } @page :first { margin-left: 40mm } @page :right { margin: 30mm }", "A5 40 30 | A5 10 10" },
            { "a page name is more specific than :first", ".x { page: x } @page { size: A5; margin: 20mm } @page x { margin-left: 50mm } @page :first { margin-left: 10mm }", "A5 50 20 | A5 50 20" },
            { "a page name and :first are more specific than the name", ".x { page: x } @page { size: A5; margin: 10mm } @page x:first { margin-left: 40mm } @page x { margin: 30mm }", "A5 40 30 | A5 30 30" },
            { "a rule for right pages adds to the one for the page name", ".x { page: x } @page { size: A5; margin: 20mm } @page x { margin-left: 50mm } @page :right { margin: 40mm }", "A5 50 40 | A5 50 20" },
            { "the size of the page name with the margin of the first page", ".x { page: x } @page { size: A4; margin: 20mm } @page x { size: A5 } @page :first { margin-left: 40mm }", "A5 40 20 | A5 20 20" },
            { "a rule for another medium does not apply", "@page { size: A5; margin: 10mm } @media screen { @page { margin: 40mm } } @media (min-width: 5000px) { @page :left { margin: 40mm } }", "A5 10 10 | A5 10 10" },
            { "one for print does", "@page { size: A5; margin: 10mm } @media print { @page { margin: 40mm } @page :left { margin-left: 20mm } }", "A5 40 40 | A5 20 40" },
            { "every em of a page is one of its own font size", "@page { size: A5; margin: 2em; font-size: 36pt } @page :first { margin-left: 4em; font-size: 18pt }", "A5 25.4 12.7 | A5 25.4 25.4" },
        };

        [Theory]
        [MemberData(nameof(AuthorRules))]
        public async Task TheRulesOfADocumentCascadeDeclarationByDeclaration(string what, string css, string pages)
        {
            Assert.True(pages == await PagesOf(css), $"{what}: {await PagesOf(css)}");
        }

        /// <summary>The sheet of the host (<see cref="HtmlDocumentOptions.UserStyleSheet"/>) against the rules of the document.</summary>
        [Theory]
        [InlineData("a normal size of the host's yields", "@page { size: A6; margin: 10mm }", "@page { size: A5 }", "A5 10 10 | A5 10 10")]
        [InlineData("an important size of the host's holds", "@page { size: A6 !important; margin: 10mm }", "@page { size: A4 }", "A6 10 10 | A6 10 10")]
        [InlineData("and against an important one", "@page { size: A6 !important; margin: 10mm }", "@page { size: A4 !important }", "A6 10 10 | A6 10 10")]
        [InlineData("and against one for a page name", "@page { size: A6 !important; margin: 10mm }", ".x { page: x } @page x { size: A4 }", "A6 10 10 | A6 10 10")]
        [InlineData("an important margin of the host's holds on every page", "@page { size: A5; margin: 10mm !important }",
            ".x { page: x } @page { margin: 20mm } @page :first { margin: 0 } @page :left { margin: 30mm !important } @page x { margin: 40mm }", "A5 10 10 | A5 10 10")]
        [InlineData("a normal margin of the host's yields whatever its selector", "@page { size: A5; margin: 10mm } @page :right { margin: 12mm } @page :left { margin: 14mm }",
            "@page { margin: 20mm }", "A5 20 20 | A5 20 20")]
        [InlineData("and stays where the document declares nothing", "@page { size: A5; margin: 10mm } @page :right { margin: 12mm } @page :left { margin: 14mm }",
            "@page { margin-top: 20mm }", "A5 12 20 | A5 14 20")]
        [InlineData("a page name of the host's yields only to what the document declares", "@page { size: A5; margin: 10mm } .x { page: x } @page x { margin: 12mm }",
            "@page :left { margin-left: 20mm }", "A5 12 12 | A5 20 12")]
        public async Task TheHostsRulesAreWeakerThanTheDocumentsAndItsImportantOnesStronger(string what, string host, string css, string pages)
        {
            Assert.True(pages == await PagesOf(css, host), $"{what}: {await PagesOf(css, host)}");
        }

        /// <summary>
        /// The rules of a style sheet over a page the document builder makes: all of them that have no selector take part, not only the last, and what the builder set itself holds.
        /// </summary>
        [Fact]
        public async Task EveryRuleOfAStyleSheetTakesPartInADeclarativePage()
        {
            var sheet = await new PdfGenerator().ParseStyleSheet(
                "@page { size: 400pt 600pt; margin: 30pt !important; @top-left { content: 'one'; color: red } @top-right { content: 'right' } } "
                + "@page { margin: 50pt; margin-top: 60pt !important; @top-left { content: 'two' } } @media screen { @page { margin: 5pt !important } }");

            var (_, container) = await DeclarativeHarness.BuildAndLayoutAsync(page =>
            {
                page.MarginRight(20);
                page.Header(header => header.Text("header"));
                page.Content(content => content.Text("text"));
            }, sheet);

            Assert.Equal((30, 60, 20, 30), (container.MarginLeft, container.MarginTop, container.MarginRight, container.MarginBottom));
            var page = container.PageGeometry.GetPage(0);
            Assert.Equal((400, 600, 30, 60, 20, 30), (page.SheetWidthPt, page.SheetHeightPt, page.MarginLeftPt, page.MarginTopPt, page.MarginRightPt, page.MarginBottomPt));
            var boxes = container.MarginRulesOf(1, null).Select(rule => $"{rule.Selector!.Text} {rule.Style.Content} {rule.Style.Color}".Trim());
            Assert.Equal(["top-left \"two\" rgb(255, 0, 0)", "top-right \"right\"", "top-center element(peachpdf-header)"], boxes.Where(box => box.StartsWith("top", System.StringComparison.Ordinal)));
        }

        /// <summary>The same for what a page's margin boxes say.</summary>
        [Fact]
        public async Task TheImportantDeclarationsOfAMarginBoxHold()
        {
            const string css = "@page { @top-left { content: 'base' !important; color: red } @top-right { content: 'base' } } "
                + "@page :first { @top-left { content: 'first'; color: blue } @top-right { content: 'first' } }";

            Assert.Equal("top-left \"base\" rgb(0, 0, 255), top-right \"first\"", await MarginBoxesOf(css, 1));
            Assert.Equal("top-left \"base\" rgb(255, 0, 0), top-right \"base\"", await MarginBoxesOf(css, 2));
            Assert.Equal("top-left \"host\", top-right \"first\"", await MarginBoxesOf("@page :first { @top-left { content: 'first' !important } @top-right { content: 'first' } }", 1,
                "@page { @top-left { content: 'host' !important } @top-right { content: 'host' } }"));
        }

        private static async Task<string> MarginBoxesOf(string css, int page, string? host = null)
        {
            var container = await LaidOut(css, host);
            return string.Join(", ", container.MarginRulesOf(page, null)
                .Where(rule => rule.Style.Content.Length > 0 && rule.Selector!.Text.StartsWith("top", System.StringComparison.Ordinal))
                .Select(rule => $"{rule.Selector!.Text} {rule.Style.Content} {rule.Style.Color}".Trim()));
        }

        private static async Task<string> PagesOf(string css, string? host = null)
        {
            var container = await LaidOut(css, host);
            return string.Join(" | ", container.FragmentTree!.Fragmentainers.Take(2).Select(page => page.Geometry).Select(page =>
                FormattableString.Invariant($"{Name(page.SheetWidthPt)} {Millimetres(page.MarginLeftPt)} {Millimetres(page.MarginTopPt)}")));

            static string Name(double width) => Millimetres(width) switch
            {
                105 => "A6",
                148 => "A5",
                210 => "A4",
                var other => FormattableString.Invariant($"{other} mm"),
            };

            static double Millimetres(double points) => System.Math.Round(points * 25.4 / 72, 1);
        }

        private static async Task<HtmlContainerInt> LaidOut(string css, string? host)
        {
            var lines = string.Concat(Enumerable.Repeat("<p>line</p>", 200));
            var html = $"<!DOCTYPE html><html><head><style>body, p {{ margin: 0; font: 10pt/12pt serif }} {css}</style></head><body><div class='x'>{lines}</div></body></html>";
            var renderContext = new HtmlRenderContext();
            var document = await HtmlDocument.LoadAsync(html, renderContext, new HtmlDocumentOptions { UserStyleSheet = host });
            using var measure = PdfCanvas.CreateMeasuring(renderContext, document.ContentArea.Width, document.ContentArea.Height);
            await document.LayoutAsync(measure);
            return document.Container;
        }
    }
}

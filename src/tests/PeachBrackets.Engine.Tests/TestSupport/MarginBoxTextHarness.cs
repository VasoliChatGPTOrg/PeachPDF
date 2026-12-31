using PeachBrackets.Css;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachDrawing.Core;
using PeachDrawing.PDF;
using PeachPDF;
using PeachPDF.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.TestSupport
{
    /// <summary>The text of a page margin box without a page: what it is made of and what of it is drawn.</summary>
    internal static class MarginBoxTextHarness
    {
        /// <summary>The font of the text of a margin box with the declarations <paramref name="style"/> on a page with <paramref name="pageStyle"/>.</summary>
        internal static Font FontOf(StyleDeclaration style, StyleDeclaration? pageStyle, HtmlRenderContext renderContext) =>
            MarginBoxContents.TextBox("top-left", style, pageStyle, new HtmlContainerInt(renderContext), renderContext, "x", []).ActualFont;

        /// <summary>The strings drawn for <paramref name="text"/>, from left to right.</summary>
        internal static async Task<List<TestRecordingGraphics.DrawStringCall>> DrawnAsync(
            string text, StyleDeclaration style, StyleDeclaration? pageStyle, HtmlRenderContext? renderContext = null)
        {
            renderContext ??= new HtmlRenderContext { PixelsPerPoint = 1 };
            var container = new HtmlContainerInt(renderContext);
            await container.SetHtml("<!DOCTYPE html><p>x</p>", null);
            var box = MarginBoxContents.TextBox("top-left", style, pageStyle, container, renderContext, text, []);
            using var graphics = new TestRecordingGraphics();
            await MarginBoxContents.Place(graphics, box, new Rect(0, 0, 400, 40), "top");
            MarginBoxContents.Paint(graphics, box, 1);
            return [.. graphics.WordDrawStringCalls.OrderBy(call => call.PaintPoint.X)];
        }

        /// <summary>The words in the margins of the first page of a document, which <paramref name="page"/> gives the size of, each at the left end of its baseline, in points.</summary>
        internal static async Task<List<PaintPoint>> WordsInTheMarginsAsync(string html, MarginBoxPage page, Func<HtmlRenderContext, Task> configureRenderContext)
        {
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(html, new PdfGenerateConfig(), configureRenderContext);
            var margins = container.MarginRulesOf(1, null);

            using var graphics = PdfCanvas.CreateMeasuring((PdfRenderContext)container.RenderContext!, page.Sheet);
            var contents = await MarginBoxContents.For(graphics, container, container.RenderContext!, page, margins, container.PageStyleOf(1, null), [], static (_, _) => new((MarginBoxExtent?)null));
            await MarginBoxRenderer.Render(graphics, page, margins, contents, container.RenderContext!, container, []);

            return
            [
                .. margins.Select(margin => contents.TextOf(MarginBoxRenderer.NameOf(margin)!))
                    .OfType<CssBox>()
                    .SelectMany(LayoutHarness.Descendants)
                    .SelectMany(static box => box.Words)
                    .Where(static word => !string.IsNullOrWhiteSpace(word.Text))
                    .Select(static word => new PaintPoint(word.Left, word.Top + word.OwnerBox.ActualFont.TextBaselineOffset))
            ];
        }
    }
}

using PeachDrawing.Core;
using System.Threading.Tasks;

namespace PeachBrackets.Html.Dom
{
    /// <summary>
    /// Lays a detached <c>float: footnote</c> body out for real against a rect inside its landing page's
    /// footnote area - a thin, footnote-specific entry point over <see cref="RunningElementLayout.LayoutRunningElementFor"/>,
    /// which already implements exactly this shape of problem ("lay this box out again, off to the side,
    /// at a provisional position, within one document-layout generation") for css-gcpm-3's other
    /// out-of-flow mechanism, <c>position: running()</c>. Kept as its own type rather than a direct call
    /// at each footnote call site so footnote-specific behavior has one documented seam if it ever needs
    /// to diverge from the running-element path. The body is laid out whole here; one that does not fit its
    /// page is cut into parts afterwards (<see cref="FootnoteStack"/>).
    /// </summary>
    internal static class FootnoteBodyLayout
    {
        internal static ValueTask LayoutFootnoteBodyFor(Canvas g, CssBox body, Rect contentRect, HtmlContainerInt container) =>
            RunningElementLayout.LayoutRunningElementFor(g, body, contentRect, container);
    }
}

using PeachBrackets.Css;
using PeachBrackets.Html.Utils;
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

        /// <summary>
        /// Lays <paramref name="body"/> out as a block of the vertical flow whose block axis is <paramref name="axis"/>, with lines as long as the ones of the flow, at the
        /// start of the axis.
        /// </summary>
        internal static async ValueTask LayoutFootnoteBodyBesideTheText(
            Canvas g, CssBox body, VerticalColumnFlow.BlockAxis axis, double available, double lineTop, double lineLength, HtmlContainerInt container)
        {
            var (left, _) = axis.Physical(0, available);

            if (body.WritingMode.Value.IsVertical())
            {
                CssBox.StateInlineExtentOf(body, lineLength, lineLength, lineLength);
                await RunningElementLayout.LayoutRunningElementFor(
                    g, body, new Rect(left, lineTop, available, lineLength), container, axis.BlockStartIsRight ? WritingMode.VerticalRl : WritingMode.VerticalLr);
            }
            else
            {
                // A note in horizontal lines beside vertical text: a block of its own, which is not cut.
                await RunningElementLayout.LayoutRunningElementFor(g, body, new Rect(left, lineTop, available / 2, lineLength), container);
            }

            var (start, _) = axis.Logical(body.Location.X, body.ActualRight);
            if (start != 0) body.OffsetLeft(axis.Displacement(start));
        }
    }
}

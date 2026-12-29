using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using System.Numerics;

namespace PeachBrackets.Html.Paint
{
    /// <content>
    /// Letters that are taller than their line, on the first and the last line of a page.
    /// </content>
    internal sealed partial class FragmentPainter
    {
        /// <summary>The page clip in effect, with the canvas and the transform it was pushed under; null outside a page.</summary>
        private (Canvas Canvas, Matrix3x2 Transform, Rect Clip)? _pageClip;

        /// <summary>How far a line may reach over the edge of its page by rounding alone and still be on it.</summary>
        private const double PageEdgeTolerance = 0.5;

        /// <summary>How far the box of a word may reach over the edge by the rounding of its font's heights, with no part of a letter there.</summary>
        private const double WordHeightRounding = 0.05;

        /// <summary>
        /// Whether <paramref name="fragment"/> is a word of a line that lies on the page being painted, while its letters reach over the
        /// top or the bottom edge of the page's content: a letter with a mark above it, on a <c>line-height</c> smaller than its font.
        /// </summary>
        /// <remarks>
        /// The page's clip is there for boxes that go on from one page to the next, each page showing its own part. A line is on one page
        /// (css-break-3 §4.1), so the part of a letter the clip took was on none. Only for a word nothing but the page clips: a clip of the
        /// document's own is the author's, and it is not taken off the canvas here. A line that crosses the edge itself, in content too tall for any page,
        /// is sliced, and the other page shows the rest.
        /// </remarks>
        /// <param name="g">The canvas.</param>
        /// <param name="box">The box the word is in.</param>
        /// <param name="fragment">The word.</param>
        /// <param name="edgesAreOpen">Whether <see cref="OpenThePageEdges"/> is in effect, for the word before this one.</param>
        private bool ReachesOverThePageEdge(Canvas g, CssBox box, TextFragment fragment, bool edgesAreOpen)
        {
            if (_pageClip is not { } page || !ReferenceEquals(page.Canvas, g)) return false;

            var rect = fragment.Rect;
            if (rect.Top >= page.Clip.Top - WordHeightRounding && rect.Bottom <= page.Clip.Bottom + WordHeightRounding) return false;
            if (rect.Bottom <= page.Clip.Top || rect.Top >= page.Clip.Bottom) return false;

            var word = fragment.Word;
            if (word.Line is not { FlowTop: { } flowTop, BaselineExtent: { } extent } || box.WritingMode.Value.IsVertical()) return false;

            var lineTop = rect.Top + (flowTop - word.Top);
            var onPageFrom = lineTop + (word.Line.TopForItsPage(flowTop, word.Bottom) - flowTop);
            if (onPageFrom < page.Clip.Top - PageEdgeTolerance || lineTop + extent.Height > page.Clip.Bottom + PageEdgeTolerance) return false;

            return g.GetClip() == (edgesAreOpen ? WithOpenEdges(page.Clip) : page.Clip) && g.CurrentTransform == page.Transform && IsDrawnStraightOnThePage(box);
        }

        /// <summary>Whether nothing around <paramref name="box"/> clips it by a shape or draws it as a group: state of the canvas that its clip rectangle does not tell of.</summary>
        private static bool IsDrawnStraightOnThePage(CssBox box)
        {
            for (var up = box; up is not null; up = up.ParentBox)
            {
                if (up.ClipPath != Keywords.None || (up.Overflow.Value != Overflow.Visible && up.IsRounded) || !up.IsOpaque || up.ActualMixBlendMode != BlendMode.Normal || up.ActualFilterFunctions.Count > 0 || HasMask(up))
                    return false;
            }

            return true;
        }

        /// <summary>Lets what is drawn next reach over the top and the bottom of the page's content, up to the edges of the sheet, until <see cref="ClipAtThePageEdges"/>.</summary>
        private void OpenThePageEdges(Canvas g)
        {
            g.PopClip();
            g.PushClip(WithOpenEdges(_pageClip!.Value.Clip));
        }

        /// <summary>The page's clip without its top and its bottom edge.</summary>
        private static Rect WithOpenEdges(Rect clip) => Rect.FromLTRB(clip.Left, clip.Top - clip.Height, clip.Right, clip.Bottom + clip.Height);

        /// <summary>Undoes <see cref="OpenThePageEdges"/>.</summary>
        private void ClipAtThePageEdges(Canvas g)
        {
            g.PopClip();
            g.PushClip(_pageClip!.Value.Clip);
        }
    }
}

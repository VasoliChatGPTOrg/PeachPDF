using System;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Utils;
using PeachDrawing;
using PeachDrawing.Core;

namespace PeachBrackets.Html.Paint
{
    internal sealed partial class FragmentPainter
    {
        /// <summary>The rectangle of the <c>legend</c> set into the top border of a <c>fieldset</c>, if this fragment has that border.</summary>
        private static Rect? LegendInBorder(BoxFragment fragment) =>
            fragment is { IsFirstFragment: true, Box.Boxes: [{ IsLegendInBorder: true }, ..], Children: [{ Box.IsLegendInBorder: true, Children: [var legend, ..] }, ..] } ? legend.Rect : null;

        /// <summary>A legend higher than the border goes over it on both sides alike: the border, the background and the shadow begin that much lower (HTML Standard section 15.3.13).</summary>
        private static BoxDecorationGeometry BelowMiddleOf(Rect legend, CssBox fieldset, BoxDecorationGeometry geometry)
        {
            var over = (legend.Height - fieldset.ActualBorderTopWidth) / 2;
            return over <= 0 ? geometry : geometry with { DecorationRect = Lowered(geometry.DecorationRect), ClipRect = Lowered(geometry.ClipRect) };

            Rect Lowered(Rect rect) => new(rect.X, rect.Y + over, rect.Width, Math.Max(0, rect.Height - over));
        }

        /// <summary>Clips to everything outside <paramref name="gap"/>.</summary>
        private static void PushClipAround(Canvas g, Rect gap)
        {
            const double reach = 100000;
            using var path = RenderUtils.GetRoundRect(g, new Rect(gap.X - reach, gap.Y - reach, gap.Width + 2 * reach, gap.Height + 2 * reach), 0, 0, 0, 0, 0, 0, 0, 0);
            using (var hole = RenderUtils.GetRoundRect(g, gap, 0, 0, 0, 0, 0, 0, 0, 0))
                path.AddPath(hole);
            path.FillMode = FillMode.EvenOdd;
            g.PushClip(path);
        }
    }
}

using PeachBrackets.Css;
using PeachDrawing.Core;
using PeachDrawing.Text.Unicode;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Handlers;
using PeachBrackets.Html.Utils;

namespace PeachBrackets.Html.Paint.Content
{
    /// <summary>
    /// Paints a synthesized <c>::marker</c> pseudo-element: a marker image, one of the procedural
    /// <c>disc</c>/<c>circle</c>/<c>square</c> shapes drawn as vector geometry, or the formatted
    /// counter text.
    /// </summary>
    internal sealed class MarkerFragmentPainter : IFragmentContentPainter
    {
        public void Paint(FragmentPainter painter, Canvas g, BoxFragment fragment)
        {
            var box = (CssBoxMarker)fragment.Box;

            if (box.ContentImage is not null)
            {
                var rect = fragment.PrimaryRect;
                if (rect is { Width: > 0, Height: > 0 })
                {
                    PaintMarkerImage(g, box, rect);
                }

                return;
            }

            if (box.Words.Count == 0) return; // content: none, or list-style-type: none with no image

            // A marker whose own word fell outside this page's band has nothing to draw here.
            if (!fragment.TryGetWordRect(box.Words[0], out var wordRect)) return;

            if (box.MarkerShape is not null)
            {
                PaintShape(g, box, wordRect);
            }
            else
            {
                PaintText(g, box, wordRect);
            }
        }

        /// <summary>
        /// Draws the text of a marker. It is laid out as one word, on no line of its item, so its characters are put in the order they are displayed in here
        /// (UAX #9, the marker being a paragraph of its own): the period of an item that runs right to left is on the left of its number.
        /// </summary>
        private static void PaintText(Canvas g, CssBoxMarker box, Rect rect)
        {
            var text = box.Text ?? string.Empty;
            var isRtl = box.Direction.Value == DirectionMode.Rtl;

            if (!isRtl && !CssRectWord.HasRightToLeftLetter(text))
            {
                g.DrawString(text, box.ActualFont, box.ActualColor, new PaintPoint(rect.X, rect.Y), new Size(rect.Width, rect.Height),
                    letterSpacing: 0, fontPalette: null, box.ActualTextShapingFeatures);
                return;
            }

            var levels = Bidi.Analyze(text, isRtl ? BaseDirection.Rtl : BaseDirection.Ltr).Levels;
            var x = rect.X;

            foreach (var run in Bidi.ReorderLine(levels, 0, text.Length))
            {
                var logical = text.Substring(run.Start, run.Length);

                // The rules of a font name the letters of a right-to-left script in reading order: only their glyphs are turned round.
                var turnsGlyphs = run.IsRtl && CssRectWord.HasRightToLeftLetter(logical);
                var shown = run.IsRtl && !turnsGlyphs ? Bidi.Mirror(logical, run.Level) : logical;
                var features = turnsGlyphs ? box.ActualTextShapingFeatures with { ReverseForDisplay = true } : box.ActualTextShapingFeatures;
                var width = g.MeasureString(shown, box.ActualFont, features).Width;

                g.DrawString(shown, box.ActualFont, box.ActualColor, new PaintPoint(x, rect.Y), new Size(width, rect.Height),
                    letterSpacing: 0, fontPalette: null, features, shown == logical ? null : logical);
                x += width;
            }
        }

        private static void PaintMarkerImage(Canvas g, CssBoxMarker box, Rect rect)
        {
            CssImagePainter.Paint(g, box.ContentImage!, layerIndex: 0,
                originRect: rect, clipRect: rect, roundedClipPath: null,
                // The default (borrowed) list-style-image marker centers the image within its font-
                // height box, matching today's list-style-image rendering; an author content:url(...)
                // override (owned) matches ::before/::after's own top-left content-image alignment.
                positionList: box.OwnsContentImage ? "0% 0%" : "center",
                sizeList: Keywords.Auto, repeatList: "no-repeat",
                attachmentList: Keywords.Scroll, viewportRect: rect, box: box,
                drawBrush: brush =>
                {
                    g.DrawRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height);
                    brush.Dispose();
                });
        }

        // A triangle pointing the way the text runs when closed and down when open, filling a little less than the marker's box (the path takes points).
        private static void PaintDisclosureTriangle(Canvas g, CssBoxMarker box, Rect rect)
        {
            var ppp = g.PixelsPerPoint;
            var left = rect.Left / ppp;
            var top = rect.Top / ppp;
            var height = rect.Height / ppp;
            var width = height; // the box is wider than the triangle: the space after it is part of the marker

            using var path = g.GetGraphicsPath();
            if (box.MarkerShape == Keywords.DisclosureClosed && box.Direction.Value == DirectionMode.Rtl)
            {
                // The space after the triangle is on its left here.
                var right = rect.Right / ppp;
                path.Start(right - (width * 0.1), top);
                path.LineTo(right - width, top + (height / 2));
                path.LineTo(right - (width * 0.1), top + height);
            }
            else if (box.MarkerShape == Keywords.DisclosureClosed)
            {
                path.Start(left + (width * 0.1), top);
                path.LineTo(left + width, top + (height / 2));
                path.LineTo(left + (width * 0.1), top + height);
            }
            else
            {
                if (box.Direction.Value == DirectionMode.Rtl) left = (rect.Right / ppp) - width;
                path.Start(left, top + (height * 0.1));
                path.LineTo(left + width, top + (height * 0.1));
                path.LineTo(left + (width / 2), top + height);
            }

            path.CloseFigure();
            using var brush = g.GetSolidBrush(box.ActualColor);
            g.DrawPath(brush, path);
        }

        private static void PaintShape(Canvas g, CssBoxMarker box, Rect rect)
        {
            // A marker shape is a box like any other: with the pixel snapping on, its edges land on whole pixels.
            if (box.HtmlContainer is { SnapBoxDecorationsToCssPixels: true })
                rect = DecorationPixelSnapping.Snap(g, rect);

            if (box.MarkerShape == Keywords.Square)
            {
                using var squareBrush = g.GetSolidBrush(box.ActualColor);
                g.DrawRectangle(squareBrush, rect.X, rect.Y, rect.Width, rect.Height);
                return;
            }

            if (box.MarkerShape is Keywords.DisclosureOpen or Keywords.DisclosureClosed)
            {
                PaintDisclosureTriangle(g, box, rect);
                return;
            }

            var rx = rect.Width / 2;
            var ry = rect.Height / 2;
            using var path = RenderUtils.GetRoundRect(g, rect, rx, ry, rx, ry, rx, ry, rx, ry);

            if (box.MarkerShape == Keywords.Disc)
            {
                using var brush = g.GetSolidBrush(box.ActualColor);
                g.DrawPath(brush, path);
            }
            else // circle: hollow ring
            {
                var pen = g.GetPen(box.ActualColor);
                g.DrawPath(pen, path);
            }
        }
    }
}

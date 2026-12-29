using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Parse;
using PeachBrackets.Html.TextGeometry;
using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Paint
{
    /// <summary>
    /// The selection half of the painter: a selected word's highlight and its text in the selected colour. Reads only what layout already
    /// placed - the word's rectangle and the character edges <see cref="SelectionModel"/> recorded - so selecting never changes a measurement.
    /// </summary>
    internal sealed partial class FragmentPainter
    {
        /// <summary>One highlight over a word: the part it covers, what it fills, and the parts of its style the painter reads.</summary>
        /// <param name="Part">what it covers of the word</param>
        /// <param name="Background">the fill behind the text</param>
        /// <param name="Foreground">the text colour it sets, or null when the rules left the element's own</param>
        /// <param name="Style">its resolved style, whose parent is the element the text is in</param>
        private readonly record struct HighlightPaint(SelectionModel.Part Part, PaintColor? Background, PaintColor? Foreground, CssBox? Style)
        {
            /// <summary>Whether its <c>text-shadow</c> or text stroke differs from the element's own, so the word is drawn with it over this part.</summary>
            public bool ChangesEffects => Style is { ParentBox: { } own } style
                && (!string.Equals(style.TextShadow, own.TextShadow, StringComparison.Ordinal)
                    || style.ActualTextStrokeWidth != own.ActualTextStrokeWidth
                    || !style.ActualTextStrokeColor.Equals(own.ActualTextStrokeColor));

            /// <summary>Whether it declares a <c>text-decoration</c> the element does not already have.</summary>
            public bool AddsDecoration => Style is { ParentBox: { } own } style
                && !string.IsNullOrEmpty(style.TextDecorationLine) && style.TextDecorationLine != Keywords.None
                && !string.Equals(style.TextDecorationLine, own.TextDecorationLine, StringComparison.Ordinal);
        }

        /// <summary>
        /// The highlights a word is in, lowest priority first (the selection last), or null when there are none and the word is drawn as usual.
        /// </summary>
        private List<HighlightPaint>? HighlightLayersOf(CssRect word)
        {
            List<HighlightPaint>? layers = null;

            foreach (var layer in container.HighlightLayers)
            {
                if (!layer.Model.TryGet(word, out var part)) continue;

                var style = DomParser.ResolveHighlightStyle(container, word.OwnerBox, layer.PseudoName);
                if (style is null) continue;

                (layers ??= []).Add(new HighlightPaint(part, style.ActualBackgroundColor,
                    VisibleForeground(word, style.ActualBackgroundColor, ForegroundOf(style)), style));
            }

            if (container.SelectionModel is { } selection && selection.TryGet(word, out var selected))
            {
                var style = DomParser.ResolveSelectionStyle(container, word.OwnerBox);
                (layers ??= []).Add(style is null
                    ? new HighlightPaint(selected, container.SelectionBackground,
                        VisibleForeground(word, container.SelectionBackground, container.SelectionForeground), null)
                    : new HighlightPaint(selected, style.ActualBackgroundColor,
                        VisibleForeground(word, style.ActualBackgroundColor, ForegroundOf(style)), style));
            }

            return layers;
        }

        /// <summary>
        /// Keeps selected text readable when the element's own colour is fully transparent - the <c>background-clip: text; color: transparent</c>
        /// gradient-text idiom - and the highlight sets no colour of its own. The highlight's fill covers the clipped background the glyphs
        /// normally show through, so transparent glyphs over it would vanish; black or white, whichever contrasts with the fill, is used instead.
        /// </summary>
        private static PaintColor? VisibleForeground(CssRect word, PaintColor? background, PaintColor? foreground)
        {
            if (foreground is not null || background is not { A: > 0 } fill) return foreground;
            if ((word.FirstLineStyle ?? word.OwnerBox).ActualTextFillColor.A != 0) return null;

            var luminance = (0.299 * fill.R) + (0.587 * fill.G) + (0.114 * fill.B);
            return luminance > 140 ? PaintColor.FromArgb(255, 0, 0, 0) : PaintColor.FromArgb(255, 255, 255, 255);
        }

        // A colour the rules did not change is the text's own: the style was seeded from the element, so only a different one is an override.
        private static PaintColor? ForegroundOf(CssBox style)
        {
            var own = style.ParentBox?.ActualColor;
            return own is { } ownColor && ownColor.Equals(style.ActualColor) ? null : style.ActualColor;
        }

        /// <summary>
        /// The top and height a highlight fills for a word (in a vertical line, the left edge and the width): its whole line box, as browsers fill a selection, not only the word's own
        /// rectangle. Falls back to the word's rectangle for a word on no line.
        /// </summary>
        private static (double Start, double Size) FillBand(CssRect word, Rect rect, bool vertical)
        {
            if (word.Line is not { } line) return vertical ? (rect.X, rect.Width) : (rect.Y, rect.Height);

            if (vertical)
            {
                var (left, right) = line.VerticalLineEdges(LogicalPropertyResolver.BlockStart(line.OwnerBox.WritingMode.Value) == PhysicalSide.Right);
                return (rect.X + (left - word.Left), right - left);
            }

            var height = line.LineBottom - line.LineTop;
            return height > 0 ? (rect.Y + (line.LineTop - word.Top), height) : (rect.Y, rect.Height);
        }

        // Two rectangles that meet at a fractional device x leave a hairline seam (each edge is anti-aliased on its own), so the space before
        // a word and the word's characters are filled as one rectangle when they touch.
        private const double JoinTolerance = 0.01;

        private static bool JoinsGap(SelectionModel.Part part) =>
            part.HasCharacters && part.GapSelected && Math.Abs(part.GapHi - part.Lo) < JoinTolerance;

        /// <summary>
        /// The left and right edge (top and bottom, in a vertical line) of the fill over a word's characters (merged with the space before it when they touch). A fill that reaches the
        /// word's end runs a little past it when opaque, into the space or word that follows, whose own fill and text are drawn after this one,
        /// so a selection across words has no seam where two fills would meet.
        /// </summary>
        private static (double Start, double End) HighlightSpanOf(SelectionModel.Part part, double wordStart, double wordEnd, double ppp, bool opaque)
        {
            if (!part.HasCharacters) return (0, 0);

            var left = wordStart + ((JoinsGap(part) ? part.GapLo : part.Lo) * ppp);
            var right = wordStart + (part.Hi * ppp);
            if (opaque && right >= wordEnd - (JoinTolerance * ppp))
                right += SeamOverlap;

            return (left, right);
        }

        private const double SeamOverlap = 0.5;

        /// <summary>
        /// Paints a word that is in one or more highlights: each highlight's background behind the text (and behind the space before the word, when
        /// that is covered too), lowest priority first, then the word, then any text decoration a highlight adds. Where a highlight changes the text
        /// colour, shadow or stroke the word is drawn once per stretch of one look, clipped to it, the highest-priority highlight covering a stretch
        /// winning - a PDF written this way holds that word's text more than once.
        /// </summary>
        private void PaintHighlightedWord(Canvas g, CssBox box, CssRect word, Rect rect, string text, string? logicalText, SeparatorAnchor? separatorEdge,
            List<HighlightPaint> layers)
        {
            var ppp = container.RenderContext.LayoutUnitsPerPoint;

            // Everything a highlight covers is a stretch along the word's line, which runs down the page in a vertical writing mode.
            var vertical = box.WritingMode.Value.IsVertical();
            var wordStart = vertical ? rect.Y : rect.X;
            var wordEnd = vertical ? rect.Bottom : rect.Right;
            Rect Along(double from, double to, double crossStart, double crossSize) =>
                vertical ? new Rect(crossStart, from, crossSize, to - from) : new Rect(from, crossStart, to - from, crossSize);

            if (!_textOnly)
            {
                var (bandStart, bandSize) = FillBand(word, rect, vertical);

                void Fill(Brush brush, double from, double to)
                {
                    var filled = Along(from, to, bandStart, bandSize);
                    g.DrawRectangle(brush, filled.X, filled.Y, filled.Width, filled.Height);
                }

                foreach (var layer in layers)
                {
                    if (layer.Background is not { A: > 0 } fill) continue;

                    using var brush = g.GetSolidBrush(fill);
                    var (start, end) = HighlightSpanOf(layer.Part, wordStart, wordEnd, ppp, fill.A == 255);
                    if (end > start)
                        Fill(brush, start, end);

                    // The separator space before the word is a different span unless it joins the characters (merged above).
                    if (layer.Part.GapSelected && !JoinsGap(layer.Part))
                        Fill(brush, wordStart + (layer.Part.GapLo * ppp), wordStart + (layer.Part.GapHi * ppp));
                }
            }

            var size = new Size(word.Width, word.Height);
            var changing = layers.Where(l => l.Part.HasCharacters && (l.Foreground is not null || l.ChangesEffects)).ToList();
            if (changing.Count == 0)
            {
                DrawWordGlyphs(g, box, word, rect, text, size, logicalText: logicalText,
                    precededBySeparator: word.PrecededByWordSeparator, separatorEdge: separatorEdge);
            }
            else
            {
                // The stretches the word divides into at every edge of a highlight that changes how it is drawn. The clips reach well past the word's
                // rectangle on every side no highlight ends at, so glyph overhang is not cut.
                var thickness = vertical ? rect.Width : rect.Height;
                var reach = thickness * 2;
                var edges = new SortedSet<double> { wordStart, wordEnd };
                foreach (var layer in changing)
                {
                    edges.Add(Math.Clamp(wordStart + (layer.Part.Lo * ppp), wordStart, wordEnd));
                    edges.Add(Math.Clamp(wordStart + (layer.Part.Hi * ppp), wordStart, wordEnd));
                }

                var points = edges.ToList();
                for (var i = 0; i + 1 < points.Count; i++)
                {
                    var left = points[i];
                    var right = points[i + 1];
                    if (right <= left) continue;

                    var middle = (left + right) / 2;
                    PaintColor? color = null;
                    CssBox? effects = null;
                    foreach (var layer in changing)
                    {
                        if (middle < wordStart + (layer.Part.Lo * ppp) || middle >= wordStart + (layer.Part.Hi * ppp)) continue;

                        if (layer.Foreground is not null) color = layer.Foreground;
                        if (layer.ChangesEffects) effects = layer.Style;
                    }

                    var clipLeft = i == 0 ? left - reach : left;
                    var clipRight = i + 2 == points.Count ? right + reach : right;
                    DrawClipped(g, box, word, rect, text, size, logicalText, separatorEdge, color,
                        Along(clipLeft, clipRight, (vertical ? rect.X : rect.Y) - reach, thickness + (reach * 2)), effects);
                }
            }

            if (_textOnly) return;

            // A decoration the highlight adds runs under the part it covers, in the highlight's own line style and colour.
            foreach (var layer in layers)
            {
                if (!layer.AddsDecoration || !layer.Part.HasCharacters) continue;

                var span = Along(wordStart + (layer.Part.Lo * ppp), wordStart + (layer.Part.Hi * ppp), vertical ? rect.X : rect.Y, vertical ? rect.Width : rect.Height);
                PaintDecoration(g, box, span, hasLeftEdge: false, hasRightEdge: false, firstLineStyle: layer.Style, ownDecorationArea: false);
            }
        }

        private static void DrawClipped(Canvas g, CssBox box, CssRect word, Rect rect, string text, Size size, string? logicalText, SeparatorAnchor? separatorEdge, PaintColor? color, Rect clip, CssBox? effects = null)
        {
            if (clip.Width <= 0)
                return;

            g.PushClip(clip);
            try
            {
                DrawWordGlyphs(g, box, word, rect, text, size, logicalText: logicalText,
                    precededBySeparator: word.PrecededByWordSeparator, separatorEdge: separatorEdge, colorOverride: color, effectsStyle: effects);
            }
            finally
            {
                g.PopClip();
            }
        }
    }
}

using PeachBrackets.Css;
using PeachBrackets.Html.Annotations;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Paint;
using PeachBrackets.Html.Utils;
using PeachBrackets.Text;
using PeachDrawing.Core;
using PeachDrawing.Text.Shaping;
using PeachDrawing.Text.Unicode;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeachBrackets.Html.TextGeometry
{
    /// <summary>
    /// Works out where the laid-out text of a document is, from its fragment tree: one <see cref="TextRun"/> per line of a block, positioned on
    /// its page in points, with the position of every character along the line. It reads the same words, rectangles and fonts the painter draws from and
    /// draws nothing, so what it reports is where the text lands and costs nothing unless it is asked for.
    /// </summary>
    internal static class TextRunCollector
    {
        /// <summary>
        /// Collects the text runs of a document that has been laid out, in reading order: page by page, in document order within a page,
        /// followed by the page's footnotes.
        /// </summary>
        /// <param name="container">the laid-out document</param>
        /// <param name="fragmentainers">the pages, in order</param>
        public static IReadOnlyList<TextRun> Collect(HtmlContainerInt container, IReadOnlyList<FragmentainerFragment> fragmentainers)
        {
            var ppp = container.RenderContext.LayoutUnitsPerPoint;
            var runs = new List<TextRun>();
            var blockIds = new Dictionary<CssBox, int>(ReferenceEqualityComparer.Instance);
            var linkCache = new Dictionary<CssBox, string?>(ReferenceEqualityComparer.Instance);
            var lineIds = 0;

            for (var pageIndex = 0; pageIndex < fragmentainers.Count; pageIndex++)
            {
                var geometry = fragmentainers[pageIndex].Geometry;
                var frame = new Frame(geometry.ContentLeftPt, geometry.ContentTopPt, container.MarginLeft, container.MarginTop, ppp);

                var groups = new List<LineGroup>();
                var groupOf = new Dictionary<object, LineGroup>(ReferenceEqualityComparer.Instance);
                Walk(container, fragmentainers[pageIndex].Root, groups, groupOf);

                // The footnote bodies are laid out in the same fragmentainer-local space as the page's content and painted in
                // its transform (PagePainter), so their lines are read the same way, after the content they are notes to.
                foreach (var footnoteArea in fragmentainers[pageIndex].FootnoteAreas ?? [])
                {
                    foreach (var body in footnoteArea.Bodies)
                        Walk(container, body, groups, groupOf);
                }

                foreach (var group in groups)
                    BuildRuns(container, group, pageIndex, frame, blockIds, linkCache, ref lineIds, runs);
            }

            return runs;
        }

        internal readonly record struct Frame(double ContentLeftPt, double ContentTopPt, double MarginLeft, double MarginTop, double Ppp)
        {
            public double X(double x) => ContentLeftPt + (x - MarginLeft) / Ppp;

            public double Y(double y) => ContentTopPt + (y - MarginTop) / Ppp;
        }

        private sealed class LineGroup(CssLineBox? line)
        {
            public CssLineBox? Line { get; } = line;

            public Dictionary<CssRect, (Rect Rect, CssBox Box)> Entries { get; } = [with(ReferenceEqualityComparer.Instance)];

            public List<CssRect> Order { get; } = [];
        }

        private static void Walk(HtmlContainerInt container, BoxFragment fragment, List<LineGroup> groups, Dictionary<object, LineGroup> groupOf)
        {
            // Where the viewport has put a fixed or sticky box, which is where its text is drawn and has to be hit.
            var (dx, dy) = container.View.DisplacementOf(fragment.Box);

            foreach (var textFragment in fragment.Words)
            {
                var word = textFragment.Word;
                if (!IsText(word, fragment.Box))
                    continue;

                object key = (object?)word.Line ?? word;
                if (!groupOf.TryGetValue(key, out var group))
                {
                    group = new LineGroup(word.Line);
                    groupOf[key] = group;
                    groups.Add(group);
                }

                var rect = textFragment.Rect;
                if (dx != 0 || dy != 0)
                    rect = new Rect(rect.X + dx, rect.Y + dy, rect.Width, rect.Height);

                if (group.Entries.TryAdd(word, (rect, fragment.Box)))
                    group.Order.Add(word);
            }

            foreach (var child in fragment.Children)
                Walk(container, child, groups, groupOf);
        }

        /// <summary>Whether <paramref name="word"/> is text a reader of the page sees: not a break, an image, a leader, or text that is not drawn.</summary>
        private static bool IsText(CssRect word, CssBox box)
        {
            if (word.IsLineBreak || word.IsImage || word is CssRectLeader)
                return false;

            if (string.IsNullOrEmpty(word.FirstLineText ?? word.Text))
                return false;

            return word.OwnerBox.Visibility.Value == Visibility.Visible;
        }

        /// <param name="Text">the characters of the word</param>
        /// <param name="Starts">where along the line each character begins: x, or y in a vertical line</param>
        /// <param name="End">where the last one ends</param>
        /// <param name="Boundaries">the characters a caret can stand before</param>
        /// <param name="Bounds">the word on its page</param>
        /// <param name="LineStart">the word's edge the places of its characters are measured from: left, or top in a vertical line</param>
        /// <param name="Baseline">the baseline of the line: y, or x in a vertical line</param>
        /// <param name="Ascent">how far the font reaches over the baseline</param>
        /// <param name="Descent">how far it reaches under it</param>
        /// <param name="Rtl">whether the word runs from right to left</param>
        /// <param name="Word">the word as the layout holds it</param>
        private readonly record struct WordGeometry(
            string Text, double[] Starts, double End, int[] Boundaries, Rect Bounds, double LineStart, double Baseline, double Ascent, double Descent, bool Rtl, CssRect Word);

        private sealed class RunBuilder(bool vertical)
        {
            public readonly StringBuilder Text = new();
            public readonly List<double> Offsets = [];
            public readonly List<int> Boundaries = [];
            public readonly List<TextWordSlice> Slices = [];
            private double _gapStart, _gapEnd;
            public double End;
            public double Left = double.MaxValue, Top = double.MaxValue, Right = double.MinValue, Bottom = double.MinValue;
            public double Baseline, Ascent, Descent;
            public bool Rtl, Any;
            public string? Link;
            public CssBox? Block;

            public bool EndsWithWhitespace => Text.Length > 0 && char.IsWhiteSpace(Text[Text.Length - 1]);

            public void Add(WordGeometry word)
            {
                var start = Text.Length;
                Text.Append(word.Text);

                var edges = new double[word.Starts.Length + 1];
                for (var i = 0; i < word.Starts.Length; i++)
                    edges[i] = word.Starts[i] - word.LineStart;
                edges[^1] = word.End - word.LineStart;

                // A separator space was just appended: it ends where this word's text begins.
                var hasGap = _gapEnd > _gapStart;
                Slices.Add(new TextWordSlice(word.Word, start, word.Text.Length, edges,
                    hasGap ? _gapStart - word.LineStart : 0, hasGap ? _gapEnd - word.LineStart : 0));
                _gapStart = _gapEnd = 0;
                Offsets.AddRange(word.Starts);
                foreach (var boundary in word.Boundaries)
                {
                    if (boundary < word.Text.Length)
                        Boundaries.Add(start + boundary);
                }

                End = word.End;
                Left = Math.Min(Left, word.Bounds.Left);
                Top = Math.Min(Top, word.Bounds.Top);
                Right = Math.Max(Right, word.Bounds.Right);
                Bottom = Math.Max(Bottom, word.Bounds.Bottom);
                if (!Any)
                {
                    Baseline = word.Baseline;
                    Any = true;
                }

                Ascent = Math.Max(Ascent, word.Ascent);
                Descent = Math.Max(Descent, word.Descent);
            }

            /// <summary>Appends the space that separates two words; it spans the gap between the end of the text so far and <paramref name="nextStart"/>.</summary>
            public void AddSeparator(double nextStart)
            {
                Boundaries.Add(Text.Length);
                Offsets.Add(End);
                Text.Append(' ');

                // The run covers the gap the space stands for.
                _gapStart = Math.Min(End, nextStart);
                _gapEnd = Math.Max(End, nextStart);
                if (vertical)
                {
                    Top = Math.Min(Top, _gapStart);
                    Bottom = Math.Max(Bottom, _gapEnd);
                }
                else
                {
                    Left = Math.Min(Left, _gapStart);
                    Right = Math.Max(Right, _gapEnd);
                }

                End = nextStart;
            }
        }

        private static void BuildRuns(
            HtmlContainerInt container, LineGroup group, int pageIndex, Frame frame,
            Dictionary<CssBox, int> blockIds, Dictionary<CssBox, string?> linkCache, ref int lineIds, List<TextRun> runs)
        {
            // Logical order is the line's own; a word without a line is on its own.
            IEnumerable<CssRect> ordered = group.Line is { } line ? OrderedWords(line, group) : group.Order;

            var lineId = lineIds++;
            var followsForcedBreak = group.Line?.FollowsForcedBreak ?? false;
            var lineOwner = group.Line?.OwnerBox ?? group.Entries[group.Order[0]].Box.ContainingBlock;
            var lineRtl = lineOwner.Direction.Value == DirectionMode.Rtl;
            var vertical = group.Entries[group.Order[0]].Box.WritingMode.Value.IsVertical();
            var nextLineIsLeft = vertical && LogicalPropertyResolver.BlockStart(lineOwner.WritingMode.Value) == PhysicalSide.Right;
            var current = new RunBuilder(vertical) { Rtl = lineRtl };
            var firstOfLine = true;

            void Flush()
            {
                if (!current.Any)
                    return;

                var block = current.Block!;
                if (!blockIds.TryGetValue(block, out var blockId))
                {
                    blockId = blockIds.Count;
                    blockIds[block] = blockId;
                }

                current.Boundaries.Add(current.Text.Length);
                current.Offsets.Add(current.End);

                var bounds = new Rect(current.Left, current.Top, current.Right - current.Left, current.Bottom - current.Top);

                // The words of a vertical line lie with their middles on one line as a rule, but a word in another font can lie beside it.
                var ascent = vertical ? bounds.Right - current.Baseline : current.Ascent;
                var descent = vertical ? current.Baseline - bounds.Left : current.Descent;
                runs.Add(new TextRun(
                    pageIndex, current.Text.ToString(), bounds, current.Baseline, ascent, descent,
                    [.. current.Offsets], [.. current.Boundaries], current.Rtl, blockId,
                    ElementIdOf(block), current.Link,
                    lineId, followsForcedBreak && firstOfLine, [.. current.Slices])
                {
                    Owner = block,
                    IsVertical = vertical,
                    NextLineIsLeft = nextLineIsLeft,
                });
                firstOfLine = false;
                current = new RunBuilder(vertical) { Rtl = lineRtl };
            }

            foreach (var word in ordered)
            {
                var (rect, box) = group.Entries[word];
                var geometry = Measure(word, box, rect, frame);
                var link = LinkOf(container, word.OwnerBox, linkCache);
                var wantsSeparator = word.PrecededByWordSeparator && current.Any;

                if (current.Any && !string.Equals(link, current.Link, StringComparison.Ordinal))
                {
                    // The space between a link and what follows it ends the run it follows.
                    if (word.PrecededByWordSeparator && !current.EndsWithWhitespace && !char.IsWhiteSpace(geometry.Text[0]))
                        current.AddSeparator(geometry.Starts[0]);

                    Flush();
                    wantsSeparator = false;
                }

                if (!current.Any)
                {
                    current.Link = link;
                    current.Block = word.OwnerBox.ContainingBlock;
                }

                if (wantsSeparator && !current.EndsWithWhitespace && !char.IsWhiteSpace(geometry.Text[0]))
                    current.AddSeparator(geometry.Starts[0]);

                current.Add(geometry);
            }

            Flush();
        }

        private static IEnumerable<CssRect> OrderedWords(CssLineBox line, LineGroup group)
        {
            foreach (var word in line.Words)
            {
                if (group.Entries.ContainsKey(word))
                    yield return word;
            }
        }

        /// <summary>
        /// The <c>id</c> of the element <paramref name="block"/> is. A block no element generates - the anonymous block around the text of
        /// a paragraph that also holds a block-level box, such as a block footnote - reports the id of the nearest enclosing element that
        /// has one. Null when there is none.
        /// </summary>
        private static string? ElementIdOf(CssBox block)
        {
            if (block.HtmlTag is { } tag)
                return tag.TryGetAttribute("id") is { Length: > 0 } id ? id : null;

            for (var box = block.ParentBox; box is not null; box = box.ParentBox)
            {
                if (box.HtmlTag?.TryGetAttribute("id") is { Length: > 0 } id)
                    return id;
            }

            return null;
        }

        private static string? LinkOf(HtmlContainerInt container, CssBox? box, Dictionary<CssBox, string?> cache)
        {
            for (var candidate = box; candidate is not null; candidate = candidate.ParentBox)
            {
                if (cache.TryGetValue(candidate, out var cached))
                    return cached;

                if (candidate.IsClickable && candidate.HtmlTag?.TryGetAttribute("href") is { Length: > 0 } href)
                {
                    var resolved = DocumentAnnotationCollector.ResolveHref(container, href);
                    cache[candidate] = resolved;
                    return resolved;
                }
            }

            return null;
        }

        /// <summary>
        /// Lays one word's characters along its rectangle: where each begins, in logical order, from how the font advances the glyphs the
        /// word was drawn with.
        /// </summary>
        private static WordGeometry Measure(CssRect word, CssBox box, Rect rect, Frame frame)
        {
            var styleSource = word.FirstLineStyle ?? box;
            var visual = word.FirstLineText ?? word.Text!;
            var rtl = (word.BidiLevel & 1) == 1;

            // A right-to-left word is stored in visual order, with paired punctuation mirrored, and the source it came from is the logical text - unless only its glyphs are reversed.
            var isInReadingOrder = word is CssRectWord { DisplayOrderReversed: true };
            var logical = word.FirstLineText is null && word is CssRectWord rectWord && rectWord.PreMirrorText.Length == visual.Length
                ? rectWord.PreMirrorText
                : rtl && !isInReadingOrder ? Bidi.Reverse(visual) : visual;

            var font = CssBox.ResolveWordFont(word, styleSource);
            var left = frame.X(rect.Left);
            var width = rect.Width / frame.Ppp;
            var spacing = styleSource.ActualLetterSpacing / frame.Ppp;
            var features = styleSource.ResolveWordShapingFeatures(word);

            if (box.WritingMode.Value.IsVertical())
                return MeasureVertical(word, box, new Rect(left, frame.Y(rect.Top), width, rect.Height / frame.Ppp), visual, logical, rtl, isInReadingOrder, font, features, styleSource, frame.Ppp);

            var widths = visual.Length == logical.Length ? ShapedAdvances(visual, font, features, spacing) : new double[visual.Length];
            var xs = Place(widths, logical, rtl, isInReadingOrder, left, width, out var boundaries);

            // DrawString anchors at the top of the font and the baseline lies the font's ascent below it, shifted by what lines a differently
            // sized fragment up with its neighbours and by a synthesized sub- or superscript.
            var baselineAdjust = styleSource.ActualFont.Ascent - font.Ascent;
            if (styleSource.SubSuperscriptSynthesis is { } subSuperscript)
                baselineAdjust += subSuperscript.BaselineShift;

            var baseline = frame.Y(rect.Top + baselineAdjust + font.TextBaselineOffset);
            var bounds = new Rect(left, frame.Y(rect.Top), width, rect.Height / frame.Ppp);

            return new WordGeometry(
                logical, xs[..^1], xs[^1], boundaries, bounds, left, baseline,
                font.TextBaselineOffset / frame.Ppp, Math.Max(0, font.Height - font.TextBaselineOffset) / frame.Ppp, rtl, word);
        }

        /// <summary>
        /// <see cref="Measure"/> for a word of a vertical line, whose characters lie along its height: one under the other where they stand upright, and along the turned line
        /// otherwise, which reads from the bottom to the top in <c>sideways-lr</c>. The digits <c>text-combine-upright</c> sets side by side in one cell share its height, so that each
        /// has a place of its own.
        /// </summary>
        private static WordGeometry MeasureVertical(
            CssRect word, CssBox box, Rect bounds, string visual, string logical, bool rtl, bool isInReadingOrder, Font font, ShapeSettings features, CssBox styleSource, double unitsPerPoint)
        {
            var isUpright = word.CombineUpright || FragmentPainter.IsUprightWordOrientation(box, word);
            var heights = visual.Length != logical.Length || word.CombineUpright
                ? new double[visual.Length]
                : isUpright ? UprightAdvances(visual, font, styleSource.ActualLetterSpacing) : ShapedAdvances(visual, font, features, styleSource.ActualLetterSpacing / unitsPerPoint);
            var ys = Place(heights, logical, rtl, isInReadingOrder, bounds.Top, bounds.Height, out var boundaries);

            if (!isUpright && box.WritingMode.Value == WritingMode.SidewaysLr)
            {
                for (var i = 0; i < ys.Length; i++)
                    ys[i] = bounds.Bottom - (ys[i] - bounds.Top);
            }

            var half = bounds.Width / 2;
            return new WordGeometry(logical, ys[..^1], ys[^1], boundaries, bounds, bounds.Top, bounds.Left + half, half, half, rtl, word);
        }

        /// <summary>How far down the line each UTF-16 unit of upright text goes, as <see cref="FragmentPainter"/> stacks its characters.</summary>
        private static double[] UprightAdvances(string text, Font font, double spacing)
        {
            var heights = new double[text.Length];
            for (int index = 0, length; index < text.Length; index += length)
            {
                length = StringInfo.GetNextTextElementLength(text, index);
                heights[index] = (font.HasVerticalMetrics ? font.GetVerticalAdvance(Rune.GetRuneAt(text, index)) : font.Height) + spacing;
            }

            return heights;
        }

        /// <summary>The width of every UTF-16 unit of a word as it is drawn: the glyphs are shaped, and a glyph's advance is shared out over the units of its cluster.</summary>
        private static double[] ShapedAdvances(string visual, Font font, ShapeSettings features, double spacing)
        {
            var widths = new double[visual.Length];
            if (font.Typeface is { } face && face.Metrics.UnitsPerEm > 0)
            {
                var scale = font.Size / face.Metrics.UnitsPerEm;
                var glyphs = Shaper.Shape(face, visual, features).Glyphs;
                foreach (var glyph in glyphs)
                {
                    var advance = (face.GetAdvance((ushort)glyph.GlyphIndex) + glyph.XAdvanceDelta) * scale + (glyph.EndsUnit ? spacing : 0);
                    if (glyph.ClusterLength <= 0)
                    {
                        // A glyph added after the first output of its source: it widens the character before the cluster it is anchored at.
                        widths[Math.Clamp(glyph.ClusterStart - 1, 0, widths.Length - 1)] += advance;
                        continue;
                    }

                    var first = Math.Clamp(glyph.ClusterStart, 0, widths.Length - 1);
                    var last = Math.Min(widths.Length, glyph.ClusterStart + glyph.ClusterLength);

                    // Characters that are not drawn (bidi controls, zero-width joiners and the like) take no room, whatever glyph the font has for them.
                    if (AllDefaultIgnorable(visual, first, last))
                        continue;

                    var count = Math.Max(1, last - first);
                    for (var i = first; i < first + count && i < widths.Length; i++)
                        widths[i] += advance / count;
                }
            }

            return widths;
        }

        /// <summary>
        /// Where along the line the edge before each UTF-16 index of <paramref name="logical"/> is, and the one after its last (<c>length + 1</c> values), with the indices
        /// that are grapheme boundaries. The <paramref name="widths"/> of the units of the text as it is drawn are scaled to fill
        /// <paramref name="width"/> exactly (absorbing what shaping alone does not know: justification, rounding). A right-to-left word whose
        /// drawn text is in reading order (<paramref name="isInReadingOrder"/>) begins at the right edge.
        /// </summary>
        private static double[] Place(double[] widths, string logical, bool rtl, bool isInReadingOrder, double left, double width, out int[] boundaries)
        {
            var length = logical.Length;
            boundaries = Segmenter.FindGraphemeBoundaries(logical);

            var total = 0d;
            foreach (var unit in widths)
                total += unit;

            // Nothing to share the width out by: equally, unless the word has no width at all (a bidi control, say), which every character shares.
            if (total <= 1e-9 && width > 0)
            {
                for (var i = 0; i < widths.Length; i++)
                    widths[i] = 1;
                total = widths.Length;
            }
            else if (total <= 1e-9)
            {
                total = 1;
            }

            var factor = width > 0 ? width / total : 1;
            var cumulative = new double[widths.Length + 1];
            for (var i = 0; i < widths.Length; i++)
                cumulative[i + 1] = cumulative[i] + widths[i] * factor;

            // Only a grapheme boundary is a position; an index inside a cluster (or a surrogate pair) takes the edge before the cluster.
            var xs = new double[length + 1];
            var boundaryIndex = 0;
            var snapped = left;
            for (var j = 0; j <= length; j++)
            {
                while (boundaryIndex < boundaries.Length && boundaries[boundaryIndex] < j)
                    boundaryIndex++;

                var isBoundary = j == 0 || (boundaryIndex < boundaries.Length && boundaries[boundaryIndex] == j);
                if (isBoundary)
                    snapped = left + (!rtl ? cumulative[j] : isInReadingOrder ? cumulative[length] - cumulative[j] : cumulative[length - j]);

                xs[j] = snapped;
            }

            return xs;
        }

        private static bool AllDefaultIgnorable(string text, int from, int to)
        {
            if (to <= from)
                return false;

            for (var i = from; i < to && i < text.Length; i++)
            {
                var rune = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
                // Soft hyphen and the Hangul fillers are default ignorable but have an advance of their own in a font that maps them.
                if (!PeachDrawing.Text.Unicode.DefaultIgnorables.Contains(rune) || rune is 0x00AD or 0x115F or 0x1160 or 0x3164 or 0xFFA0)
                    return false;

                if (rune > 0xFFFF)
                    i++;
            }

            return true;
        }
    }
}

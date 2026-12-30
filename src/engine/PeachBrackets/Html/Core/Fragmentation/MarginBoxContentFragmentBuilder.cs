using PeachDrawing.Core;
using PeachBrackets.Css;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Utils;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PeachBrackets.Html.Fragmentation
{
    /// <summary>
    /// A small, purpose-built, single-shot builder that walks an already-laid-out
    /// <see cref="CssBox"/> subtree (post <see cref="RunningElementLayout.LayoutRunningElementFor"/>)
    /// into a matching <see cref="BoxFragment"/> tree, for css-gcpm-3's <c>content: element()</c>.
    /// </summary>
    /// <remarks>
    /// Deliberately not a reuse of <see cref="FragmentEmitter"/>'s pagination-aware <c>Materialize</c>/
    /// <c>BuildDraft</c> machinery - that system is inseparably coupled to multi-pass span/slice
    /// bookkeeping (which slot a rectangle belongs to, whether a box's content is contiguous across
    /// fragmentainers, a frozen slot being re-opened) that is meaningless for a subtree that never
    /// fragments: a running box's isolated layout is always exactly one, whole, unbroken pass. Every
    /// fragment this produces reports <c>IsFirstFragment</c>/<c>IsLastFragment</c> true and an
    /// unbroken <see cref="SliceGeometry"/>, since nothing here is ever sliced by a page/column break.
    /// </remarks>
    internal static class MarginBoxContentFragmentBuilder
    {
        /// <param name="box">The root of the laid-out subtree (the running element itself).</param>
        internal static BoxFragment Build(CssBox box) => Build(box, clip: null);

        /// <summary>
        /// The fragment of a note body that goes on from page to page: the lines of <paramref name="box"/> that begin between
        /// <paramref name="from"/> and <paramref name="to"/>, and the boxes around them cut to that part. Null when none of it is there.
        /// </summary>
        /// <param name="box">the body, laid out whole</param>
        /// <param name="from">where the part begins, in the space the body was laid out in</param>
        /// <param name="to">where it ends</param>
        /// <param name="originY">what is subtracted to place the part on its page</param>
        internal static BoxFragment? Build(CssBox box, double from, double to, double originY) => BuildPart(box, clip: null, new Part(from, to, originY));

        /// <summary>
        /// The fragment of what a note beside vertical text has on one page, whose lines and boxes were moved there: the ones from <paramref name="top"/> to
        /// <paramref name="bottom"/>. Null when none of it is there.
        /// </summary>
        /// <param name="box">the body</param>
        /// <param name="top">where the page begins</param>
        /// <param name="bottom">where the next one does</param>
        /// <param name="originY">what is subtracted to place the part on its page</param>
        /// <param name="inPieces">the boxes that have lines on more than one page</param>
        internal static BoxFragment? BuildPage(CssBox box, double top, double bottom, double originY, IReadOnlySet<CssBox> inPieces) =>
            BuildPart(box, clip: null, new Part(top, bottom, originY, inPieces));

        /// <summary>A part of a subtree, cut between two lines, and where it is shown.</summary>
        /// <param name="From">where it begins</param>
        /// <param name="To">where it ends</param>
        /// <param name="OriginY">what is subtracted to place it on its page</param>
        /// <param name="InPieces">for a part that is what stands on a page, the boxes that are on other pages too</param>
        private readonly record struct Part(double From, double To, double OriginY, IReadOnlySet<CssBox>? InPieces = null)
        {
            private const double Tolerance = 0.25;

            /// <summary>Whether what begins at <paramref name="top"/> is in this part.</summary>
            internal bool Holds(double top) => top >= From - Tolerance && top < To - Tolerance;

            internal Rect Local(Rect rect) => new(rect.X, rect.Y - OriginY, rect.Width, rect.Height);
        }

        private static BoxFragment? BuildPart(CssBox box, ClipSource? clip, Part part)
        {
            if (!box.IsInline && (part.InPieces is { } inPieces ? !inPieces.Contains(box) : FootnoteStack.StaysWhole(box)))
            {
                if (!part.Holds(box.Location.Y)) return null;

                // Every line and box of it, also what reaches out of it above or below.
                part = part with { From = double.NegativeInfinity, To = double.PositiveInfinity };
            }

            var whole = double.IsInfinity(part.From);

            // An annotation stands above the line its base is on, and goes with that line.
            var rise = whole || part.InPieces is not null ? 0 : CssLayoutEngine.RubyRiseOf(box);
            var words = box.Words.Where(w => whole || part.Holds(part.InPieces is null ? rise + (w.Line?.LineTop ?? w.Top) : w.Top)).Select(w => new TextFragment(part.Local(w.Rectangle), w)).ToList();
            var forChildren = box.Boxes.Count > 0 && DomUtils.ClipsItsOverflow(box) ? ClipSource.Of(box) : clip;
            var ownClip = forChildren is not null && !ReferenceEquals(forChildren, clip);
            var children = box.Boxes
                .Where(b => b.DerivedStyle.ActualDisplay != Keywords.None && !b.IsPageFloated && !b.IsRunningPositioned)
                .Select(b => BuildPart(b, ownClip && b.IsAbsolutelyPositioned && !DomUtils.IsOnClippingChainOf(b, box) ? clip : forChildren, part))
                .OfType<BoxFragment>()
                .ToList();

            var bounds = part.Local(box.Bounds);
            List<LineFragment> lines;

            if (box.RectangleCount > 0)
            {
                lines = [.. box.Rectangles.Where(kv => whole || part.Holds(part.InPieces is null ? rise + kv.Key.LineTop : kv.Value.Top)).Select(kv =>
                {
                    var rect = part.Local(kv.Value);
                    return new LineFragment(rect, kv.Key, new SliceGeometry(rect, rect, true, true));
                })];
            }
            else if (box.IsInline && box.Bounds is { Width: 0, Height: 0 } || !whole && part.InPieces is not null)
            {
                // The box of a note beside vertical text has the place of its last piece: the others have no border and background.
                lines = [];
            }
            else
            {
                var top = Math.Max(box.Bounds.Top, part.From);
                var bottom = Math.Min(box.Bounds.Bottom, part.To);
                var cut = whole || bottom <= top ? bounds : part.Local(new Rect(box.Bounds.X, top, box.Bounds.Width, bottom - top));

                lines = !whole && bottom <= top
                    ? []
                    :
                    [
                        new LineFragment(cut, null, new SliceGeometry(
                            bounds, cut, HasLeftEdge: true, HasRightEdge: true,
                            HasTopEdge: whole || box.Bounds.Top >= part.From - 0.01, HasBottomEdge: whole || box.Bounds.Bottom <= part.To + 0.01))
                    ];
            }

            if (lines.Count == 0 && words.Count == 0 && children.Count == 0) return null;

            return new BoxFragment(
                Rect: lines.Count > 0 ? lines[0].Rect : bounds,
                Box: box,
                FragmentainerIndex: -1,
                OriginY: part.OriginY,
                WholeBoxRect: part.Local(RenderUtils.ClipSourceBoundsOf(box.Bounds, box.IsInline, box.RectanglesView)),
                IsFixed: false,
                IsFirstFragment: box.Bounds.Top >= part.From - 0.01,
                IsLastFragment: box.Bounds.Bottom <= part.To + 0.01,
                IsMonolithic: false,
                Lines: lines,
                Words: words,
                Children: children,
                OverflowClip: clip is null ? null : part.Local(clip.Rect),
                OverflowClipCurve: clip?.Curve is { } curve ? curve with { Rect = part.Local(curve.Rect) } : null,
                OverflowClipBasis: clip?.Basis is { } basis ? basis with { BorderBox = part.Local(basis.BorderBox), PaddingBox = part.Local(basis.PaddingBox) } : null);
        }

        /// <param name="box">the box to build a fragment for</param>
        /// <param name="clip">
        /// what the nearest <c>overflow</c>-clipping ancestor inside this subtree imposes on <paramref name="box"/>,
        /// or null when nothing does. A fragment carries its clipping <i>ancestor's</i> clip, not its own (the
        /// painter pushes it before drawing the fragment's content), so the root always starts with none: a
        /// running element or footnote body is not clipped by anything outside itself.
        /// </param>
        private static BoxFragment Build(CssBox box, ClipSource? clip)
        {
            var lines = BuildLines(box);
            var words = box.Words.Select(w => new TextFragment(w.Rectangle, w)).ToList();

            // What this box passes down: its own clip when it has one, else whatever reached it. Only the nearest
            // clipper's, as the page emitter does: an outer clipper's is in force because the painter has pushed it
            // around this whole subtree, and text-overflow measures against the nearest block's own edge anyway.
            // A leaf has nobody to pass a clip to, so it is not derived (it would only allocate a curve and basis).
            var forChildren = box.Boxes.Count > 0 && DomUtils.ClipsItsOverflow(box) ? ClipSource.Of(box) : clip;

            // Floats and absolutely positioned boxes are children like any other: layout placed them, and the painter orders them
            // (CSS 2.1 Appendix E) with this tree's root as the ordering scope. A page float has no page to float to here.
            // An absolutely positioned box is clipped only by an overflow clipper on its containing-block chain, not by one
            // that merely sits between it and its containing block (css-overflow-3 §3).
            var ownClip = forChildren is not null && !ReferenceEquals(forChildren, clip);
            var children = box.Boxes
                .Where(b => b.DerivedStyle.ActualDisplay != Keywords.None && !b.IsPageFloated && !b.IsRunningPositioned)
                .Select(b => Build(b, ownClip && b.IsAbsolutelyPositioned && !DomUtils.IsOnClippingChainOf(b, box) ? clip : forChildren))
                .ToList();

            return new BoxFragment(
                Rect: box.Bounds,
                Box: box,
                FragmentainerIndex: -1,
                OriginY: 0,
                // An inline-flowed box has no Location of its own, so its whole border box (the `transform` pivot, the
                // `clip-path` reference box) is its line rectangle - as in the page emitter's FragmentEmitter.ExtentOf.
                WholeBoxRect: RenderUtils.ClipSourceBoundsOf(box.Bounds, box.IsInline, box.RectanglesView),
                IsFixed: false,
                IsFirstFragment: true,
                IsLastFragment: true,
                IsMonolithic: false,
                Lines: lines,
                Words: words,
                Children: children,
                OverflowClip: clip?.Rect,
                OverflowClipCurve: clip?.Curve,
                OverflowClipBasis: clip?.Basis);
        }

        /// <summary>
        /// A clipping box's clip, in the shape a <see cref="BoxFragment"/> carries it. Derived by
        /// <see cref="RenderUtils.OverflowClipGeometryOf"/>, the same derivation <see cref="FragmentEmitter"/> uses, so
        /// a footnote body or running element clips exactly as the same box in the page does. An absolutely
        /// positioned descendant takes it only when the clipper is on its containing-block chain.
        /// </summary>
        private sealed record ClipSource(Rect Rect, OverflowClipCurve? Curve, OverflowClipBasis? Basis)
        {
            internal static ClipSource Of(CssBox box)
            {
                var borderBox = RenderUtils.ClipSourceBoundsOf(box.Bounds, box.IsInline, box.RectanglesView);
                var (clipRect, radii, axisOpen) = RenderUtils.OverflowClipGeometryOf(box, borderBox);

                return new ClipSource(
                    clipRect,
                    radii is { } r ? new OverflowClipCurve(clipRect, r) : null,
                    // An opened-out axis has no padding edge to re-snap, so such a clip carries no basis.
                    axisOpen ? null : new OverflowClipBasis(borderBox, clipRect, Band: null));
            }
        }

        private static List<LineFragment> BuildLines(CssBox box)
        {
            if (box.RectangleCount == 0)
            {
                // An inline box that holds no words of its own (a span around an inline-block) has no rectangle and no place: a line of no size at the origin would read as outside
                // every clip, and hide what the box holds. With no line at all it is entered for its children, as the page emitter does.
                if (box.IsInline && box.Bounds is { Width: 0, Height: 0 })
                    return [];

                // Mirrors LineFragment's own documented fallback for a block-level box with no line
                // boxes of its own: one LineFragment covering the border box, with a null Line.
                return [new LineFragment(box.Bounds, null, new SliceGeometry(box.Bounds, box.Bounds, true, true))];
            }

            return [.. box.Rectangles.Select(kv => new LineFragment(kv.Value, kv.Key, new SliceGeometry(kv.Value, kv.Value, true, true)))];
        }
    }
}

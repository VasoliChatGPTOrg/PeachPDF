using PeachBrackets.Html.Utils;
using PeachDrawing.Core;
using PeachDrawing.Core.Geometry;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PeachBrackets.Svg
{
    /// <summary>
    /// The region of a <c>&lt;clipPath&gt;</c> (CSS Masking 1 §7): what any of its shapes and texts covers, each under its own <c>clip-rule</c> and cut by its own
    /// <c>clip-path</c>, as one path. A PDF clip can only be cut further, never added to, so the shapes cannot be clipped to one after the other.
    /// </summary>
    internal static partial class SvgRenderer
    {
        /// <summary>The most shapes whose union is worked out. Beyond it they are put in one path as they are, where two that wind in opposite directions leave a hole.</summary>
        private const int MaxClipShapesToUnite = 200;

        /// <summary>Clip paths that cut each other, before the rest is taken as no clip: a chain longer than this goes round in a circle.</summary>
        private const int MaxClipPathChain = 16;

        /// <summary>The outlines of a text that is part of a clip path, while it is set as it would be to be painted; null while text is painted.</summary>
        [ThreadStatic]
        private static ClipText? s_clipText;

        /// <summary>
        /// The region of <paramref name="clipPath"/> mapped through <paramref name="unitsMatrix"/>, or null when it covers nothing. Every coordinate is in the path
        /// itself and none depends on a transform of the canvas, so <c>CssClipPathResolver</c> can give the matrix into an HTML box for <c>clip-path: url(#id)</c>.
        /// </summary>
        internal static GraphicsPath? BuildClipPath(Canvas g, SvgClipPath clipPath, Matrix3x2? unitsMatrix) => BuildClipPath(g, clipPath, unitsMatrix, 0);

        /// <summary>The mapping of the units of a clip path to <paramref name="element"/>, null for user units; not usable when it is to a box without width or height.</summary>
        private static (bool Usable, Matrix3x2? Matrix) ClipUnitsOf(Canvas g, SvgClipPath clipPath, SvgElement element)
        {
            if (clipPath.ClipPathUnitsUserSpaceOnUse) return (true, null);

            return ElementBounds(g, element) is { Width: > 0, Height: > 0 } box
                ? (true, new Matrix3x2((float)box.Width, 0, 0, (float)box.Height, (float)box.X, (float)box.Y))
                : (false, null);
        }

        private static GraphicsPath? BuildClipPath(Canvas g, SvgClipPath clipPath, Matrix3x2? matrix, int depth)
        {
            List<GraphicsPath> parts = [];
            foreach (var shape in clipPath.Shapes)
                AddClipParts(g, clipPath.Document, parts, shape, matrix, depth);

            var region = Unite(g, parts);
            return region is not null && clipPath.ClipPathRef is { } id && depth < MaxClipPathChain && clipPath.Document.ClipPaths.TryGetValue(id, out var own)
                ? Cut(g, region, BuildClipPath(g, own, matrix, depth + 1))
                : region;
        }

        /// <summary>Adds what <paramref name="shape"/> covers to <paramref name="parts"/>. Its transform, and those of the <c>use</c> and the group it is in, are in <paramref name="ambient"/>.</summary>
        private static void AddClipParts(Canvas g, SvgDocument document, List<GraphicsPath> parts, SvgElement shape, Matrix3x2? ambient, int depth)
        {
            var matrix = shape.Transform is { } transform ? MultiplyMatrix(transform, ambient ?? Matrix3x2.Identity) : ambient;

            if (shape.ClipPathRef is not { } id || depth >= MaxClipPathChain || !document.ClipPaths.TryGetValue(id, out var own))
            {
                AddGeometry(parts);
                return;
            }

            List<GraphicsPath> cut = [];
            AddGeometry(cut);
            if (Unite(g, cut) is not { } region) return;

            var (usable, units) = ClipUnitsOf(g, own, shape);
            var clip = usable ? BuildClipPath(g, own, units is { } u ? MultiplyMatrix(u, matrix ?? Matrix3x2.Identity) : matrix, depth + 1) : null;
            if (Cut(g, region, clip) is { } left) parts.Add(left);

            void AddGeometry(List<GraphicsPath> target)
            {
                switch (shape)
                {
                    case SvgPathElement { Segments.Count: > 0 } path:
                        AddShape(target, sub => AppendPathSegments(sub, path.Segments));
                        break;

                    case SvgLineElement line:
                        AddShape(target, sub => AppendLineGeometry(sub, line));
                        break;

                    case SvgCircleElement { R: > 0 } circle:
                        AddShape(target, sub => AppendCircleGeometry(sub, circle));
                        break;

                    case SvgPolygonElement { Points.Length: > 0 } polygon:
                        AddShape(target, sub => AppendPolygonGeometry(sub, polygon));
                        break;

                    case SvgPolylineElement { Points.Length: > 0 } polyline:
                        AddShape(target, sub => AppendPolylineGeometry(sub, polyline));
                        break;

                    case SvgRectElement { Width: > 0, Height: > 0 } rect:
                        AddShape(target, sub => AppendRectGeometry(sub, rect));
                        break;

                    case SvgEllipseElement { Rx: > 0, Ry: > 0 } ellipse:
                        AddShape(target, sub => AppendEllipseGeometry(sub, ellipse));
                        break;

                    case SvgTextElement text:
                        AddText(target, text);
                        break;

                    // The use contributes its x and y; the target's own transform is taken when the target is.
                    case SvgUseElement { Target: { } used } use:
                        AddClipParts(g, document, target, used,
                            use.X != 0 || use.Y != 0 ? MultiplyMatrix(Matrix3x2.CreateTranslation((float)use.X, (float)use.Y), matrix ?? Matrix3x2.Identity) : matrix, depth);
                        break;

                    case SvgGroupElement group:
                        foreach (var child in group.Children)
                            AddClipParts(g, document, target, child, matrix, depth);
                        break;
                }
            }

            void AddShape(List<GraphicsPath> target, Action<GraphicsPath> build)
            {
                if (!shape.Visible) return;

                var path = g.GetGraphicsPath();
                path.FillMode = shape.ClipRule;
                build(path);
                if (matrix is { } m) path.Transform(m);
                target.Add(path);
            }

            void AddText(List<GraphicsPath> target, SvgTextElement text)
            {
                var outer = s_clipText;
                var outlines = new ClipText(g.CurrentTransform);
                s_clipText = outlines;
                try
                {
                    RenderText(g, document, text, 1);
                }
                finally
                {
                    s_clipText = outer;
                }

                if (outlines.Path is not { } path) return;
                if (matrix is { } m) path.Transform(m);
                target.Add(path);
            }
        }

        /// <summary>One path that covers what any of <paramref name="parts"/> does (they are used up), or null when there are none.</summary>
        private static GraphicsPath? Unite(Canvas g, List<GraphicsPath> parts)
        {
            if (parts.Count == 0) return null;

            var region = parts[0];
            if (parts.Count == 1) return region;

            var reach = new PathMeasure(region).Bounds;
            for (var i = 1; i < parts.Count; i++)
            {
                var part = parts[i];
                var bounds = new PathMeasure(part).Bounds;

                // Shapes that stand apart are one path as they are, which keeps what is written small.
                var apart = bounds.X >= reach.Right || bounds.Right <= reach.X || bounds.Y >= reach.Bottom || bounds.Bottom <= reach.Y;
                if ((apart && part.FillMode == region.FillMode) || parts.Count > MaxClipShapesToUnite || !IsFinite(bounds) || !IsFinite(reach))
                {
                    region.AddPath(part);
                }
                else
                {
                    var both = g.GetGraphicsPath();
                    PathOperations.Combine(region, part, PathOperation.Union, both);
                    region.Dispose();
                    region = both;
                }

                part.Dispose();
                reach = Rect.Union(reach, bounds);
            }

            return region;
        }

        /// <summary>What <paramref name="region"/> and <paramref name="clip"/> both cover (they are used up), or null when that is nothing.</summary>
        private static GraphicsPath? Cut(Canvas g, GraphicsPath region, GraphicsPath? clip)
        {
            if (clip is null)
            {
                region.Dispose();
                return null;
            }

            if (!IsFinite(new PathMeasure(region).Bounds) || !IsFinite(new PathMeasure(clip).Bounds))
            {
                clip.Dispose();
                return region;
            }

            var both = g.GetGraphicsPath();
            PathOperations.Combine(region, clip, PathOperation.Intersect, both);
            region.Dispose();
            clip.Dispose();
            if (both.GetCurveContours().Count > 0) return both;

            both.Dispose();
            return null;
        }

        private static bool IsFinite(Rect r) => double.IsFinite(r.X) && double.IsFinite(r.Y) && double.IsFinite(r.Width) && double.IsFinite(r.Height);

        /// <summary>Collects the outlines of a text in the user space it is set in, where the canvas has the transform <paramref name="start"/>.</summary>
        private sealed class ClipText(Matrix3x2 start)
        {
            public GraphicsPath? Path { get; private set; }

            /// <summary>Adds the outline of some glyphs, drawn under <paramref name="transform"/>; a font without outlines has none.</summary>
            public void Add(Canvas g, GraphicsPath? outline, Matrix3x2 transform)
            {
                if (outline is null) return;

                if (transform != start && Matrix3x2.Invert(start, out var back)) outline.Transform(transform * back);
                Path ??= g.GetGraphicsPath();
                Path.AddPath(outline);
                outline.Dispose();
            }
        }
    }
}

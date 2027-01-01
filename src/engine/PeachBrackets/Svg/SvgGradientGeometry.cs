using System;
using System.Collections.Generic;
using System.Numerics;
using PeachDrawing.Core;

namespace PeachBrackets.Svg
{
    /// <summary>
    /// The brush a <c>&lt;linearGradient&gt;</c> or <c>&lt;radialGradient&gt;</c> paints one shape with. The gradient is worked out in the space it is written in
    /// (the user space, or the unit square of the shape's box) and carried into user space by one matrix, <see cref="ToUserSpace"/>, because in a box that is not
    /// square neither the radius of a circle nor the right angle between a gradient and its lines of one color keeps its shape.
    /// </summary>
    internal static class SvgGradientGeometry
    {
        /// <summary>The most times <c>spreadMethod</c> repeats a gradient, for one too short for the shape it fills.</summary>
        private const int MaxSpreadCycles = 500;

        /// <summary>How near the edge of the circle a focal point may be when the circle is repeated: on the edge, the circles around it would never cover the shape.</summary>
        private const double FarthestRepeatedFocus = 0.99;

        /// <summary>How large the circle of the first color may be beside the one of the last: with the same size they would have no point they come from.</summary>
        private const double LargestInnerCircle = 0.99;

        /// <summary>The brush of <paramref name="gradient"/>, or null when it paints nothing.</summary>
        /// <param name="g">the canvas the brush is for</param>
        /// <param name="gradient">the gradient as its element states it</param>
        /// <param name="bounds">the box of the shape in user space, when it has one</param>
        /// <param name="reach">how far what is painted can lie outside <paramref name="bounds"/>: a stroke goes over the edge of its shape</param>
        /// <param name="opacity">what the colors of the stops are multiplied by</param>
        internal static Brush? CreateBrush(Canvas g, SvgGradient gradient, Rect? bounds, double reach, double opacity)
        {
            if (gradient.Stops.Count == 0) return null;

            // SVG 2 §8.12: against the box of a shape that is as flat as a line there is no unit square, and the gradient is an error.
            if (!gradient.GradientUnitsUserSpaceOnUse && bounds is { } flat && (flat.Width <= 0 || flat.Height <= 0)) return null;

            var stops = new (PaintColor PaintColor, double Position)[gradient.Stops.Count];
            for (var i = 0; i < stops.Length; i++)
                stops[i] = (WithOpacity(gradient.Stops[i].PaintColor, opacity), gradient.Stops[i].Offset);

            var toUser = ToUserSpace(gradient, bounds);
            if (!Matrix3x2.Invert(toUser, out var toGradient)) return null;

            var corners = bounds is { } box ? CornersOf(box, reach, toGradient) : null;

            return gradient switch
            {
                SvgLinearGradient linear => LinearBrush(g, linear, stops, toUser, corners),
                SvgRadialGradient radial => RadialBrush(g, radial, stops, toUser, corners),
                _ => null,
            };
        }

        /// <summary>
        /// What carries the coordinates of <paramref name="gradient"/> into user space: first its <c>gradientTransform</c>, then, for <c>objectBoundingBox</c> units,
        /// the matrix of the box, which the transform is written inside of (SVG 2 §14.2.2).
        /// </summary>
        private static Matrix3x2 ToUserSpace(SvgGradient gradient, Rect? bounds)
        {
            var own = gradient.GradientTransform ?? Matrix3x2.Identity;
            if (gradient.GradientUnitsUserSpaceOnUse || bounds is not { } box) return own;

            return own * new Matrix3x2((float)box.Width, 0, 0, (float)box.Height, (float)box.X, (float)box.Y);
        }

        private static PaintPoint[] CornersOf(Rect box, double reach, Matrix3x2 toGradient) =>
        [
            Map(new PaintPoint(box.X - reach, box.Y - reach), toGradient),
            Map(new PaintPoint(box.X + box.Width + reach, box.Y - reach), toGradient),
            Map(new PaintPoint(box.X - reach, box.Y + box.Height + reach), toGradient),
            Map(new PaintPoint(box.X + box.Width + reach, box.Y + box.Height + reach), toGradient),
        ];

        private static Brush LinearBrush(Canvas g, SvgLinearGradient gradient, (PaintColor PaintColor, double Position)[] stops, Matrix3x2 toUser, PaintPoint[]? corners)
        {
            var (dx, dy) = (gradient.X2 - gradient.X1, gradient.Y2 - gradient.Y1);
            var lengthSquared = dx * dx + dy * dy;

            // A gradient with no length is all in the color it ends with.
            if (lengthSquared <= 0 || stops.Length == 1) return g.GetSolidBrush(stops[^1].PaintColor);

            var (first, last) = (0, 1);
            if (gradient.SpreadMethod != SvgSpreadMethod.Pad && corners is not null)
            {
                var (least, most) = (double.MaxValue, double.MinValue);
                foreach (var corner in corners)
                {
                    var along = ((corner.X - gradient.X1) * dx + (corner.Y - gradient.Y1) * dy) / lengthSquared;
                    least = Math.Min(least, along);
                    most = Math.Max(most, along);
                }

                (first, last) = Cycles(Math.Floor(least), Math.Ceiling(most));
                stops = Repeat(stops, first, last, gradient.SpreadMethod == SvgSpreadMethod.Reflect);
            }

            // The lines of one color stay lines of one color under the matrix but need not stay at right angles to the way the gradient runs, which is how a
            // brush draws them. So the end is put where the line of the last color is nearest to the start.
            var start = Map(new PaintPoint(gradient.X1 + first * dx, gradient.Y1 + first * dy), toUser);
            var determinant = (double)toUser.M11 * toUser.M22 - (double)toUser.M12 * toUser.M21;
            var acrossX = (toUser.M22 * dx - toUser.M12 * dy) / determinant;
            var acrossY = (toUser.M11 * dy - toUser.M21 * dx) / determinant;
            var scale = (last - first) * lengthSquared / (acrossX * acrossX + acrossY * acrossY);

            return g.GetLinearGradientBrush(start, new PaintPoint(start.X + acrossX * scale, start.Y + acrossY * scale), stops,
                gradient.SpreadMethod != SvgSpreadMethod.Pad && corners is null);
        }

        private static Brush? RadialBrush(Canvas g, SvgRadialGradient gradient, (PaintColor PaintColor, double Position)[] stops, Matrix3x2 toUser, PaintPoint[]? corners)
        {
            var radius = gradient.R;
            if (radius < 0) return null;
            if (radius == 0 || stops.Length == 1) return g.GetSolidBrush(stops[^1].PaintColor);

            var center = new PaintPoint(gradient.Cx, gradient.Cy);
            var focus = new PaintPoint(gradient.Fx ?? gradient.Cx, gradient.Fy ?? gradient.Cy);

            var repeats = gradient.SpreadMethod != SvgSpreadMethod.Pad && corners is not null;
            var inner = Math.Clamp(gradient.Fr, 0, radius * LargestInnerCircle);
            var (ex, ey) = (center.X - focus.X, center.Y - focus.Y);
            var away = Math.Sqrt(ex * ex + ey * ey);

            // A first circle that is not within the last one makes a cone that both touch, with nothing outside it (SVG 2 §14.2.3); repeated, it is moved inside.
            var cone = !repeats && away + gradient.Fr > radius;
            if (!cone && (repeats || inner > 0))
            {
                var farthest = (radius - inner) * FarthestRepeatedFocus;
                if (away > farthest)
                {
                    (ex, ey) = (ex * farthest / away, ey * farthest / away);
                    focus = new PaintPoint(center.X - ex, center.Y - ey);
                }

                // The circles between the one around the focal point and the outer one grow evenly, and so come from a point, where the one of no size is: that
                // is this many cycles before the first color.
                var before = inner / (radius - inner);
                focus = new PaintPoint(focus.X - before * ex, focus.Y - before * ey);
                (ex, ey) = (ex * (1 + before), ey * (1 + before));

                var (first, last) = (0, 1);
                if (repeats)
                {
                    // Measured from that point, the circle n times as large has its center n times as far.
                    var most = 1d;
                    foreach (var corner in corners!)
                        most = Math.Max(most, CircleThrough(corner.X - focus.X, corner.Y - focus.Y, ex, ey, radius));

                    (first, last) = Cycles(Math.Floor(-before), Math.Ceiling(most * (1 + before) - before));
                    stops = Repeat(stops, first, last, gradient.SpreadMethod == SvgSpreadMethod.Reflect);
                }

                if (before > 0) stops = From(stops, first, last, -before);

                var size = (last + before) / (1 + before);
                center = new PaintPoint(focus.X + size * ex, focus.Y + size * ey);
                radius *= size;
            }

            var spreads = gradient.SpreadMethod != SvgSpreadMethod.Pad && corners is null;

            // Two radii along the axes say it all unless the matrix turns or skews the circle; then the brush takes the matrix.
            if (toUser.M12 != 0 || toUser.M21 != 0)
                return g.GetRadialGradientBrush(center, radius, radius, stops, spreads, focus, cone ? gradient.Fr : 0, toUser);

            return g.GetRadialGradientBrush(Map(center, toUser), Math.Abs(radius * toUser.M11), Math.Abs(radius * toUser.M22), stops, spreads, Map(focus, toUser), cone ? gradient.Fr * Math.Abs(toUser.M11) : 0);
        }

        /// <summary>
        /// How many times the circle has to be enlarged about the focal point to go through the point (<paramref name="x"/>, <paramref name="y"/>), which like the
        /// center (<paramref name="ex"/>, <paramref name="ey"/>) is measured from that focal point: the one positive n with |p − n·e| = n·r.
        /// </summary>
        private static double CircleThrough(double x, double y, double ex, double ey, double radius)
        {
            var a = radius * radius - ex * ex - ey * ey;
            var b = x * ex + y * ey;
            return (Math.Sqrt(b * b + a * (x * x + y * y)) - b) / a;
        }

        private static (int First, int Last) Cycles(double first, double last)
        {
            if (!(last > first)) last = first + 1;
            var start = (int)Math.Clamp(first, -1e9, 1e9);
            return (start, start + (int)Math.Min(last - first, MaxSpreadCycles));
        }

        /// <summary>
        /// The stops of the cycles from <paramref name="first"/> to <paramref name="last"/> on one line from 0 to 1. Each cycle is whole, with the first color from
        /// its beginning and the last one to its end, and with <paramref name="reflect"/> every other one runs backwards. The stops stay in the order they come:
        /// of two at one place, the order is what makes the edge.
        /// </summary>
        private static (PaintColor PaintColor, double Position)[] Repeat((PaintColor PaintColor, double Position)[] stops, int first, int last, bool reflect)
        {
            var whole = new List<(PaintColor PaintColor, double Position)>(stops.Length + 2);
            if (stops[0].Position > 0) whole.Add((stops[0].PaintColor, 0));
            whole.AddRange(stops);
            if (stops[^1].Position < 1) whole.Add((stops[^1].PaintColor, 1));

            var cycles = last - first;
            var repeated = new (PaintColor PaintColor, double Position)[whole.Count * cycles];
            for (var k = 0; k < cycles; k++)
            {
                var backwards = reflect && ((first + k) & 1) != 0;
                for (var i = 0; i < whole.Count; i++)
                {
                    var (color, position) = whole[backwards ? whole.Count - 1 - i : i];
                    repeated[k * whole.Count + i] = (color, (k + (backwards ? 1 - position : position)) / cycles);
                }
            }

            return repeated;
        }

        /// <summary>
        /// The stops of the cycles from <paramref name="first"/> to <paramref name="last"/>, where 0 is now at <paramref name="start"/> cycles: what lies before it is
        /// cut off at the color that is there, and where there is nothing before it the first color is.
        /// </summary>
        private static (PaintColor PaintColor, double Position)[] From((PaintColor PaintColor, double Position)[] stops, int first, int last, double start)
        {
            var left = new List<(PaintColor PaintColor, double Position)>(stops.Length + 1);
            for (var i = 0; i < stops.Length; i++)
            {
                var position = (first + stops[i].Position * (last - first) - start) / (last - start);
                if (position < 0)
                {
                    left.Clear();
                    left.Add((stops[i].PaintColor, position));
                    continue;
                }

                if (left is [{ Position: < 0 } cut]) left[0] = (Between(cut.PaintColor, stops[i].PaintColor, -cut.Position / (position - cut.Position)), 0);
                left.Add((stops[i].PaintColor, position));
            }

            return [.. left];
        }

        private static PaintColor Between(PaintColor from, PaintColor to, double at)
        {
            return PaintColor.FromArgb(Mix(from.A, to.A), Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));

            int Mix(int a, int b) => (int)Math.Round(a + (b - a) * at);
        }

        private static PaintPoint Map(PaintPoint p, Matrix3x2 m) => new(p.X * m.M11 + p.Y * m.M21 + m.M31, p.X * m.M12 + p.Y * m.M22 + m.M32);

        private static PaintColor WithOpacity(PaintColor color, double opacity) =>
            opacity >= 1.0 ? color : PaintColor.FromArgb((int)Math.Round(color.A * Math.Clamp(opacity, 0.0, 1.0)), color.R, color.G, color.B);
    }
}

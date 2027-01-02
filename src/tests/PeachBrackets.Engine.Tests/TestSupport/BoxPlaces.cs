using PeachBrackets.Html.Dom;
using System;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.TestSupport
{
    /// <summary>
    /// Compares the border box of the element with the id <c>p</c> with the one a browser gives it, in the pixels of its <c>getBoundingClientRect()</c>. The block around the body is 260
    /// pixels wide, its font has 10 pixels and its lines 20.
    /// </summary>
    internal static class BoxPlaces
    {
        private const double PointsPerPixel = 0.75;

        /// <summary>How far an edge may be from the browser's, which rounds the ascent and descent of a font to whole pixels.</summary>
        private const double Tolerance = 1;

        internal static async Task AssertAsync(string body, double left, double top, double width, double height)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap($"<div style='width:260px;font:10px/20px Arial'>{body}</div>"), margin: 0, configureRenderContext: BundledFonts.PinSansSerifAsync);

            var box = LayoutHarness.FindById(root, "p")!;
            var found = box.Words is [{ IsImage: true } picture]
                ? (picture.Left, picture.Top, picture.Width, picture.Height)
                : (Left: box.Location.X, Top: box.Location.Y, Width: box.ActualRight - box.Location.X, Height: box.ActualBottom - box.Location.Y);

            var inPixels = (Left: found.Left / PointsPerPixel, Top: found.Top / PointsPerPixel, Width: found.Width / PointsPerPixel, Height: found.Height / PointsPerPixel);
            Assert.True(
                Math.Abs(inPixels.Left - left) <= Tolerance && Math.Abs(inPixels.Top - top) <= Tolerance && Math.Abs(inPixels.Width - width) <= Tolerance && Math.Abs(inPixels.Height - height) <= Tolerance,
                $"Expected {left}, {top}, {width} x {height}, found {inPixels}");
        }
    }
}

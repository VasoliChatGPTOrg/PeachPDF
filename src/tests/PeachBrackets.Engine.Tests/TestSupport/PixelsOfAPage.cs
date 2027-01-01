using PeachDrawing;
using PeachDrawing.Core;
using PeachPDF.Rendering;
using PeachPDF.Tests.TestSupport;
using System.Globalization;

namespace PeachBrackets.Engine.Tests.TestSupport
{
    /// <summary>Paints a page into a bitmap with one pixel for each point and compares single pixels of it.</summary>
    internal static class PixelsOfAPage
    {
        private const int Side = 120;
        private const int Tolerance = 8;

        /// <summary>
        /// Lays out <paramref name="body"/> in a page without margins and compares the pixels named in <paramref name="pixels"/>: a list, parted by spaces, of
        /// <c>x,y=#rgb</c>, of <c>x,y=#rgb/alpha</c> with an alpha up to 255, and of <c>x,y=-</c> for a place where nothing is painted.
        /// </summary>
        internal static async Task AssertAsync(string body, string pixels)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap("<style>body{margin:0;font-family:Arial}</style>" + body),
                pageWidth: Side, pageHeight: Side, margin: 0, configureRenderContext: BundledFonts.PinSansSerifAsync);
            using var page = new RasterCanvas(new HtmlRenderContext(), new RasterSurface(Side, Side, 0, 0, 1, 1), 1);
            FragmentPaintHarness.PaintPage(container, page);

            foreach (var pixel in pixels.Split(' '))
            {
                var (place, color) = pixel.Split('=') is [var p, var c] ? (p, c) : throw new FormatException(pixel);
                var at = place.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();
                var painted = page.Surface.Row(at[1]).Slice(at[0] * 4, 4).ToArray();
                var expected = Premultiplied(color);
                Assert.True(painted.Zip(expected).All(channel => Math.Abs(channel.First - channel.Second) <= Tolerance),
                    $"{place}: {string.Join(',', painted)} instead of {string.Join(',', expected)} ({color})");
            }
        }

        private static int[] Premultiplied(string color)
        {
            if (color == "-") return [0, 0, 0, 0];

            var parts = color.Split('/');
            var digits = parts[0].Length == 4 ? string.Concat(parts[0][1..].Select(d => $"{d}{d}")) : parts[0][1..];
            var alpha = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 255;
            return [.. Enumerable.Range(0, 3).Select(i => Convert.ToInt32(digits.Substring(2 * i, 2), 16) * alpha / 255), alpha];
        }
    }
}

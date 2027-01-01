using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.TestSupport
{
    /// <summary>
    /// Compares where the words and pictures of a fragment reach the page with the places a browser gave them. The content is in a box 300pt wide and 200pt high, its text 10pt Liberation Sans with lines of 20pt, and the
    /// places are from the top left corner of that box: the middle of a word (<c>aa 290,5.6</c>), the content box of a picture (<c>img 280,10,20,20</c>), in points and in any order.
    /// </summary>
    internal static class PlacesInABox
    {
        /// <summary>How far a place may be from the browser's, which rounds the ascent and descent of a font to whole pixels.</summary>
        private const double Tolerance = 1.1;

        private const double Margin = 100;

        internal static async Task AssertAsync(string body, string style, string expected)
        {
            var html = LayoutHarness.Wrap($"<div style='display:flow-root;position:relative;width:300pt;height:200pt;font:10pt/20pt Arial;{style}'>{body.Replace("{img}", RasterPngFixture.OnePixelDataUri, StringComparison.Ordinal)}</div>");
            var (_, container) = await LayoutHarness.LayoutAsync(html, pageWidth: 600, pageHeight: 600, margin: Margin, configureRenderContext: BundledFonts.PinSansSerifAsync);

            var page = Assert.Single(container.FragmentTree!.Fragmentainers);
            List<(string Name, double[] Place)> actual = [];
            Collect(page.Root);

            var canvas = new TestRecordingGraphics();
            FragmentPaintHarness.PaintPage(container, canvas);
            actual.AddRange(canvas.DrawImageCalls.Where(call => call.DestRect is { Width: > 0.01, Height: > 0.01 })
                .Select(call => ("img", new[] { call.DestRect.X - Margin, call.DestRect.Y - Margin, call.DestRect.Width, call.DestRect.Height })));

            var found = string.Join("; ", actual.Select(item => $"{item.Name} {string.Join(',', item.Place.Select(value => value.ToString("0.#", CultureInfo.InvariantCulture)))}"));
            var wanted = expected.Split("; ").Select(item => item.Split(' ')).Select(parts => (Name: parts[0], Place: parts[1].Split(',').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray())).ToList();

            Assert.True(wanted.Count == actual.Count, $"Expected {expected}, found {found}");
            foreach (var (name, place) in wanted)
            {
                var at = actual.FindIndex(item => item.Name == name && item.Place.Zip(place, (a, b) => Math.Abs(a - b)).Max() <= Tolerance);
                Assert.True(at >= 0, $"Expected {expected}, found {found}");
                actual.RemoveAt(at);
            }

            void Collect(BoxFragment fragment)
            {
                foreach (var word in fragment.Words)
                {
                    var text = word.Word.Text?.Replace("\u200B", string.Empty, StringComparison.Ordinal).Trim();
                    if (word.Word.OwnerBox is CssBoxMarker || string.IsNullOrEmpty(text)) continue;

                    actual.Add((text, [(word.Rect.Left + word.Rect.Right) / 2 - Margin, (word.Rect.Top + word.Rect.Bottom) / 2 - Margin]));
                }

                foreach (var child in fragment.Children) Collect(child);
            }
        }
    }
}

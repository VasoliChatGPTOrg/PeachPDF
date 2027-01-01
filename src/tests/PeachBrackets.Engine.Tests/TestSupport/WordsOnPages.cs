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
    /// Compares the words that are printed on each page with the places a browser printed them at. A page has room for 195 by 150 points, which is ten lines of 15 points, and its words are 7.5 points high.
    /// </summary>
    /// <remarks>
    /// The places of a page are separated by <c>; </c> and the pages by <c> | </c>. <c>a1 0,7.5</c> is the left edge and the middle line of a word, from the top left corner of that room, and
    /// <c>a1-a4 0,7.5</c> are four words on the lines under one another. <c>tint 90-150</c> is from where to where boxes of the class <c>tint</c> are colored.
    /// </remarks>
    internal static class WordsOnPages
    {
        private const string Style = """
            body,p,h3,ul{margin:0} h3{font:inherit;break-after:avoid} ul{list-style:none;padding:0 0 0 20px} table{border-collapse:collapse;width:100%} td{padding:0;vertical-align:top}
            .whole{break-inside:avoid} .label{position:absolute;margin-left:80px} .tint{background:#cfc} .pad{padding:4px} .stack{display:flex;flex-direction:column} .wrap{flex-wrap:wrap}
            .row{display:flex} .row>*{flex:1} .grid{display:grid;grid-template-columns:1fr 1fr} .cols{columns:2;column-gap:0} .gap{margin-top:8px} .inset{padding-top:8px} .span{column-span:all} .three{columns:3;column-gap:0}
            """;

        private const double Margin = 15;
        private const double LineHeight = 15;
        private const double PageHeight = 150;

        /// <summary>How far a place may be from the browser's, which rounds the ascent and descent of a font to whole pixels.</summary>
        private const double Tolerance = 1.3;

        internal static async Task AssertAsync(string body, string expected)
        {
            var html = LayoutHarness.Wrap($"<style>{Style}</style><div style='font:10px/20px Arial'>{body}</div>");
            var (_, container) = await LayoutHarness.LayoutAsync(html, pageWidth: 225, pageHeight: PageHeight + 2 * Margin, margin: Margin, configureRenderContext: BundledFonts.PinSansSerifAsync);

            var pages = Enumerable.Range(0, container.FragmentTree!.Fragmentainers.Count).Select(PrintedOn).ToList();
            var found = string.Join(" | ", pages.Select(page => string.Join("; ", page.Select(item => $"{item.Name} {Number(item.X)},{Number(item.Y)}"))));
            var wanted = expected.Split(" | ").Select(page => page.Split("; ").SelectMany(Parse).ToList()).ToList();

            Assert.True(wanted.Count == pages.Count, $"Expected {expected}, found {found}");
            foreach (var (page, words) in wanted.Zip(pages))
            {
                Assert.True(page.Count == words.Count, $"Expected {expected}, found {found}");
                foreach (var (name, x, y) in page)
                {
                    var at = words.FindIndex(word => word.Name == name && Math.Abs(word.X - x) <= Tolerance && Math.Abs(word.Y - y) <= Tolerance);
                    Assert.True(at >= 0, $"Expected {name} at {x},{y} of {expected}, found {found}");
                    words.RemoveAt(at);
                }
            }

            List<(string Name, double X, double Y)> PrintedOn(int page)
            {
                var canvas = new TestRecordingGraphics();
                FragmentPaintHarness.PaintPage(container, canvas, page);

                List<(string Name, double X, double Y)> printed =
                    [.. canvas.WordDrawStringCalls.Select(word => (word.Text.Trim(), word.PaintPoint.X - Margin, word.PaintPoint.Y + word.Size.Height / 2 - Margin))];

                var tints = canvas.Log.OfType<TestRecordingGraphics.DrawRectCall>().Where(call => call.PaintColor is { R: 0xCC, G: 0xFF, B: 0xCC } && call is { Width: > 0.5, Height: > 0.5 }).ToList();
                if (tints.Count > 0) printed.Add(("tint", Math.Max(0, tints.Min(call => call.Y) - Margin), Math.Min(PageHeight, tints.Max(call => call.Y + call.Height) - Margin)));

                return printed;
            }
        }

        private static IEnumerable<(string Name, double X, double Y)> Parse(string item)
        {
            var (name, place) = item.Split(' ') is [var first, var second] ? (first, second) : throw new FormatException(item);
            if (name == "tint")
            {
                var edges = place.Split('-');
                yield return (name, Value(edges[0]), Value(edges[1]));
                yield break;
            }

            var at = place.Split(',');
            var ends = name.Split('-');
            var from = Ordinal(ends[0]);
            for (var ordinal = from; ordinal <= Ordinal(ends[^1]); ordinal++)
                yield return (ends.Length == 1 ? name : $"{ends[0][0]}{ordinal}", Value(at[0]), Value(at[1]) + (ordinal - from) * LineHeight);

            static int Ordinal(string word) => int.TryParse(word[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal) ? ordinal : 0;
        }

        private static double Value(string text) => double.Parse(text, CultureInfo.InvariantCulture);

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}

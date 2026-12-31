using PeachBrackets.Html;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Where the cells of a table stand and end at the foot of a page and of a column. Every document is one Chromium prints with the same words on each page and boxes that end at the same places.
    /// </summary>
    /// <remarks>
    /// css-break-3 section 4.1 has a break between two pieces of content and none before the first of a box: a row one cell of which has no room for what it begins with goes on whole.
    /// css-tables-3 section 6.1 continues the boxes of all cells of a row beside the ones that are longer. The page has 160pt between its margins and so has a column; lines are 20pt high.
    /// </remarks>
    public class TableRowsOverPagesAndColumnsTests
    {
        public static TheoryData<string, string, string[]> Documents => new()
        {
            { "a picture without room beside text", $"{Above(120)}<table><tr><td id='a'>a1<br>a2<td id='b'>{Picture}</table>",
                ["x@24.3", "[a 20 20-70], a1@24.3, a2@44.3, [b 150 20-70]"] },
            { "a picture without room, below the header", $"{Above(100)}<table><thead><tr><td>h<td>k</thead><tr><td id='a'>a1<br>a2<td id='b'>{Picture}</table>",
                ["x@24.3", "h@24.3, [a 20 40-90], a1@44.3, a2@64.3, k@24.3, [b 150 40-90]"] },
            { "a picture without room, in the third row", $"{Above(80)}<table><tr><td>r1<td>q1<tr><td>r2<td>q2<tr><td id='a'>a1<br>a2<td id='b'>{Picture}</table>",
                ["x@24.3, r1@104.3, r2@124.3, q1@104.3, q2@124.3", "[a 20 20-70], a1@24.3, a2@44.3, [b 150 20-70]"] },
            { "too few lines of the text of a cell", $"{Above(140)}<table style='orphans:2;widows:2'><tr><td>a1<br>a2<br>a3<td>b1</table>",
                ["x@24.3", "a1@24.3, a2@44.3, a3@64.3, b1@24.3"] },
            { "a paragraph without room beside text", $"{Above(140)}<table><tr><td><p style='orphans:2'>a1<br>a2</p><td>b1<br>b2<br>b3</table>",
                ["x@24.3", "a1@24.3, a2@44.3, b1@24.3, b2@44.3, b3@64.3"] },
            { "a row longer than a page", $"{Above(100)}<table><tr><td id='a'>{Lines("a", 9)}<td id='b'>{Picture}<p>b1</p></table>",
                ["x@24.3, [a 20 120-300], a1@124.3, a2@144.3, a3@164.3, [b 150 120-300]", "[a 20 -40-140], a4@24.3, a5@44.3, a6@64.3, a7@84.3, a8@104.3, a9@124.3, [b 150 -40-140], b1@24.3"] },
            { "cells that end on the page before and on this one", $"{Above(100)}<table><tr><td id='a'>{Lines("a", 8)}<td id='b'>{Lines("b", 9)}<td id='c'>c1<tr><td id='d'>d</table>",
                ["x@24.3, [a 20 120-300], [b 107 120-300], a1@124.3, b1@124.3, a2@144.3, b2@144.3, a3@164.3, b3@164.3, [c 193 120-180], c1@124.3", "[a 20 -40-140], [b 107 -40-140], a4@24.3, b4@24.3, a5@44.3, b5@44.3, a6@64.3, b6@64.3, a7@84.3, b7@84.3, a8@104.3, b8@104.3, b9@124.3, [d 20 140-160], d@144.3, [c 193 20-140]"] },
            { "a cell that ends a third of a point below the foot", $"{Above(100.3)}<table><tr><td id='a'>{Lines("a", 3)}<td id='b'>{Lines("b", 9)}<tr><td id='d'>d</table>",
                ["x@24.3, [a 20 120.3-180.3], a1@124.6, a2@144.6, a3@164.6, [b 150 120.3-300], b1@124.6, b2@144.6, b3@164.6", "[a 20 20-140], [d 20 140-160], d@144.3, [b 150 -39.7-140], b4@24.3, b5@44.3, b6@64.3, b7@84.3, b8@104.3, b9@124.3"] },
            { "a row all cells of which began above it", $"<table><tr><td id='a' rowspan=2>{Lines("a", 2)}<td id='b' rowspan=2>{Lines("b", 3)}<tr><tr><td id='d'>d<td>e</table>",
                ["[a 20 20-80], a1@24.3, a2@44.3, [d 20 80-100], d@84.3, [b 150 20-80], b1@24.3, b2@44.3, b3@64.3, e@84.3"] },
            { "a row without a cell for any column", $"<table><tr><td>a<td id='s' rowspan=2>{Lines("s", 5)}<tr><tr><td id='c'>c<td>e</table>",
                ["a@24.3, [c 20 120-140], c@124.3, [s 150 20-120], s1@24.3, s2@44.3, s3@64.3, s4@84.3, s5@104.3, e@124.3"] },
            { "spans that end together and begin in turn", $"<table><tr><td>a<td id='s' rowspan=3>s<td>c<tr><td id='t' rowspan=2>t<td id='u'>u<tr><td id='v'>v</table>",
                ["[s 107 20-80], a@24.3, s@24.3, [t 20 40-80], t@44.3, c@24.3, [u 193 40-60], u@44.3, [v 193 60-80], v@64.3"] },
            { "columns: a picture without room beside text", $"<main>{Above(120)}<table><tr><td id='a'>a1<br>a2<td id='b'>{Picture}</table></main>",
                ["x@24.3, [a 160 20-70], [b 220 20-70], a1@24.3, a2@44.3"] },
            { "columns: a picture without room, below the header", $"<main>{Above(100)}<table><thead><tr><td>h<td>k</thead><tr><td id='a'>a1<br>a2<td id='b'>{Picture}</table></main>",
                ["x@24.3, h@24.3, k@24.3, [a 160 40-90], [b 220 40-90], a1@44.3, a2@64.3"] },
            { "columns: a picture without room below a paragraph", $"<main>{Above(120)}<table><tr><td id='a'>{Lines("a", 4)}<td id='b'><p>b1</p>{Picture}<p>b2</p></table></main>",
                ["x@24.3, [a 20 140-180], [b 80 140-180], a1@144.3, b1@144.3, a2@164.3, [a 160 20-90], [b 220 20-90], a3@24.3, a4@44.3, b2@74.3"] },
            { "columns: a row cut above the foot", $"<main>{Above(130)}<table><tr><td id='a'>{Lines("a", 3)}<td id='b'>b1</table></main>",
                ["x@24.3, [a 20 150-180], [b 80 150-180], a1@154.3, b1@154.3, [a 160 20-60], [b 220 20-60], a2@24.3, a3@44.3"] },
            { "columns: a row cut above the footer", $"<main>{Above(110)}<table><tfoot><tr><td id='f'>f</tfoot><tr><td id='a'>{Lines("a", 3)}<td id='b'>b1</table></main>",
                ["x@24.3, [a 20 130-160], [b 80 130-160], a1@134.3, b1@134.3, [f 20 160-180], f@164.3, [a 160 20-60], [b 220 20-60], a2@24.3, a3@44.3, [f 160 60-80], f@64.3"] },
            { "columns: a cell that spans the rows of two", $"<main>{Above(120)}<table><tr><td id='a'>{Lines("a", 3)}<td id='s' rowspan=3>s<tr><td>r2<tr><td>r3</table></main>",
                ["x@24.3, [a 20 140-180], [s 80 140-180], a1@144.3, s@144.3, a2@164.3, [a 160 20-40], [s 220 20-80], a3@24.3, r2@44.3, r3@64.3"] },
            { "columns: cells with spacing", $"<main>{Above(84)}<table style='border-spacing:6pt'><thead><tr><td id='h'>h</thead><tr><td id='a'>{Lines("a", 4)}<td id='b'>b1</table></main>",
                ["x@24.3, [h 26 110-130], h@114.3, [a 26 136-180], [b 83 136-180], a1@140.3, b1@140.3, a2@160.3, [h 166 20-40], h@24.3, [a 166 46-86], [b 223 46-86], a3@50.3, a4@70.3"] }
        };

        [Theory]
        [MemberData(nameof(Documents))]
        public async Task WordsAndCells_AreWhereABrowserPrintsThem(string shape, string body, string[] pages)
        {
            Assert.NotEmpty(shape);
            Assert.Equal(pages, await PagesAsync(body));
        }

        /// <summary>
        /// CSS 2.1 section 17.6.2: a cell has lines on its own edges. In a table whose first row has a cell over two columns the line between these was missing in every row, and the
        /// lines between the rows ran through the cells that span them.
        /// </summary>
        [Theory]
        [InlineData("<tr><td colspan=2>a<td>z<tr><td>b<td rowspan=2>c<td>d<tr><td>e<td>f",
            "- 179-260 64-66, - 20-101 64-66, - 20-260 20-22, - 20-260 42-44, - 20-260 86-88, | 179-181 20-87, | 20-22 21-87, | 258-260 20-87, | 99-101 43-87")]
        [InlineData("<tr><td colspan=3>a<tr><td>b<td colspan=2>c<tr><td colspan=2>d<td>e",
            "- 20-260 20-22, - 20-260 42-44, - 20-260 64-66, - 20-260 86-88, | 179-181 65-87, | 20-22 21-87, | 258-260 20-87, | 99-101 43-65")]
        public async Task LinesBetweenColumns_AreWhereCellsEnd_WhateverTheFirstRowHas(string rows, string expected)
        {
            var (root, _) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><style>@page{size:300pt 200pt;margin:20pt}body{margin:0;font:10pt/20pt Arial}table{border-collapse:collapse;width:240pt;table-layout:fixed}"
                + $"td{{padding:0;border:2pt solid}}</style><table id='t'>{rows}</table>", new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var lines = LayoutHarness.FindById(root, "t")!.CollapsedBorderSegments!
                .Select(line => FormattableString.Invariant($"{(line.IsHorizontal ? "-" : "|")} {line.Rect.X:0}-{line.Rect.Right:0} {line.Rect.Y:0}-{line.Rect.Bottom:0}"));

            Assert.Equal(expected, string.Join(", ", lines.Order(StringComparer.Ordinal)));
        }

        /// <summary>
        /// CSS 2.1 appendix E: the lines of a table with collapsed borders are above the backgrounds of all its cells. Those of the header and the footer were drawn with these groups, and
        /// a coloured row beside them covered the half that is over it.
        /// </summary>
        [Fact]
        public async Task LinesOfHeaderAndFooter_AreAboveTheBackgroundsOfTheRowsBesideThem()
        {
            var (root, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><style>@page{size:300pt 200pt;margin:20pt}body{margin:0}table{border-collapse:collapse}td{background:#def}thead{border-bottom:4pt solid red}"
                + "tfoot{border-top:4pt solid lime}</style><table id='t'><thead><tr><td>h</thead><tr><td>a<tfoot><tr><td>f</table>", new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);
            var canvas = new TestRecordingGraphics();

            FragmentPaintHarness.PaintBox(container, LayoutHarness.FindById(root, "t")!, canvas);

            var lines = canvas.Log.OfType<TestRecordingGraphics.DrawPolygonCall>().ToList();
            Assert.Equal([PaintColor.FromArgb(255, 0, 0), PaintColor.FromArgb(0, 255, 0)], lines.Select(line => line.PaintColor));
            Assert.Equal(3, canvas.Log.OfType<TestRecordingGraphics.DrawRectCall>().Count());
            Assert.True(canvas.Log.FindLastIndex(call => call is TestRecordingGraphics.DrawRectCall) < canvas.Log.IndexOf(lines[0]));
        }

        private const string Picture = "<svg style='display:block;width:20pt;height:50pt'></svg>";

        private static string Above(double height) => FormattableString.Invariant($"<div style='height:{height}pt'>x</div>");

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static async Task<string[]> PagesAsync(string body)
        {
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><style>@page{size:300pt 200pt;margin:20pt}body{margin:0;font:10pt/20pt Arial;orphans:1;widows:1}main{columns:2;column-gap:20pt;column-fill:auto}p{margin:0}"
                + "table{border-spacing:0;width:100%;table-layout:fixed}td{padding:0;vertical-align:top}</style>" + body,
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);
            return [.. container.FragmentTree!.Fragmentainers.Select(page => PlacesOn(page.Root))];
        }

        private static string PlacesOn(BoxFragment page) =>
            string.Join(", ", All(page).SelectMany(EntriesOf).OrderBy(entry => Math.Floor(entry.X / 140)).ThenBy(entry => entry.Y).ThenBy(entry => entry.X).Select(entry => entry.Text));

        private static IEnumerable<(double X, double Y, string Text)> EntriesOf(BoxFragment fragment)
        {
            if (fragment.Box.HtmlTag?.TryGetAttribute("id") is { Length: > 0 } id)
                yield return (fragment.Rect.X, fragment.Rect.Y, FormattableString.Invariant($"[{id} {fragment.Rect.X:0} {fragment.Rect.Y:0.#}-{fragment.Rect.Bottom:0.#}]"));

            foreach (var word in fragment.Words)
            {
                if (word.Word.Text?.Trim() is { Length: > 0 } text) yield return (word.Rect.X, word.Rect.Y, FormattableString.Invariant($"{text}@{word.Rect.Y:0.#}"));
            }
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

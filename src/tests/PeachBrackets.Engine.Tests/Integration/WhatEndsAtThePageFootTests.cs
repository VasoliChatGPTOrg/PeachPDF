using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What stands at the foot of a page and what goes to the next one: rows with the frame and the space around them, a row that is not to be broken, a line with an index, a blank line,
    /// and a heading that begins its page (<see href="https://www.w3.org/TR/css-break-3/#break-between">css-break-3 section 3.1</see>,
    /// <see href="https://www.w3.org/TR/css-break-3/#break-within">3.2</see>, <see href="https://www.w3.org/TR/css-break-3/#unforced-breaks">4.4</see>,
    /// <see href="https://www.w3.org/TR/css-tables-3/#fragmentation">css-tables-3 section 6</see>).
    /// </summary>
    /// <remarks>
    /// The pages are those Chromium prints with the same font: every word with the top of its letters. They have 160pt between their margins and lines of 20pt. The caption and header above a
    /// row that is not to be broken differ: Chromium leaves them alone at the foot.
    /// </remarks>
    public class WhatEndsAtThePageFootTests
    {
        public static TheoryData<string, string, string[]> Documents => new()
        {
            { "the last row of a table in a framed box",
                $"{Above(74)}<div style='border: 3pt solid; padding: 3pt'><table>{Rows(4)}</table></div><p>z</p>",
                ["x@24, r1@104, r2@124, r3@144", "r4@24, z@50"] },
            { "the last row of a table with a frame", $"{Above(77)}<table style='border: 3pt solid'>{Rows(4)}</table><p>z</p>", ["x@24, r1@104, r2@124, r3@144", "r4@24, z@47"] },
            { "the last row of a framed table that repeats its header",
                $"{Above(57)}<table style='border: 3pt solid'><thead><tr><th>h</th></tr></thead>{Rows(4)}</table><p>z</p>",
                ["x@24, h@84, r1@104, r2@124, r3@144", "h@24, r4@44, z@67"] },
            { "the space between two rows", $"{Above(80)}<table style='border-spacing: 6pt'>{Rows(4)}</table>", ["x@24, r1@110, r2@136, r3@162", "r4@24"] },
            { "the space below the last row", $"{Above(80)}<table style='border-spacing: 6pt'>{Rows(3)}</table><p>z</p>", ["x@24, r1@110, r2@136, r3@162", "z@24"] },
            { "a first row that is not to be broken", $"{Above(100)}<h2>H</h2><table>{RowsNotBroken}{Rows(5)}</table>",
                ["x@24", "H@24, a1@44, b1@44, a2@64, a3@84, c1@104, r1@124, r2@144, r3@164", "r4@24, r5@44"] },
            { "a first row that is not to be broken, with caption and header",
                $"{Above(80)}<table><caption>k</caption><thead><tr><th>h</th></tr></thead>{RowsNotBroken}{Rows(5)}</table>",
                ["x@24", "k@24, h@44, a1@64, b1@64, a2@84, a3@104, c1@124, r1@144, r2@164", "h@24, r3@44, r4@64, r5@84"] },
            { "a header with its text in the middle",
                $"{Above(120)}<h2>H</h2><table><thead><tr><th>h1<br>h2<br>h3</th><th style='vertical-align: middle'>m</th></tr></thead>{Rows(2)}</table>",
                ["x@24", "H@24, h1@44, h2@64, m@64, h3@84, r1@104, r2@124"] },
            { "a row that ends a third of a point below the foot",
                $"{Above(100.3)}<table><tr><td>a1<br>a2<br>a3</td><td style='vertical-align: middle'>m</td><td style='vertical-align: bottom'>b</td></tr></table><p>z</p>",
                ["x@24, a1@125, m@144, a2@145, b@164, a3@165", "z@24"] },
            { "a paragraph that begins with a blank line", $"{Above(130)}<h2>H</h2><p><br>a1<br>a2</p>", ["x@24", "H@24, a1@64, a2@84"] },
            { "a line with an index that has room", $"{Above(146)}{LineWithAnIndex}", ["x@24, a1@166, a2@166, s@172", "b1@20"] },
            { "a line with an index that reaches over the foot", $"{Above(148)}{LineWithAnIndex}", ["x@24", "a1@20, a2@20, s@26, b1@34"] },
            { "a block that is not to be broken, below the heading that begins the page",
                "<p>o</p><h2 style='break-before: page; margin-top: 10pt'>H</h2><div style='height: 138pt; break-inside: avoid'>a</div><p>z</p>",
                ["o@24", "H@34, a@54", "z@32"] },
            { "a table that is not to be broken, below the heading that begins the page",
                $"<p>o</p><h2 style='break-before: page; margin-top: 10pt'>H</h2><table style='break-inside: avoid; line-height: 23pt'>{Rows(6)}</table><p>z</p>",
                ["o@24", "H@34, r1@56, r2@79, r3@102, r4@125, r5@148", "r6@26, z@47"] },
            { "a block that cannot be broken, below the heading that begins the page",
                "<p>o</p><h2 style='break-before: page; margin-top: 10pt'>H</h2><svg style='display: block; width: 50pt; height: 138pt'></svg><p>z</p>",
                ["o@24", "H@34", "z@162"] }
        };

        [Theory]
        [MemberData(nameof(Documents))]
        public async Task Pages_HoldWhatABrowserPrintsOnThem(string shape, string body, string[] pages)
        {
            Assert.NotEmpty(shape);

            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 200pt; margin: 20pt } body { margin: 0; font: 10pt/20pt Arial; orphans: 1; widows: 1 } "
                + "p, h2 { margin: 0 } h2 { font: 10pt/20pt Arial; break-after: avoid } table { border-spacing: 0 } "
                + $"td, th {{ padding: 0; font-weight: normal; text-align: left; vertical-align: top }}</style></head><body>{body}</body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            Assert.Equal(pages, container.FragmentTree!.Fragmentainers.Select(page => WordsOf(page.Root)));
        }

        private const string RowsNotBroken = "<tr style='break-inside: avoid'><td>a1<br>a2<br>a3</td><td>b1</td></tr><tr><td>c1</td></tr>";

        private const string LineWithAnIndex = "<p style='line-height: 12pt'>a1 <sub style='font-size: 70%; line-height: 1'>s</sub> a2<br>b1</p>";

        private static string Above(double height) => $"<div style='height: {height}pt'>x</div>";

        private static string Rows(int count) => string.Concat(Enumerable.Range(1, count).Select(row => $"<tr><td>r{row}</td></tr>"));

        private static string WordsOf(BoxFragment page) => string.Join(", ", All(page).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
            .OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X).Select(word => $"{word.Word.Text!.Trim()}@{Math.Round(word.Rect.Y)}"));

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

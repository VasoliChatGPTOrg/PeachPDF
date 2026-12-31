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
    /// Rows of flex and grid items over pages when the items hold tables and code: what begins and ends a page, what stands below the row, and how wide the items are
    /// (<see href="https://www.w3.org/TR/css-break-3/#break-between">css-break-3 section 3.1</see>, <see href="https://www.w3.org/TR/css-break-3/#unforced-breaks">4.4</see>,
    /// <see href="https://www.w3.org/TR/css-flexbox-1/#pagination">css-flexbox-1 section 10</see>, <see href="https://www.w3.org/TR/css-flexbox-1/#min-size-auto">4.5</see>).
    /// </summary>
    /// <remarks>
    /// The pages are those Chromium prints with the same font: every word with the top of its letters. They have 160pt between their margins and lines of 20pt. Two things differ: a row of a
    /// table that a page can hold is not cut, and a margin that reaches over the foot of a page ends there (Chromium carries the rest of it on out of an item and a cell).
    /// </remarks>
    public class RowsOfItemsOverPagesTests
    {
        private const string Style = "@page { size: 300pt 200pt; margin: 20pt } body { margin: 0; font: 10pt/20pt Arial; orphans: 1; widows: 1 } p, h2, ul, pre { margin: 0 } pre { font: inherit } "
            + "h2 { font: 10pt/20pt Arial; break-after: avoid } table { border-spacing: 0 } td, th, caption { padding: 0; font-weight: normal; text-align: left; vertical-align: top } "
            + ".f { display: flex; gap: 8pt } .f > div { flex: 1 } .g { display: grid; grid-template-columns: 1fr 1fr } .c { display: flex; flex-direction: column }";

        public static TheoryData<string, string, string[]> Documents => new()
        {
            // The table is itself the item, and its last edge reaches over the foot of the page. The layout of each of these did not end.
            {
                "a table as an item, with room below its only row that reaches over the foot",
                "<div style='height: 110pt'>x</div><div class='f'><div>a1<br>a2<br>a3</div><table><tr><td style='padding-bottom:16pt'>r1</td></tr></table></div><p>z</p>",
                ["x@24, a1@134, r1@134, a2@154", "a3@24, z@44"]
            },
            {
                "a table as an item, with a border that reaches over the foot",
                "<div style='height: 140pt'>x</div><div class='f'><div>a1<br>a2</div><table style='border-bottom:12pt solid'><tr><td>r1</td></tr></table></div><p>z</p>",
                ["x@24, a1@164, r1@164", "a2@24, z@44"]
            },
            {
                "the top margin of a table in an item that begins the page",
                "<div style='height: 160pt'>x</div><div class='f'><div><table style='margin: 6pt 0'><tr><td>r1</td></tr><tr><td>r2</td></tr></table></div><div>y</div></div><p>z</p>",
                ["x@24", "y@24, r1@30, r2@50, z@76"]
            },
            {
                "the top margin of a paragraph in a grid item that begins the page",
                "<div style='height: 160pt'>x</div><div class='g'><div><p style='margin: 6pt 0'>k</p></div><div>y</div></div><p>z</p>",
                ["x@24", "y@24, k@30, z@56"]
            },
            {
                "a table whose first row has no room with its header",
                "<div style='height: 132pt'>x</div><div class='f'><div><table><thead><tr><th>h</th></tr></thead><tr><td>r1<br>r2</td></tr><tr><td>r3<br>r4</td></tr></table></div><div>y</div></div><p>z</p>",
                ["x@24", "h@24, y@24, r1@44, r2@64, r3@84, r4@104, z@124"]
            },
            {
                "the second row of a grid whose table has no room for its first row with the header",
                "<div style='height: 110pt'>x</div><div class='g'><div>v1</div><div>v2</div><div><table><thead><tr><th>h</th></tr></thead><tr><td>r1<br>r2</td></tr><tr><td>r3<br>r4</td></tr></table></div><div>y</div></div><p>z</p>",
                ["x@24, v1@134, v2@134", "h@24, y@24, r1@44, r2@64, r3@84, r4@104, z@124"]
            },
            {
                "a table in a grid whose first row is not to be broken",
                "<div style='height: 120pt'>x</div><div class='g'><div><table><tr style='break-inside: avoid'><td>r1<br>r2<br>r3</td></tr><tr><td>s1</td></tr><tr><td>s2</td></tr></table></div><div>y</div></div><p>z</p>",
                ["x@24", "r1@24, y@24, r2@44, r3@64, s1@84, s2@104, z@124"]
            },
            {
                "what stands below a table over three pages",
                "<div style='height: 92pt'>x</div><div class='f'><div><table><tr><td>r1<br>r2</td></tr><tr><td>r3<br>r4</td></tr><tr><td>r5<br>r6</td></tr><tr><td>r7<br>r8</td></tr><tr><td>r9<br>r10</td></tr><tr><td>r11<br>r12</td></tr></table></div><div>y</div></div><p>z</p>",
                ["x@24, r1@116, y@116, r2@136, r3@156", "r4@24, r5@44, r6@64, r7@84, r8@104, r9@124, r10@144, r11@164", "r12@24, z@44"]
            },
            {
                "the grid row below a table over four pages",
                "<div style='height: 126pt'>x</div><div class='g'><div><table><tr><td>r1<br>r2</td></tr><tr><td>r3<br>r4</td></tr><tr><td>r5<br>r6</td></tr><tr><td>r7<br>r8</td></tr><tr><td>r9<br>r10</td></tr><tr><td>r11<br>r12</td></tr><tr><td>r13<br>r14</td></tr><tr><td>r15<br>r16</td></tr><tr><td>r17<br>r18</td></tr></table></div><div>y</div><div>v1</div><div>v2</div></div><p>z</p>",
                ["x@24, r1@150, y@150", "r2@24, r3@44, r4@64, r5@84, r6@104, r7@124, r8@144, r9@164", "r10@24, r11@44, r12@64, r13@84, r14@104, r15@124, r16@144, r17@164", "r18@24, v1@44, v2@44, z@64"]
            },
            {
                "what stands below a column of items with a table over three pages",
                "<div style='height: 100pt'>x</div><div class='c'><div><table><tr><td>r1<br>r2</td></tr><tr><td>r3<br>r4</td></tr><tr><td>r5<br>r6</td></tr><tr><td>r7<br>r8</td></tr><tr><td>r9<br>r10</td></tr><tr><td>r11<br>r12</td></tr></table></div></div><p>z</p>",
                ["x@24, r1@124, r2@144, r3@164", "r4@24, r5@44, r6@64, r7@84, r8@104, r9@124, r10@144, r11@164", "r12@24, z@44"]
            },
            {
                "the heading of a row longer than a page",
                "<div style='height: 130pt'>x</div><h2>H</h2><div class='f'><div><p>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7<br>b8<br>b9<br>b10</p></div><div><table><tr style='break-inside: avoid'><td>r1<br>r2</td></tr></table></div></div>",
                ["x@24", "H@24, b1@44, r1@44, b2@64, r2@64, b3@84, b4@104, b5@124, b6@144, b7@164", "b8@24, b9@44, b10@64"]
            },
            {
                "a table in an item whose last margin reaches over the foot",
                "<div style='height: 118pt'>x</div><div class='f'><div>i</div><div><table style='margin-bottom: 12pt'><tr><td>r1</td></tr><tr><td>r2</td></tr></table></div></div><p>z</p>",
                ["x@24, i@142, r1@142, r2@162", "z@34"]
            },
            {
                "a block of its own whose last margin reaches over the foot",
                "<div style='height: 134pt'>x</div><div style='display: flow-root'><p style='margin-bottom: 12pt'>k</p></div><p>z</p>",
                ["x@24, k@158", "z@24"]
            },
            {
                "a cell whose last margin reaches over the foot",
                "<div style='height: 134pt'>x</div><table><tr><td><p style='margin-bottom: 12pt'>k</p></td></tr></table><p>z</p>",
                ["x@24, k@158", "z@24"]
            },
            {
                "a block that is not to be broken, longer than a page, with rows in rows",
                "<div style='height: 130pt'>x</div><div style='break-inside: avoid'><p>o</p><div class='f'><div>i</div><div><table><tr><td>r1</td></tr><tr><td>r2</td></tr><tr><td>r3</td></tr><tr><td>r4</td></tr><tr><td>r5</td></tr></table><div class='f'><div>j</div><div><h2>H</h2><div style='break-inside: avoid'>s1<br>s2</div><p>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7<br>b8<br>b9<br>b10<br>b11<br>b12</p></div></div></div></div></div><p>z</p>",
                ["x@24", "o@24, i@44, r1@44, r2@64, r3@84, r4@104, r5@124", "j@24, H@24, s1@44, s2@64, b1@84, b2@104, b3@124, b4@144, b5@164", "b6@24, b7@44, b8@64, b9@84, b10@104, b11@124, b12@144, z@164"]
            }
        };

        [Theory]
        [MemberData(nameof(Documents))]
        public async Task Pages_HoldWhatABrowserPrintsOnThem(string shape, string body, string[] pages)
        {
            Assert.NotEmpty(shape);

            Assert.Equal(pages, (await PagesOf(body)).Select(page => string.Join(", ", page.OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X)
                .Select(word => $"{word.Word.Text!.Trim()}@{Math.Round(word.Rect.Y)}"))));
        }

        /// <summary>
        /// An item is as wide as the longest line it cannot break, not as its longest word: text beside it stood under the end of the line.
        /// </summary>
        [Theory]
        [InlineData("<div><pre>w1 w2 w3 w4 w5 w6 w7 w8 w9 w10 w11</pre></div>", 206.8)]
        [InlineData("<div><p style='white-space: nowrap'>w1 w2 <b>w3</b> w4 w5 w6 w7 w8 w9 w10 w11</p></div>", 207.2)]
        [InlineData("<div><table><caption>k</caption><tr><td>w1w1w1w1w1</td><td>w2w2w2w2w2</td><td>w3w3w3w3w3</td></tr></table></div>", 219.7)]
        public async Task TextBesideAnItemThatCannotBeNarrower_BeginsWhereTheItemEnds(string item, double begins)
        {
            var page = Assert.Single(await PagesOf($"<div class='f'>{item}<div>y1 y2 y3 y4 y5 y6 y7 y8 y9</div></div>"));

            Assert.Equal(begins, page.Single(word => word.Word.Text!.Trim() is "y1").Rect.X, 0.1);
        }

        private static async Task<List<List<TextFragment>>> PagesOf(string body)
        {
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                $"<!DOCTYPE html><html><head><meta charset='utf-8'><style>{Style}</style></head><body>{body}</body></html>", new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 }).ToList())];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

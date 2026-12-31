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
    /// Floated pictures among text, as a book has them: what stands beside a picture, what is below it, and what goes to the next page with it
    /// (<see href="https://www.w3.org/TR/CSS21/visuren.html#floats">CSS 2.1 section 9.5</see>, <see href="https://www.w3.org/TR/css-text-3/#text-indent-property">css-text-3 section 7.1</see>,
    /// <see href="https://www.w3.org/TR/css-break-3/#break-margins">css-break-3 section 5.2</see>, <see href="https://www.w3.org/TR/css-break-3/#break-between">section 3.1</see>).
    /// </summary>
    /// <remarks>
    /// The expected lines are those Chromium prints with the same font: the first and the last word of a line, and where it begins. The page has 160pt between its margins and lines of
    /// 20pt. The last row differs: Chromium leaves the last line of the paragraph alone on the next page, which <c>widows</c> (2) does not allow.
    /// </remarks>
    public class PagesWithPicturesInTheTextTests
    {
        public static TheoryData<string, string, string[]> Documents => new()
        {
            { "balanced columns are as high as the picture in them needs, and no higher",
                $"<div style='line-height: 12pt; width: 280pt; columns: 2; column-gap: 20pt'>{Words(7, "p")}{Picture("left", 90, 90)}{Words(42)}</div>",
                ["p1-w36@20, w3-w38@20, w11-w40@20, w17-w42@20, w23-w28@20, w29-w34@20"] },
            { "a word between a left and a right picture that begin on the same line",
                $"<div style='width: 130pt'>{Words(10, "p")} {Picture("left", 90, 60)}{Picture("right", 30, 20)} {Words(6)}</div>",
                ["p1-p9@20, p10-w1@110, w2-w3@110, w4-w6@20"] },
            { "pictures inside a word",
                $"<div style='width: 130pt'>{Words(7, "p")}{Picture("left", 90, 60)}{Picture("right", 30, 20)}{Words(9)}</div>",
                ["p1-w2@20, w3-w4@110, w5-w6@110, w7-w9@20"] },
            { "a line that reaches into a picture beginning lower",
                $"<div style='width: 100pt'>{Picture("right", 30, 30)}{Picture("right", 80, 40)}{Words(12)}</div>",
                ["w1-w4@20, w5@20, w6@20, w7@20, w8-w12@20"] },
            { "the same on the left",
                $"<div style='width: 120pt'>{Picture("left", 30, 30)}{Picture("left", 100, 40)}{Words(12)}</div>",
                ["w1-w5@50, w6@120, w7@120, w8@120, w9-w12@20"] },
            { "a picture without room at the top of the line it is in, because of an earlier one",
                $"<div style='width: 160pt'>{Picture("left", 40, 60)}{Picture("right", 50, 10)}a1 {Picture("right", 70, 40)} {Words(14)}</div>",
                ["a1-w3@60, w4-w6@60, w7-w9@60, w10-w14@20"] },
            { "a picture below the line it is in",
                $"<div style='width: 160pt'>{Picture("right", 60, 50)}{Words(8, "a")} {Picture("right", 110, 40)} {Words(14)}</div>",
                ["a1-a7@20, a8-w5@20, w6-w8@20, w9-w10@20, w11-w12@20, w13-w14@20"] },
            { "only the margin of the caption of a floated figure is over the foot of the page",
                $"<div style='height: 80pt'>x</div><div>y1 y2 <span style='float: right; width: 100pt'><svg style='display: block; width: 100%; height: 60pt'></svg><span style='display: block; margin: 6pt 0; line-height: 9pt'>c1</span></span> {Words(70)}</div>",
                ["x@20, y1-w8@20, w9-w16@20, w17-w23@20, w24-c1@20", "w31-w42@20, w43-w54@20, w55-w66@20, w67-w70@20"] },
            { "a heading that travels with a list from beside a picture",
                $"<div style='height: 72pt'>x</div><p>{Picture("left", 60, 75)}t1<br>t2<br>t3</p><h2>H1 H2</h2><ul style='margin-top: 10pt'><li>{Words(30)}</li></ul>",
                ["x@20, t1@80, t2@80, t3@80", "H1-H2@20, w1-w13@50, w14-w24@50, w25-w30@50"] },
            { "a heading that travels with a table from beside a picture",
                $"<div style='height: 64pt'>x</div><p>{Picture("left", 60, 75)}t1<br>t2<br>t3</p><h2>H1 H2</h2><table><tr><td>{Words(30)}</td></tr></table>",
                ["x@20, t1@80, t2@80, t3@80", "H1-H2@20, w1-w14@20, w15-w26@20, w27-w30@20"] },
            { "a heading, a floated picture and a paragraph",
                $"<div style='height: 120pt'>x</div><h2>H1 H2</h2>{Picture("left", 60, 50)}<p>t1<br>t2<br>t3<br>t4</p>",
                ["x@20", "H1-H2@20, t1@80, t2@80, t3@80, t4@20"] },
            { "a heading of which only the line spacing is over the foot of the page",
                $"<div style='height: 122pt'>x</div><h2 style='font: 10pt/40pt Arial'>H1 H2</h2><p>t1<br>t2<br>t3<br>t4</p>",
                ["x@20", "H1-H2@20, t1@20, t2@20, t3@20, t4@20"] },
            { "an indented paragraph in a grid that begins at the top of a page",
                $"<div style='display: grid'><p style='height: 160pt'>x</p><p>{Words(40)}</p></div>",
                ["x@40", "w1-w13@40, w14-w25@20, w26-w37@20, w38-w40@20"] },
            { "the last lines of a paragraph beside a picture",
                $"<div style='height: 80pt'>x</div><p>{Picture("right", 100, 75)}{Words(35)}</p>",
                ["x@20, w1-w10@20, w11-w17@20", "w18-w29@20, w30-w35@20"] }
        };

        [Theory]
        [MemberData(nameof(Documents))]
        public async Task Lines_AreThoseABrowserPrints(string shape, string body, string[] pages)
        {
            var indent = shape.StartsWith("an indented", StringComparison.Ordinal) ? "p { text-indent: 20pt }" : "";
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 200pt; margin: 20pt } body { margin: 0; font: 10pt/20pt Arial } p, h2, ul { margin: 0 } "
                + $"h2 {{ font: 10pt/20pt Arial; break-after: avoid }} table {{ border-spacing: 0 }} td {{ padding: 0 }} {indent}</style></head><body>{body}</body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            Assert.Equal(pages, container.FragmentTree!.Fragmentainers.Select(page => LinesOf(page.Root)));
        }

        private static string LinesOf(BoxFragment page) => string.Join(", ", All(page).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
            .GroupBy(word => Math.Round(word.Rect.Y / 4)).OrderBy(line => line.Key).Select(line => line.OrderBy(word => word.Rect.X).ToList())
            .Select(line => (line.Count > 1 ? $"{line[0].Word.Text!.Trim()}-{line[^1].Word.Text!.Trim()}" : line[0].Word.Text!.Trim()) + $"@{Math.Round(line[0].Rect.X)}"));

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);

        private static string Words(int count, string name = "w") => string.Join(" ", Enumerable.Range(1, count).Select(word => name + word));

        private static string Picture(string side, int width, int height) => $"<svg style='float: {side}; width: {width}pt; height: {height}pt'></svg>";
    }
}

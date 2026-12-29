using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachBrackets.Html.Paint;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The notes at the foot of a page take their room from the text (css-gcpm-3 §2.7), and a box that goes on to the next page ends above them too: its background
    /// and its borders had gone on to the edge of the page, behind the notes. A table row with no room above them for its first line begins on the next page.
    /// </summary>
    public class BoxesAboveTheNotesTests
    {
        private const string Lines = "one two three four five six seven eight nine ten eleven twelve ";

        private static async Task<(CssBox Root, HtmlContainerInt Container)> LayoutAsync(string css, string body) =>
            await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 240pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/13pt Arial } p { margin: 0 0 6pt; orphans: 1; widows: 1 } .fn { float: footnote; font-size: 8pt } " +
                "table { border-collapse: collapse; width: 100% } td { border: 1pt solid #000; padding: 3pt } " + css + "</style></head><body>" + body + "</body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

        private static string Paragraphs(int count) =>
            string.Concat(Enumerable.Range(1, count).Select(i => $"<p>{Lines}<span class='fn'>note {i.ToString(CultureInfo.InvariantCulture)}</span></p>"));

        private static string Rows(int count, bool notes = true) =>
            string.Concat(Enumerable.Range(1, count).Select(i => $"<tr id='r{i}'><td>row</td><td>{Lines}{(notes ? $"<span class='fn'>note {i}</span>" : "")}</td></tr>"));

        private static BoxFragment? FragmentOf(BoxFragment fragment, CssBox box) =>
            fragment.Box == box ? fragment : fragment.Children.Select(child => FragmentOf(child, box)).FirstOrDefault(found => found is not null);

        private static double TopOfTheNotes(HtmlContainerInt container, FragmentainerFragment page) =>
            container.PageBottomOf(page.SlotIndex) - page.LocalOriginY - container.TotalBandEndReservationFor(page.SlotIndex);

        [Theory]
        [InlineData("")]
        [InlineData("border-radius: 4pt")]
        [InlineData("box-decoration-break: clone")]
        [InlineData("background: linear-gradient(#eee, #ccc)")]
        public async Task ABoxThatGoesOn_EndsAboveThem(string style)
        {
            var (root, container) = await LayoutAsync("", $"<div id='b' style='border: 1pt solid #000; background: #eee; {style}'>{Paragraphs(12)}</div>");
            var box = LayoutHarness.FindById(root, "b")!;
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.True(pages.Count >= 3, "the box has to go over several pages, or this asserts nothing");

            foreach (var page in pages.SkipLast(1))
            {
                Assert.True(container.TotalBandEndReservationFor(page.SlotIndex) > 10);
                var painted = BoxDecorationGeometry.For(box, Assert.Single(FragmentOf(page.Root, box)!.Lines)).ClipRect;
                Assert.Equal(TopOfTheNotes(container, page), painted.Bottom, 2);
            }

            // The end of the box is its own.
            var last = BoxDecorationGeometry.For(box, Assert.Single(FragmentOf(pages[^1].Root, box)!.Lines)).DecorationRect;
            Assert.Equal(box.ActualBottom, last.Bottom + pages[^1].LocalOriginY, 2);
        }

        // It is placed over the page, not in the room the text has.
        [Fact]
        public async Task AnAbsoluteBox_IsNotCut()
        {
            var (root, container) = await LayoutAsync("", $"<div id='b' style='position: absolute; top: 0; left: 0; width: 5pt; height: 300pt; background: #eee'></div>{Paragraphs(6)}");
            var box = LayoutHarness.FindById(root, "b")!;
            var page = container.FragmentTree!.Fragmentainers[0];
            Assert.True(container.TotalBandEndReservationFor(0) > 10);

            var line = Assert.Single(FragmentOf(page.Root, box)!.Lines);
            Assert.Null(line.Slice.CutAt);
            Assert.False(BoxDecorationGeometry.For(box, line).NeedsClip);
        }

        [Theory]
        [InlineData("")]
        [InlineData("table { border-collapse: separate; border-spacing: 2pt }")]
        [InlineData("td { padding: 8pt 3pt }")]
        [InlineData("tr { break-inside: avoid }")]
        public async Task NoRowBeginsAboveThemWithoutText(string css)
        {
            var (root, container) = await LayoutAsync(css, $"<table>{Rows(12)}</table>");
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.True(pages.Count >= 3, "the table has to go over several pages, or this asserts nothing");

            for (var i = 1; i <= 12; i++)
            {
                var row = LayoutHarness.FindById(root, $"r{i}")!;
                var slot = container.SlotStartingAt(row.Location.Y);
                var notes = container.PageBottomOf(slot) - container.TotalBandEndReservationFor(slot);
                var words = row.Boxes.SelectMany(cell => cell.LineBoxes).SelectMany(line => line.Words).Where(word => !word.IsSpaces).ToList();
                Assert.True(words.Min(word => word.Bottom) <= notes + 0.5, $"row {i} begins at {row.Location.Y}, its first line ends at {words.Min(word => word.Bottom)} and the notes begin at {notes}");
                if (css.Contains("avoid")) Assert.True(words.Max(word => word.Bottom) <= notes + 0.5, $"row {i} is cut");
            }
        }

        [Fact]
        public async Task TheLinesOfARowThatGoesOn_EndAboveThem()
        {
            var (root, container) = await LayoutAsync("", $"<table id='t'><tr><td>row</td><td>{Paragraphs(12)}</td></tr></table>");
            var table = LayoutHarness.FindById(root, "t")!;
            var page = container.FragmentTree!.Fragmentainers[0];
            Assert.Contains(table.CollapsedBorderSegments!, line => !line.IsHorizontal && line.Rect.Bottom > container.PageBottomOf(0) - 1);

            var cut = FragmentOf(page.Root, table)!.Lines[0].Slice.CutAt;
            Assert.NotNull(cut);
            Assert.Equal(TopOfTheNotes(container, page), cut.Value, 2);
        }

        // The footer stood at the foot of the page, on the notes. A page laid out again for its notes kept the copies of the first attempt, whose lines were drawn.
        [Theory]
        [InlineData("")]
        [InlineData("<p>a paragraph</p>")]
        public async Task ARepeatedFooter_StandsAboveThem_Once(string before)
        {
            const string groups = "<thead><tr><td>head</td><td>head</td></tr></thead><tfoot><tr><td>foot</td><td>foot</td></tr></tfoot>";
            var tall = $"<tr><td>row</td><td>{string.Concat(Enumerable.Repeat(Lines, 8))}<span class='fn'>note a</span>{string.Concat(Enumerable.Repeat(Lines, 8))}<span class='fn'>note b</span></td></tr>";
            foreach (var rows in new[] { Rows(12), tall, Rows(5) + tall })
            {
                var (root, container) = await LayoutAsync("", $"{before}<table id='t'>{groups}{rows}</table>");
                var copies = LayoutHarness.FindById(root, "t")!.Boxes.OfType<CssProxyBox>().ToList();
                var pages = container.FragmentTree!.Fragmentainers;
                Assert.True(pages.Count >= 3, "the table has to go over several pages, or this asserts nothing");

                foreach (var page in pages)
                {
                    var here = copies.Where(copy => container.SlotStartingAt(copy.Location.Y) == page.SlotIndex).ToList();
                    Assert.Equal(2, here.Count);
                    Assert.All(here, copy => Assert.True(copy.ActualBottom <= container.PageBottomOf(page.SlotIndex) - container.TotalBandEndReservationFor(page.SlotIndex) + 0.5,
                        $"page {page.SlotIndex + 1}: a repeated group ends at {copy.ActualBottom}"));
                }
            }
        }

        // A float is laid out whole by the pass of its first page, when the notes of the pages behind are not known yet, and among inline content its lines
        // were held against the whole page.
        [Theory]
        [InlineData("<div style='float: left; width: 40%'>{plain}</div>{notes}", 50)]
        [InlineData("<div style='float: left; width: 40%'>{notes}</div>{plain}", 50)]
        [InlineData("<div style='float: left; width: 100%'>{notes}</div>", 24)]
        [InlineData("<div style='float: left; width: 45%'>{plain}</div>{inline}", 50)]
        [InlineData("<div style='float: left; width: 100%'><table>{rows}</table></div>", 24)]
        public async Task TheTextOfALongFloat_EndsAboveThem(string body, int most)
        {
            var plain = string.Concat(Enumerable.Repeat($"<p>{Lines}</p>", 12));
            var inline = string.Concat(Enumerable.Range(1, 12).Select(i => $"{Lines}<span class='fn'>note {i}</span>"));
            var (root, container) = await LayoutAsync("", body.Replace("{plain}", plain).Replace("{notes}", Paragraphs(12)).Replace("{inline}", inline).Replace("{rows}", Rows(12)));
            var pages = container.FragmentTree!.Fragmentainers;
            Assert.True(pages.Count >= 3, "the float has to go over several pages, or this asserts nothing");
            Assert.InRange(container.FootnotePassReruns, 1, most);

            var words = 0;
            foreach (var page in pages)
            {
                Assert.All(WordsUnder(page.Root), word => Assert.True(word.Rect.Bottom <= TopOfTheNotes(container, page) + 0.5,
                    $"page {page.SlotIndex + 1}: '{word.Word.Text}' ends at {word.Rect.Bottom}, the notes begin at {TopOfTheNotes(container, page)}"));
                words += WordsUnder(page.Root).Count(word => word.Word.Text is "one");
            }

            Assert.Equal(body.Contains("}</div>{") ? 24 : 12, words);
        }

        private static IEnumerable<TextFragment> WordsUnder(BoxFragment fragment) => fragment.Words.Concat(fragment.Children.SelectMany(WordsUnder));

        // The line above the first row of a page is centred on the edge of the page, so half of it was at the foot of the page before.
        [Fact]
        public async Task TheLineAboveTheFirstRowOfAPage_IsOnThatPage()
        {
            var (root, container) = await LayoutAsync("", $"<table id='t'>{Rows(12, notes: false)}</table>");
            var lines = LayoutHarness.FindById(root, "t")!.CollapsedBorderSegments!.Where(line => line.IsHorizontal).ToList();
            Assert.True(container.FragmentTree!.Fragmentainers.Count >= 2);

            var top = container.PageTopOf(1);
            Assert.Contains(lines, line => line.Rect.Y >= top - 0.01 && line.Rect.Y < top + 1);
            Assert.DoesNotContain(lines, line => line.Rect.Y < top - 0.01 && line.Rect.Bottom > top + 0.01);
        }
    }
}

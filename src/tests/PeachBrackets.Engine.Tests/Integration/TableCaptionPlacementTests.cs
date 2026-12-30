using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The caption of a table is a block container above or below its rows (<see href="https://www.w3.org/TR/CSS21/tables.html#model">CSS 2.1 §17.4</see>), and it is on the page of the
    /// row it is next to: neither a table with too little room for its first row nor a caption with too little room under the last one leaves a part of the caption out.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every line is 20pt high.</remarks>
    public class TableCaptionPlacementTests
    {
        private const string Foot = "<tfoot><tr><td>F</td></tr></tfoot>";

        [Theory]
        [InlineData(150, "Cap", "", "Cap@20 r1@40 r2@60")]
        [InlineData(150, "Cap", Foot, "Cap@20 r1@40 r2@60 F@80")]
        [InlineData(130, "Cap", "", "Cap@20 r1@40 r2@60")]
        [InlineData(130, "Cap<br>two", Foot, "Cap@20 two@40 r1@60 r2@80 F@100")]
        public async Task Table_WithoutRoomForItsFirstRow_GoesToTheNextPageWithItsCaption(double above, string caption, string foot, string expected)
        {
            var pages = await PagesAsync($"<div style='height: {above}pt'>t</div><table><caption>{caption}</caption>{foot}{Rows(1, 2)}</table>");

            Assert.Equal(["t@20", expected], pages);
        }

        /// <summary>A heading is kept with the table after it, whatever the table begins with.</summary>
        [Theory]
        [InlineData(110)]
        [InlineData(120)]
        [InlineData(130)]
        [InlineData(140)]
        public async Task Heading_GoesWithTheCaptionAndTheFirstRow(double above)
        {
            var pages = await PagesAsync($"<div style='height: {above}pt'>t</div><h2>H</h2><table><caption>Cap</caption>{Rows(1, 7)}</table>");

            Assert.Equal(["t@20", "H@20 Cap@40 r1@60 r2@80 r3@100 r4@120 r5@140 r6@160", "r7@20"], pages);
        }

        [Theory]
        [InlineData("Cap", "Cap@20")]
        [InlineData("Cap<br>two", "Cap@20 two@40")]
        public async Task CaptionBelow_WithoutRoomUnderTheLastRow_IsOnTheNextPage(string caption, string expected)
        {
            var pages = await PagesAsync($"<div style='height: 90pt'>t</div><table><caption style='caption-side: bottom'>{caption}</caption>{Rows(1, 3)}</table>");

            Assert.Equal(["t@20 r1@110 r2@130 r3@150", expected], pages);
        }

        /// <summary>There is no page a longer caption would fit, so it goes over the foot; every line of it is on a page.</summary>
        [Fact]
        public async Task CaptionLongerThanAPage_KeepsAllItsLines()
        {
            var pages = await PagesAsync($"<table><caption>{string.Join("<br>", Enumerable.Range(1, 10).Select(line => "c" + line))}</caption>{Rows(1, 1)}</table>");

            Assert.Equal(
                Enumerable.Range(1, 10).Select(line => "c" + line).Append("r1"),
                string.Join(' ', pages).Split(' ').Select(word => word.Split('@')[0]).Distinct());
        }

        /// <summary>The boxes in a caption are measured against the caption: against the table, which has no width yet, a box as wide as its content was as narrow as its longest word.</summary>
        [Theory]
        [InlineData("<span id='box' style='display: inline-block'>aa aa aa</span>", null)]
        [InlineData("<div id='box'>x</div>", 200d)]
        [InlineData("<div id='box' style='width: 50%'>x</div>", 100d)]
        [InlineData("<span id='box' style='display: inline-block; width: 50%'>x</span>", 100d)]
        public async Task BoxInACaption_IsMeasuredAgainstTheCaption(string content, double? width)
        {
            var (root, _, _) = await LayAsync($"<table><caption>{content}</caption>{Rows(1, 1)}</table>");
            var box = LayoutHarness.FindById(root, "box");

            Assert.NotNull(box);
            if (width is { } expected) Assert.Equal(expected, box.ActualRight - box.Location.X, 1);
            else Assert.Equal(20, box.ActualBottom - box.Location.Y, 1);
        }

        private static string Rows(int from, int to) => string.Concat(Enumerable.Range(from, to - from + 1).Select(row => $"<tr><td>r{row}</td></tr>"));

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, _, pages) = await LayAsync(body);
            return [.. pages.Select(page => string.Join(' ', page.Select(word => $"{word.Text}@{Math.Round(word.Top)}")))];
        }

        private static async Task<(CssBox Root, HtmlContainerInt Container, List<List<(string Text, double Top)>> Pages)> LayAsync(string body)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>body {{ margin: 0; font: 10pt/20pt serif }} h2 {{ margin: 0; font: inherit }} table {{ border-spacing: 0; width: 100% }} td {{ padding: 0 }}</style>{body}"),
                pageWidth: 240, pageHeight: 200, margin: 20);

            var pages = container.FragmentTree!.Fragmentainers
                .Select(page => All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text.Trim().Length > 0)
                    .OrderBy(word => word.Rect.Y).Select(word => (word.Word.Text, word.Rect.Y + word.Rect.Height / 2 - 10)).ToList())
                .ToList();

            return (root, container, pages);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

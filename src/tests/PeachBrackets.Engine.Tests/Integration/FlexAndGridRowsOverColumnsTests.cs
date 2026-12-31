using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A flexbox or a grid in a multi-column container goes on from column to column (css-flexbox-1 section 10, css-grid-1 section 11, css-break-3 section 4). Its items kept the place and
    /// the height they were measured at one below the other, so what followed an item that goes on was drawn twice, over other text or not at all, and the columns were not balanced.
    /// The places expected here are those Chromium gives them.
    /// </summary>
    public class FlexAndGridRowsOverColumnsTests
    {
        private const string Filled = "columns: 2; column-gap: 20pt; column-fill: auto; height: 160pt";
        private const string Balanced = "columns: 2; column-gap: 20pt";

        /// <summary>What follows an item that goes on stands below its last line, in the column that line is in.</summary>
        [Theory]
        [InlineData("<div style='display: flex; flex-direction: column'><div>{t2}</div><div>{s14}</div><div>{u2}</div></div>v")]
        [InlineData("<div style='display: flex; flex-wrap: wrap'><div style='flex: 0 0 100%'>{t2}</div><div style='flex: 0 0 100%'>{s14}</div><div>{u2}</div></div>v")]
        [InlineData("<div style='display: grid'><div>{t2}</div><div>{s14}</div><div>{u2}</div></div>v")]
        public async Task ItemsBelowOneThatGoesOn_StandBelowIt(string body)
        {
            var columns = await ColumnsAsync(Filled, "<p>h</p>" + body);

            Assert.Equal(["h t1 t2 s1 s2 s3 s4 s5 s6 s7 s8 s9 s10", "s11 s12 s13 s14 u1 u2 v"], columns);
        }

        /// <summary>The columns are as high as half of what the container holds, as with any other content, and what follows the columns stands under them.</summary>
        [Theory]
        [InlineData("<div style='display: flex; flex-direction: column'><div>{t2}</div><div>{s14}</div><div>{u2}</div></div>", "h t1 t2 s1 s2 s3 s4 s5 s6 s7|s8 s9 s10 s11 s12 s13 s14 u1 u2")]
        [InlineData("<div style='display: flex'><div>{s14}</div></div>", "h s1 s2 s3 s4 s5 s6 s7|s8 s9 s10 s11 s12 s13 s14")]
        [InlineData("<div style='display: grid'><div>{t2}</div><div>{s14}</div></div>", "h t1 t2 s1 s2 s3 s4 s5 s6|s7 s8 s9 s10 s11 s12 s13 s14")]
        public async Task Columns_AreBalanced(string body, string expected)
        {
            var columns = await ColumnsAsync(Balanced, "<p>h</p>" + body);

            Assert.Equal(expected.Split('|'), columns);
        }

        /// <summary>A container longer than the columns of a page goes on in those of the next, and every line of it is in one column.</summary>
        [Theory]
        [InlineData("<div style='display: flex; flex-direction: column'><div>{t2}</div><div>{s33}</div><div>{u2}</div></div>")]
        [InlineData("<div style='display: grid'><div>{t2}</div><div>{s33}</div><div>{u2}</div></div>")]
        public async Task ContainerOverTheColumnsOfTwoPages_HasEveryLineOnce(string body)
        {
            var columns = await ColumnsAsync(Balanced + "; column-fill: auto", "<p>h</p>" + body);

            Assert.Equal(["h t1 t2 s1 s2 s3 s4 s5 s6 s7 s8 s9 s10", "s11 s12 s13 s14 s15 s16 s17 s18 s19 s20 s21 s22 s23"], columns.Take(2));
            Assert.Equal("s24 s25 s26 s27 s28 s29 s30 s31 s32 s33 u1 u2", columns[2]);
        }

        /// <summary>The item that ended in the first column has an empty box beside the longer one in the second, both end together, and the next row stands under them.</summary>
        [Theory]
        [InlineData("display: flex; flex-wrap: wrap", "flex: 0 0 60pt; box-sizing: border-box")]
        [InlineData("display: grid; grid-template-columns: 60pt 60pt", "")]
        public async Task ShorterItemOfARow_EndsWithTheLongerOneInTheNextColumn(string container, string item)
        {
            var frames = await FramesAsync(Filled,
                $"<p>h</p><div id='f' style='{container}; border-bottom: 3pt solid'><div id='a' style='{item}; border: 3pt solid'>{{t2}}</div><div id='b' style='{item}; border: 3pt solid'>{{s14}}</div>"
                + $"<div id='c' style='{item}'>{{u2}}</div></div>");

            Assert.Equal(["a 0 12 148", "a 140 0 27", "b 200 0 27", "b 60 12 148", "c 140 27 24", "f 0 12 148", "f 140 0 54"], frames);
        }

        /// <summary>Columns inside an item inside columns, over several pages: words were lost and others drawn twice (PeachPDF issue 1525).</summary>
        [Theory]
        [InlineData("display: flex")]
        [InlineData("display: flex; flex-direction: column")]
        [InlineData("display: grid")]
        public async Task ColumnsInAnItemInColumns_HaveEveryWordOnce(string container)
        {
            var words = Enumerable.Range(0, 160).Select(word => $"w{word}").ToList();
            var columns = await ColumnsAsync("columns: 2", $"<div style='{container}'><div style='columns: 2'><p>{string.Join(' ', words)}</p></div></div>");

            Assert.Equal(words.Order(), columns.SelectMany(column => column.Split(' ')).Order());
        }

        /// <summary>The distance between two items is kept, but not the one above an item that begins a column.</summary>
        [Fact]
        public async Task GapBetweenItems_IsKeptInsideAColumnOnly()
        {
            var frames = await FramesAsync(Filled,
                "<div style='display: flex; flex-direction: column; row-gap: 10pt'><div id='a'>{t12}</div><div id='b'>{s2}</div><div id='c'>{u12}</div><div id='d'>v</div></div>");

            Assert.Equal(["a 0 0 144", "b 140 0 24", "c 140 34 126"], frames.Take(3));
        }

        /// <summary>
        /// A box that goes on in the next column fills the column down to its foot (css-break-3 section 5.3): its side borders stopped at its last line. Balanced
        /// columns end where the longest of them does, and what follows them stands there.
        /// </summary>
        [Theory]
        [InlineData(Filled, "<div id='a' style='border: 3pt solid; padding: 5pt'><div id='b' style='border: 3pt solid'>{s14}</div></div>", "a 0 0 160|a 140 0 35|b 148 0 27|b 8 8 152")]
        [InlineData(Balanced, "<div id='a' style='border: 3pt solid; padding: 5pt'>{s14}</div><p id='z'>z</p>", "a 0 0 104|a 140 0 80|z 140 80 12")]
        [InlineData("columns: 2; column-gap: 20pt; column-fill: auto", "<div id='a' style='border: 3pt solid; padding: 5pt'>{s14}</div>", "a 0 0 160|a 140 0 32")]
        public async Task BoxThatGoesOn_FillsTheColumn(string columns, string body, string expected) =>
            Assert.Equal(expected.Split('|'), await FramesAsync(columns, body));

        /// <summary>Columns that are not balanced are as high as the page has room for, so what follows a container that has begun the second one is on the next page.</summary>
        [Theory]
        [InlineData("{s2}<p style='break-before: column'>k</p>", "s1 s2|k|z")]
        [InlineData("{s2}<div style='break-inside: avoid'>{u12}</div>", "s1 s2|u1 u2 u3 u4 u5 u6 u7 u8 u9 u10 u11 u12|z")]
        [InlineData("{s2}", "s1 s2 z")]
        public async Task WhatFollowsFilledColumns_IsBelowThem(string body, string expected) =>
            Assert.Equal(expected.Split('|'), await ColumnsAsync("columns: 2; column-gap: 20pt; column-fill: auto", body + "</div><p>z</p><div>"));

        private static async Task<List<string>> ColumnsAsync(string columns, string body)
        {
            var container = await LayoutAsync(columns, body);

            return [.. container.FragmentTree!.Fragmentainers.SelectMany(page => All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                .GroupBy(word => word.Rect.X < 150).OrderByDescending(column => column.Key)
                .Select(column => string.Join(' ', column.OrderBy(word => word.Rect.Y).Select(word => word.Word.Text))))];
        }

        /// <summary>The boxes that have an ID, with their left edge, top and height from the corner of the page's content.</summary>
        private static async Task<List<string>> FramesAsync(string columns, string body)
        {
            var container = await LayoutAsync(columns, body);

            return [.. container.FragmentTree!.Fragmentainers.SelectMany(page => All(page.Root).Where(fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") is { Length: > 0 })
                .Select(fragment => $"{fragment.Box.HtmlTag!.TryGetAttribute("id")} {Math.Round(fragment.Rect.X - 20)} {Math.Round(fragment.Rect.Y - 20)} {Math.Round(fragment.Rect.Height)}").Distinct().Order(StringComparer.Ordinal))];
        }

        private static async Task<PeachBrackets.Html.HtmlContainerInt> LayoutAsync(string columns, string body)
        {
            foreach (var text in new[] { "t2", "t12", "s2", "s14", "s33", "u2", "u12" })
                body = body.Replace("{" + text + "}", string.Join("<br>", Enumerable.Range(1, int.Parse(text[1..])).Select(line => $"{text[0]}{line}")), StringComparison.Ordinal);

            var (_, container) = await LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap($"<style>body, p {{ margin: 0; font: 10pt/12pt serif }}</style><div style='{columns}'>{body}</div>"), pageWidth: 300, pageHeight: 200, margin: 20);

            return container;
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

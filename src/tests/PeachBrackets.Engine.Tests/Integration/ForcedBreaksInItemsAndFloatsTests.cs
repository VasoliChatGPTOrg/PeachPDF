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
    /// A forced break between two blocks of a flex or grid item, or of a float (<see href="https://www.w3.org/TR/css-break-3/#break-between">css-break-3 §3.1</see>). What
    /// goes on is on the next page, and what follows the container is under it: it was printed on the page the break left, in the place the item would end without a break.
    /// </summary>
    /// <remarks>The page has 160pt between its margins, and every line and row is 20pt high.</remarks>
    public class ForcedBreaksInItemsAndFloatsTests
    {
        private const string Broken = "<p>b1<br>b2</p><p style='break-before: page'>c1<br>c2</p>";

        [Theory]
        [InlineData("display: flex")]
        [InlineData("display: flex; flex-direction: column")]
        [InlineData("display: grid")]
        [InlineData("float: left; width: 50%")]
        public async Task WhatFollows_IsUnderWhatGoesOn(string container)
        {
            Assert.Equal(["b1@20 b2@40", "c1@20 c2@40 d1@60"], await PagesAsync($"<div style='{container}'><div>{Broken}</div></div><p style='clear: both'>d1</p>"));
        }

        /// <summary>The item beside it stays where it is and goes on by itself, with two lines as widows asks.</summary>
        [Fact]
        public async Task ItemBesideIt_IsLaidOutOnTheFirstPageToo()
        {
            var lines = string.Join("<br>", Enumerable.Range(1, 10).Select(line => "a" + line));

            Assert.Equal(
                ["b1@20 a1@20 b2@40 a2@40 a3@60 a4@80 a5@100 a6@120 a7@140 a8@160", "c1@20 a9@20 c2@40 a10@40 d1@60"],
                await PagesAsync($"<div style='display: flex'><div>{Broken}</div><div>{lines}</div></div><p>d1</p>"));
        }

        /// <summary>In a cell the row goes on, under the header the table repeats if it has one.</summary>
        [Theory]
        [InlineData("display: flex", false)]
        [InlineData("display: grid", false)]
        [InlineData("display: flex", true)]
        [InlineData("display: grid", true)]
        [InlineData("float: left; width: 50%", true)]
        public async Task InACell_TheRowGoesOn(string container, bool header)
        {
            var (head, above, top) = header ? ("<thead><tr><th>H</th></tr></thead>", "H@20 ", 40) : ("", "", 20);

            Assert.Equal(
                [$"{above}b1@{top} b2@{top + 20}", $"{above}c1@{top} c2@{top + 20} last@{top + 40}"],
                await PagesAsync($"<table>{head}<tbody><tr><td><div style='{container}'><div>{Broken}</div></div></td></tr><tr><td>last</td></tr></tbody></table>"));
        }

        /// <summary>The margin after a forced break is kept (css-break-3 §5.2), and the heading before it stays: the forced break is stronger than its <c>break-after: avoid</c>.</summary>
        [Fact]
        public async Task MarginAfterTheBreakIsKept_AndAHeadingBeforeItStays()
        {
            Assert.Equal(
                ["b1@20 h@40", "c1@30 d1@50"],
                await PagesAsync("<div style='display: flex'><div><p>b1</p><h2>h</h2><p style='break-before: page; margin-top: 10pt'>c1</p></div></div><p>d1</p>"));
        }

        private static async Task<List<string>> PagesAsync(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body, p, h2 { margin: 0; font: 10pt/20pt serif } table { border-spacing: 0; width: 100% } td, th { padding: 0; font: 10pt/20pt serif } h2 { break-after: avoid }</style>" + body),
                pageWidth: 240, pageHeight: 200, margin: 20);

            return [.. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.Text.Trim().Length > 0).OrderBy(word => Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X)
                .Select(word => $"{word.Word.Text}@{Math.Round(word.Rect.Y + word.Rect.Height / 2 - 10)}")))];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

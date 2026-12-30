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
    /// What stands in flex and grid items and in table cells goes on over the foot of a page at the same places as in a browser: floats, nested tables, the margins at the
    /// head of a page and lines that an empty sized inline-block makes higher (css-break-3 sections 3 to 5). The expected places are Chromium's, printed on the same page.
    /// </summary>
    public class PartsOfARowGoOnTests
    {
        // Pages of eight lines of 20pt; a word stands about 4pt below the top of its line.
        private const string Styles = "<style>p,h2{margin:0;font:10pt/20pt serif}table{border-spacing:0}td,th{padding:0;font:10pt/20pt serif}</style>";

        private const string Table = "<table><thead><tr><th>H</th></tr></thead><tbody><tr><td>";
        private const string EndOfTable = "</td></tr></tbody></table>";

        private static string Space(int height) => $"<div style='height:{height}pt'><p>s</p></div>";

        private static string Float(int lines, string more = "") =>
            $"<div style='float:left'>{string.Concat(Enumerable.Range(0, lines).Select(line => $"<p>f{line}</p>"))}{more}</div>";

        [Theory]
        [InlineData("grid")]
        [InlineData("flex;flex-direction:column")]
        public async Task WhatFollowsAFloatWithAForcedBreak_IsBelowThePartThatGoesOn(string display)
        {
            var more = "<div style='break-before:page'><p>g1</p><p>g2</p></div>";

            Assert.Equal(["s0 f0:3 f1:4 i3", "g1:0 g2:1 z2"], await PagesOf(
                $"{Space(60)}<div style='display:{display}'><div>{Float(2, more)}<p>i</p></div></div><p>z</p>"));
        }

        // A float at the start of a flex item, wider than the room left beside it for the text: the item begins with the float.
        [Fact]
        public async Task AnItemThatBeginsWithAFloat_StaysOnThePageTheFloatBeginsOn()
        {
            Assert.Equal(["s0 f0:3 f1:4 f2:5 f3:6 f4:7", "f5:0 f6:1 i2 z3"], await PagesOf(
                $"{Space(60)}<div style='display:flex'><div>{Float(7)}<p>i</p></div></div><p>z</p>"));
        }

        [Theory]
        [InlineData("flex")]
        [InlineData("grid")]
        [InlineData("flex;flex-direction:column")]
        public async Task AFloatOfAnItemInACell_KeepsEveryLineUnderTheRepeatedHeader(string display)
        {
            Assert.Equal(["H0 s1 t3 f0:4 f1:5 f2:6 f3:7 i4", "H0 f4:1 f5:2 f6:3 z4"], await PagesOf(
                $"{Table}{Space(40)}<p>t</p><div style='display:{display}'><div><p>{Float(7)}i</p></div></div>{EndOfTable}<p>z</p>"));

            Assert.Equal(["H0 s1 t3 i4 f0:5 f1:6 f2:7", "H0 f3:1 f4:2 f5:3 f6:4 z5"], await PagesOf(
                $"{Table}{Space(40)}<p>t</p><div style='display:{display}'><div><p>i</p>{Float(7)}</div></div>{EndOfTable}<p>z</p>"));
        }

        [Theory]
        [InlineData(10, 250)]
        [InlineData(12, 250)]
        [InlineData(14, 400)]
        public async Task ATableBesideLongerContent_GoesOnAtTheTopOfThePage(int lines, int height)
        {
            var rows = string.Join("<br>", Enumerable.Range(0, lines).Select(line => $"t{line}"));
            var beside = string.Join("<br>", Enumerable.Range(1, 9).Select(line => $"x{line}"));

            var pages = await PagesOf(
                $"<div style='display:flex'><div style='flex:1'><table><tbody><tr><td>{rows}</td></tr></tbody><tfoot><tr><td>F</td></tr></tfoot></table></div>"
                + $"<div style='flex:1'>{Space(height)}<p>{beside}</p></div></div>");

            var expected = string.Join(' ', Enumerable.Range(7, lines - 7).Select(line => $"t{line}:{line - 7}").Append($"F{lines - 7}"));
            Assert.StartsWith("t0:0 t1:1 t2:2 t3:3 t4:4 t5:5 t6:6 F7", pages[0]);
            Assert.Equal(expected, string.Join(' ', pages[^1].Split(' ').Where(word => word[0] is 't' or 'F')));
        }

        // The margin of the first box in an item stays in the item, also at the head of a page: nothing is broken before it.
        [Theory]
        [InlineData("<div style='display:flex'><div>{0}</div></div>", "i0.5 a2 b3")]
        [InlineData("<div style='display:grid'><div>{0}</div></div>", "i0.5 a2 b3")]
        [InlineData("<div style='display:flow-root'>{0}</div>", "i0.5 a2 b3")]
        [InlineData("<div>{0}</div>", "i0 a1.5 b2.5")]
        public async Task AMarginAtTheHeadOfAPage_IsKeptWhereItStaysInItsBox(string box, string expected)
        {
            Assert.Equal(["s0", expected], await PagesOf(
                Space(150) + string.Format(box, "<h2 style='margin:10pt 0'>i</h2>") + "<p>a</p><p>b</p>"));
        }

        [Fact]
        public async Task AnItemThatBeginsAtTheHeadOfAPage_IsNotTheEndOfThePasses()
        {
            var (root, container) = await LayoutAsync(
                $"<div style='display:flex'><div style='flex:1'>{Space(150)}<div style='display:flex'><div style='flex:1'><h2 style='margin:10pt 0'>i</h2><h2 style='margin:10pt 0'>b</h2></div></div></div></div>"
                + string.Concat("acdefgh".Select(name => $"<p>{name}</p>")));

            Assert.NotNull(root);
            Assert.Equal(0, container.LastResortRelayouts);
            Assert.Equal(["s0", "i0.5 b2 a3.5 c4.5 d5.5 e6.5", "f0 g1 h2"], Describe(container));
        }

        // The box has no words and no lines, and yet it makes its line 50pt high.
        [Theory]
        [InlineData("", "", "s0 a5", "z3")]
        [InlineData(Table, EndOfTable, "H0 s1 a5", "H0 z4")]
        public async Task ALineWithNothingButATallEmptyInlineBlock_GoesToTheNextPageWithTheBox(string before, string after, string first, string second)
        {
            Assert.Equal([first, second], await PagesOf(
                $"{before}{Space(before.Length > 0 ? 80 : 100)}<p>a</p><p><span style='display:inline-block;width:20pt;height:50pt'></span></p>{after}<p>z</p>"));
        }

        // The annotation stands above its line, and so above the place the note was cut at.
        [Fact]
        public async Task AnAnnotationInANoteThatGoesOn_GoesWithItsBase()
        {
            var lines = Enumerable.Range(1, 7).Select(line => line == 4 ? "l4 <ruby>base<rt>top</rt></ruby>" : $"l{line}");
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"{Styles}<p>a<span style='float:footnote'>{string.Join("<br>", lines)}</span></p>"), pageWidth: 200, pageHeight: 130, margin: 20);

            var parts = container.FragmentTree!.Fragmentainers
                .Select(page => page.FootnoteAreas.SelectMany(area => area.Bodies).SelectMany(All).SelectMany(fragment => fragment.Words).ToList())
                .ToList();

            var annotated = Assert.Single(parts, words => words.Exists(word => word.Word.Text == "base"));
            var annotation = Assert.Single(parts.SelectMany(words => words), word => word.Word.Text == "top");
            Assert.Contains(annotation, annotated);
            Assert.True(annotation.Rect.Y < annotated.First(word => word.Word.Text == "base").Rect.Y);
        }

        // The rows of the items go on below the header, and what follows the table is directly below its last line: the height the cell was thought to have
        // where it was first broken left a gap there.
        [Theory]
        [InlineData("grid;grid-template-columns:30pt 40pt")]
        [InlineData("flex;flex-wrap:wrap;width:70pt")]
        public async Task RowsOfItemsUnderARepeatedHeader_LeaveNoGapBelowTheTable(string display)
        {
            static string Item(int width, string name, int lines) =>
                $"<p style='width:{width}pt'>{string.Join("<br>", Enumerable.Range(0, lines).Select(line => $"{name}{line}"))}</p>";

            var items = Item(30, "a", 2) + Item(40, "b", 3) + Item(30, "c", 1) + Item(40, "d", 5) + Item(30, "e", 1) + Item(40, "f", 6);

            Assert.Equal(
                ["H0 a0:4 a1:5 b0:4 b1:5 b2:6", "H0 c0:1 d0:1 d1:2 d2:3 d3:4 d4:5 e0:6 f0:6 f1:7", "H0 f2:1 f3:2 f4:3 f5:4 z5"],
                await PagesOf($"{Table}<div style='height:60pt'></div><div style='display:{display}'>{items}</div>{EndOfTable}<p>z</p>"));
        }

        private static async Task<List<string>> PagesOf(string body)
        {
            var (_, container) = await LayoutAsync(body);
            return Describe(container);
        }

        private static async Task<(CssBox Root, HtmlContainerInt Container)> LayoutAsync(string body)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(Styles + body), pageWidth: 200, pageHeight: 200, margin: 20);
            return (root, container);
        }

        /// <summary>The words of each page with the line of the page they stand on, counted from 0.</summary>
        private static List<string> Describe(HtmlContainerInt container) =>
        [
            .. container.FragmentTree!.Fragmentainers.Select(page => string.Join(' ', All(page.Root)
                .SelectMany(fragment => fragment.Words)
                .Where(word => !string.IsNullOrWhiteSpace(word.Word.Text))
                .Select(word => (Name: word.Word.Text!, Line: Line(word.Rect.Y - 20))) // the page's margin
                .Select(word => char.IsDigit(word.Name[^1]) ? FormattableString.Invariant($"{word.Name}:{word.Line}") : FormattableString.Invariant($"{word.Name}{word.Line}"))))
        ];

        /// <summary>The line, to the half: letters begin a few points below the top of theirs.</summary>
        private static double Line(double y) => Math.Floor(y / 10) / 2;

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

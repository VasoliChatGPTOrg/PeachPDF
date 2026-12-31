using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A float in a column goes on in the next one, and the text beside it goes on beside the rest of it there: they are parallel flows
    /// (<see href="https://www.w3.org/TR/css-break-3/#parallel-flows">css-break-3 section 2</see>), and a column is a fragmentation container of its own
    /// (<see href="https://www.w3.org/TR/css-multicol-1/#the-multi-column-model">css-multicol-1 section 2</see>). A float used to be laid out in one piece and overflow its
    /// column, or went to the next page with what followed it. The places are those Chromium prints, except where a remark says otherwise.
    /// </summary>
    /// <remarks>The page has 160pt between its margins and lines of 20pt: eight to a column. A row of the expected text is what stands on one line.</remarks>
    public class FloatsOverColumnsTests
    {
        private const string Picture = "<span id='a' style='float: left; width: 40pt; height: 80pt'></span>";

        public static TheoryData<string, string[]> Columns => new()
        {
            { $"<p>{Lines("s", 2)}</p>{Float(3)}<p>{Lines("t", 9)}</p>", ["s1, s2, f1 t1, f2 t2, f3 t3, t4, t5, t6", "t7, t8, t9"] },
            { $"<p>{Lines("s", 4)}</p>{Float(7)}<p>{Lines("t", 10)}</p>", ["s1, s2, s3, s4, f1 t1, f2 t2, f3 t3, f4 t4", "f5 t5, f6 t6, f7 t7, t8, t9, t10"] },
            { $"<p>{Lines("s", 4)}</p>{Float(7, "right")}<p>{Lines("t", 10)}</p>", ["s1, s2, s3, s4, t1 f1, t2 f2, t3 f3, t4 f4", "t5 f5, t6 f6, t7 f7, t8, t9, t10"] },
            { $"<p>{Lines("s", 4)}</p>{Float(14)}<p>{Lines("t", 14)}</p>",
                ["s1, s2, s3, s4, f1 t1, f2 t2, f3 t3, f4 t4", "f5 t5, f6 t6, f7 t7, f8 t8, f9 t9, f10 t10, f11 t11, f12 t12", "f13 t13, f14 t14"] },
            { $"<p>{Lines("s", 4)}</p>{Float(7)}<p>{Lines("t", 2)}</p>", ["s1, s2, s3, s4, f1 t1, f2 t2, f3, f4", "f5, f6, f7"] },
            { $"<p>{Lines("s", 5)}</p>{Float(6)}", ["s1, s2, s3, s4, s5, f1, f2, f3", "f4, f5, f6"] },
            { Float(12), ["f1, f2, f3, f4, f5, f6, f7, f8", "f9, f10, f11, f12"] },
            { $"<p>{Lines("s", 5)}</p>{Float(5)}<p style='clear: left'>{Lines("t", 3)}</p>", ["s1, s2, s3, s4, s5, f1, f2, f3", "f4, f5, t1, t2, t3"] },
            { $"<blockquote><p>{Lines("s", 4)}</p>{Float(7)}<p>{Lines("t", 2)}</p></blockquote><p>{Lines("u", 6)}</p>",
                ["s1, s2, s3, s4, f1 t1, f2 t2, f3 u1, f4 u2", "f5 u3, f6 u4, f7 u5, u6"] },
            { $"<p>{Lines("s", 4)}</p>{Float(6)}{Float(5, "right", "g")}<p>{Lines("t", 9)}</p>", ["s1, s2, s3, s4, f1 t1 g1, f2 t2 g2, f3 t3 g3, f4 t4", "f5 t5 g4, f6 t6 g5, t7, t8, t9"] },
            { $"<p>{Lines("s", 4)}</p>{Float(6, width: 70)}{Float(4, name: "g", width: 70)}<p>{Lines("t", 9)}</p>",
                ["s1, s2, s3, s4, f1 t1, f2 t2, f3 t3, f4 t4", "f5 t5, f6 t6, g1 t7, g2 t8, g3 t9, g4"] }
        };

        [Theory]
        [MemberData(nameof(Columns))]
        public async Task Float_GoesOnInTheNextColumnWithTheTextBesideIt(string body, string[] columns) => Assert.Equal(columns, await ColumnsAsync(body));

        /// <summary>A picture without room in a column goes to the next one, the text after it fills the first, and goes on beside the picture. In a paragraph as well as between two.</summary>
        [Theory]
        [InlineData("<p>{0}</p>" + Picture + "<p>{1}</p>")]
        [InlineData("<p>{0}<br>" + Picture + "{1}</p>")]
        [InlineData("<div style='border-left: 1pt solid'><p>{0}</p>" + Picture + "<p>{1}</p></div>")]
        public async Task PictureWithoutRoom_GoesToTheNextColumn(string format)
        {
            var body = string.Format(format, Lines("s", 5), Lines("t", 9));

            Assert.Equal(["s1, s2, s3, s4, s5, t1, t2, t3", "t4, t5, t6, t7, t8, t9"], await ColumnsAsync(body));

            var page = Assert.Single((await LayAsync(body)).FragmentTree!.Fragmentainers).Root;
            var picture = Assert.Single(All(page), fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "a");
            var words = All(page).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 }).ToDictionary(word => word.Word.Text!.Trim());

            Assert.Equal(20, picture.Rect.Y, 1.0);
            Assert.InRange(picture.Rect.X, 159, 162);
            Assert.InRange(words["t1"].Rect.X, 19, 22);
            Assert.All(["t4", "t5", "t6", "t7"], name => Assert.InRange(words[name].Rect.X, picture.Rect.Right - 0.1, picture.Rect.Right + 1.1));
            Assert.InRange(words["t8"].Rect.X, 159, 162);
        }

        /// <summary>
        /// A box that keeps clear of floats (<see href="https://www.w3.org/TR/CSS21/visuren.html#floats">CSS 2.1 section 9.5</see>) goes with a float before it that went to the
        /// next column, and stands beside it there. Chromium leaves the lines that fit in the first column, at the width of the column.
        /// </summary>
        [Theory]
        [InlineData("display: flow-root")]
        [InlineData("display: flex")]
        [InlineData("display: grid")]
        public async Task BoxThatKeepsClearOfFloats_IsInTheColumnOfTheFloatBeforeIt(string style)
        {
            var container = await LayAsync($"<p>{Lines("s", 6)}</p>{Picture}<div id='b' style='{style}'><div>{Lines("t", 4)}</div></div>");
            var page = Assert.Single(container.FragmentTree!.Fragmentainers).Root;
            var box = Assert.Single(All(page), fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "b");

            Assert.Equal(200, box.Rect.X, 1.0);
            Assert.Equal(20, box.Rect.Y, 1.0);
            Assert.Equal(80, box.Rect.Width, 1.0);
        }

        /// <summary>A float that follows a framed box over two columns and has no room below it is on the next page only: it was drawn over the first column as well.</summary>
        [Fact]
        public async Task FloatAfterAFramedBoxOverTheColumns_IsOnTheNextPage()
        {
            var body = $"<div style='border: 1pt solid'><p>{Lines("s", 15)}</p></div><div id='a' style='float: left; width: 40pt; border: 1pt solid; padding: 5pt'>{Lines("f", 2)}</div>";
            var pages = (await LayAsync(body)).FragmentTree!.Fragmentainers;

            Assert.Equal(2, pages.Count);
            Assert.DoesNotContain(All(pages[0].Root), fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "a");
            Assert.Single(All(pages[1].Root), fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "a");
        }

        /// <summary>The words of a float left to the next page by a box that ended in an earlier column were laid out beside the page and drawn nowhere.</summary>
        [Fact]
        public async Task SecondFloatOfABoxThatEnded_IsBelowTheFirst()
        {
            var body = $"<blockquote><p>{Lines("s", 4)}</p>{Float(16, width: 70)}{Float(16, name: "g", width: 70)}<p>{Lines("t", 2)}</p></blockquote>";

            Assert.Equal(["s1, s2, s3, s4, f1 t1, f2 t2, f3, f4", "f5, f6, f7, f8, f9, f10, f11, f12", "f13, f14, f15, f16, g1, g2, g3, g4", "g5, g6, g7, g8, g9, g10, g11, g12", "g13, g14, g15, g16"],
                await ColumnsAsync(body));
        }

        /// <summary>
        /// A flex or grid item that goes over the columns of two pages is as high as what it has left on the second one. It kept the height all of its lines have below each other,
        /// so its frame went on over pages of its own, and the columns of the last page were not balanced.
        /// </summary>
        [Theory]
        [InlineData("flex")]
        [InlineData("grid")]
        public async Task ItemOverTheColumnsOfTwoPages_EndsWithItsContent(string display)
        {
            var body = $"<div style='display: {display}'><div style='border: 1pt solid; border-width: 0 1pt'>{Lines("s", 24)}</div></div>";

            Assert.Equal(["s1, s2, s3, s4, s5, s6, s7, s8", "s9, s10, s11, s12, s13, s14, s15, s16", "s17, s18, s19, s20", "s21, s22, s23, s24"], await ColumnsAsync(body, "balance"));
            Assert.Equal(2, (await LayAsync(body, "balance")).FragmentTree!.Fragmentainers.Count);
        }

        /// <summary>
        /// A line beside a right float without room for its first word is moved below the float (CSS 2.1 section 9.5), as one beside a left float is, also where the float stands
        /// among the words. The words were drawn over the float.
        /// </summary>
        [Theory]
        [InlineData("left")]
        [InlineData("right")]
        public async Task LineBesideAFloatWithoutRoomForAWord_IsBelowIt(string side)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='width: 100pt; font: 10pt/20pt serif'>one <div style='float: {side}; width: 95pt; height: 40pt'></div>seventeen eighteen nineteen</div>"), pageWidth: 300, pageHeight: 200, margin: 20);
            var words = All(Assert.Single(container.FragmentTree!.Fragmentainers).Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                .ToDictionary(word => word.Word.Text!.Trim(), word => word.Rect);

            Assert.All(words.Where(word => word.Key != "one" && word.Value.Y > words["one"].Bottom), word => Assert.True(word.Value.Y >= 80, $"{word.Key} at {word.Value.Y}"));
            Assert.Contains(words, word => word.Value.Y >= 80);
        }

        /// <summary>
        /// A multi-column container in a table cell is divided into columns when it holds a float, too (#1884). Its text and the float ran across the whole cell as one column.
        /// </summary>
        [Fact]
        public async Task ColumnsWithAFloatInATableCell_AreFilledAsOutsideOne()
        {
            var body = $"<p>{Lines("s", 4)}</p>{Float(7)}{Lines("t", 10)}";
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body { margin: 0; font: 10pt/20pt serif } p { margin: 0 } table { border-spacing: 0; width: 100% } td { padding: 0 }</style>"
                + $"<table><tr><td><div style='columns: 2; column-gap: 20pt; column-fill: auto'>{Lines("s", 4)}<br>{Float(7)}{Lines("t", 10)}</div></td></tr></table>"),
                pageWidth: 300, pageHeight: 200, margin: 20);

            Assert.Equal(await ColumnsAsync(body), ColumnsOf(container));
        }

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static string Float(int lines, string side = "left", string name = "f", int width = 40) => $"<div style='float: {side}; width: {width}pt'>{Lines(name, lines)}</div>";

        private static async Task<PeachBrackets.Html.HtmlContainerInt> LayAsync(string body, string fill = "auto") => (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
            "<style>body { margin: 0; font: 10pt/20pt serif } p, blockquote { margin: 0 }</style>"
            + $"<div style='columns: 2; column-gap: 20pt; column-fill: {fill}'>{body}</div>"), pageWidth: 300, pageHeight: 200, margin: 20)).Container;

        private static async Task<List<string>> ColumnsAsync(string body, string fill = "auto") => ColumnsOf(await LayAsync(body, fill));

        private static List<string> ColumnsOf(PeachBrackets.Html.HtmlContainerInt container)
        {
            var columns = new List<string>();

            foreach (var page in container.FragmentTree!.Fragmentainers)
            {
                columns.AddRange(All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                    .GroupBy(word => word.Rect.X < 150).OrderByDescending(column => column.Key)
                    .Select(column => string.Join(", ", column.GroupBy(word => Math.Round(word.Rect.Y)).OrderBy(line => line.Key)
                        .Select(line => string.Join(' ', line.OrderBy(word => word.Rect.X).Select(word => word.Word.Text!.Trim()))))));
            }

            return columns;
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The last lines of a paragraph stay together (<c>widows</c>, <see href="https://www.w3.org/TR/css-break-3/#widows-orphans">css-break-3 section 3.3</see>) where the columns
    /// cannot be higher: in the next column, and in the first column of the next page. The places are those Chromium prints, except where a remark says otherwise.
    /// </summary>
    /// <remarks>The page has 160pt between its margins and lines of 20pt: eight to a column.</remarks>
    public class WidowsBetweenColumnsTests
    {
        public static TheoryData<string, string[]> Pages => new()
        {
            { $"<p>{Lines("s", 9)}</p>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] },
            { $"<p style='widows: 3'>{Lines("s", 10)}</p>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9 s10"] },
            { $"<p style='widows: 1'>{Lines("s", 9)}</p>", ["s1 s2 s3 s4 s5 s6 s7 s8", "s9"] },
            { $"<p>{Lines("s", 5)}</p><p>{Lines("t", 4)}</p>", ["s1 s2 s3 s4 s5 t1 t2", "t3 t4"] },
            { $"<p>{Lines("s", 9)}</p><p>{Lines("t", 7)}</p>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9 t1 t2 t3 t4 t5", "t6 t7"] },
            { $"<p>{Lines("s", 17)}</p>", ["s1 s2 s3 s4 s5 s6 s7 s8", "s9 s10 s11 s12 s13 s14 s15", "s16 s17"] },
            { $"<div style='border-left: 1pt solid'><p>{Lines("s", 9)}</p></div>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] },
            { $"<ul><li>{Lines("s", 9)}</li></ul>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] },
            { $"<div style='display: flex'><div>{Lines("s", 9)}</div></div>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] },
            { $"<div style='display: grid'><div>{Lines("s", 9)}</div></div>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] },
            { $"<table><tr><td>{Lines("s", 9)}</td></tr></table>", ["s1 s2 s3 s4 s5 s6 s7", "s8 s9"] }
        };

        [Theory]
        [MemberData(nameof(Pages))]
        public async Task LastLines_StayTogether(string body, string[] columns) => Assert.Equal(columns, await ColumnsAsync(body));

        /// <summary>Of three lines neither side of the break can have two, so all go to the next column; Chromium leaves one line there. The frame around them goes with them.</summary>
        [Theory]
        [InlineData("<p>{0}</p>")]
        [InlineData("<div id='a' style='border: 1pt solid; border-width: 0 1pt'><p>{0}</p></div>")]
        public async Task ParagraphOfThreeLines_GoesToTheNextColumnWhole(string box)
        {
            var body = $"<p>{Lines("s", 6)}</p>" + string.Format(box, Lines("t", 3));

            Assert.Equal(["s1 s2 s3 s4 s5 s6", "t1 t2 t3"], await ColumnsAsync(body));
            Assert.Equal(box.Contains("id=") ? 1 : 0, All((await LayAsync(body)).FragmentTree!.Fragmentainers[0].Root).Count(fragment => fragment.Box.HtmlTag?.TryGetAttribute("id") == "a"));
        }

        /// <summary>A line given to the next page was still drawn on the page before where it holds a ruby or an inline-block, whose text is on lines of its own.</summary>
        [Fact]
        public async Task LineWithARuby_IsOnOnePage()
        {
            var columns = await ColumnsAsync($"<p>{Lines("s", 15)}<br><ruby>k<rt>r</rt></ruby><br>s17</p>");

            Assert.Equal(1, columns.Sum(column => column.Split(' ').Count(word => word == "k")));
            Assert.Contains("k", columns[2]);
        }

        /// <summary>The text before a box that spans the columns is balanced whatever <c>column-fill</c> says (<see href="https://www.w3.org/TR/css-multicol-1/#column-span">css-multicol-1 section 6.1</see>).</summary>
        [Fact]
        public async Task ColumnsBeforeASpanningBox_AreBalanced()
        {
            Assert.Equal(["s1 s2 s3 s4 h t1 t2", "s5 s6 s7 s8"], await ColumnsAsync($"<p>{Lines("s", 8)}</p><div style='column-span: all'>h</div><p>{Lines("t", 2)}</p>"));
        }

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        private static async Task<PeachBrackets.Html.HtmlContainerInt> LayAsync(string body) => (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
            "<style>body { margin: 0; font: 10pt/20pt serif } p, ul { margin: 0 } table { border-spacing: 0 } td { padding: 0 }</style>"
            + $"<div style='columns: 2; column-gap: 20pt; column-fill: auto'>{body}</div>"), pageWidth: 300, pageHeight: 200, margin: 20)).Container;

        private static async Task<List<string>> ColumnsAsync(string body)
        {
            var columns = new List<string>();

            foreach (var page in (await LayAsync(body)).FragmentTree!.Fragmentainers)
            {
                columns.AddRange(All(page.Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                    .GroupBy(word => word.Rect.X < 150).OrderByDescending(column => column.Key)
                    .Select(column => string.Join(' ', column.OrderBy(word => word.Rect.Y).Select(word => word.Word.Text!.Trim()))));
            }

            return columns;
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

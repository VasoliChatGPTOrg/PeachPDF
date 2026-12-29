using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A book whose text is vertical (<c>html { writing-mode: vertical-rl }</c>, as Japanese novels are): it goes on over as many pages as it needs, each filled from the block-start
    /// side to the other (css-writing-modes-4 section 8, css-break-3 section 5), with the lists, quotations, tables, columns and notes a horizontal book has. Only the first page used
    /// to be printed. The sheet is 400 by 300 with margins of 20, so the text has x 20 to 380 and y 20 to 280.
    /// </summary>
    public class VerticalBookTests
    {
        private const string Base = "<style>html{writing-mode:vertical-rl;font:10pt/1.6 'Source Sans 3'}body,p,h1,h2,ul,blockquote,figure{margin:0}ul{padding:0;padding-inline-start:20pt}</style>";

        private sealed record Placed(int Page, Rect Rect, string Text, CssBox Owner);

        private static async Task<(CssBox Root, HtmlContainerInt Container, List<Placed> Words)> PrintAsync(string body, string css = "", double pageWidth = 400, double pageHeight = 300)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(Base + "<style>" + css + "</style>" + body), pageWidth: pageWidth, pageHeight: pageHeight,
                configureRenderContext: context => BundledFonts.RegisterFont(context, BundledFonts.Ttf, "Source Sans 3"));

            List<Placed> words = [];
            for (var page = 0; page < container.FragmentTree!.Fragmentainers.Count; page++)
            {
                Collect(container.FragmentTree.Fragmentainers[page].Root, page);
                foreach (var note in (container.FragmentTree.Fragmentainers[page].FootnoteAreas ?? []).SelectMany(area => area.Bodies)) Collect(note, page);
            }

            return (root, container, words);

            void Collect(BoxFragment fragment, int page)
            {
                foreach (var word in fragment.Words)
                    if (!string.IsNullOrWhiteSpace(word.Word.Text)) words.Add(new Placed(page, word.Rect, word.Word.Text!, word.Word.OwnerBox));
                foreach (var child in fragment.Children) Collect(child, page);
            }
        }

        private static List<Rect> FragmentsOf(HtmlContainerInt container, CssBox box, int page)
        {
            List<Rect> found = [];
            Collect(container.FragmentTree!.Fragmentainers[page].Root);
            return found;

            void Collect(BoxFragment fragment)
            {
                if (ReferenceEquals(fragment.Box, box)) found.Add(fragment.Rect);
                foreach (var child in fragment.Children) Collect(child);
            }
        }

        private static string Words(string name, int count) => string.Join(' ', Enumerable.Range(0, count).Select(i => $"{name}{i}"));

        private static string Rows(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"<tr><td>r{i}</td><td>s{i} t{i}</td></tr>"));

        // Every document of the first theory: its body and its extra rules.
        private static readonly Dictionary<string, (string Body, string Css)> Documents = new()
        {
            ["paragraphs"] = ($"<p>{Words("a", 150)}</p><p>{Words("b", 200)}</p><p>{Words("c", 60)}</p>", ""),
            ["justified, with widows"] = ($"<p>{Words("a", 230)}</p><p>{Words("b", 220)}</p><p>{Words("c", 210)}</p>", "p{text-align:justify;widows:3;orphans:3}"),
            ["nested boxes"] = ($"<section><p>{Words("a", 120)}</p><blockquote><p>{Words("b", 150)}</p><ul><li>{Words("c", 60)}</li><li>{Words("d", 90)}</li></ul></blockquote></section><p>{Words("e", 30)}</p>", "blockquote{border:1pt solid;padding:4pt;margin:10pt}"),
            ["left to right"] = ($"<h1>{Words("h", 3)}</h1><p>{Words("a", 200)}</p><blockquote>{Words("b", 200)}</blockquote>", "html{writing-mode:vertical-lr}blockquote{margin:10pt 20pt}"),
            ["long table"] = ($"<p>{Words("a", 40)}</p><table>{Rows(40)}</table><p>{Words("b", 40)}</p>", "td{border:1pt solid;padding:3pt}"),
            ["long table, collapsed"] = ($"<table>{Rows(40)}</table><p>{Words("b", 40)}</p>", "table{border-collapse:collapse}td{border:1pt solid;padding:3pt}"),
            ["columns"] = ($"<h1>{Words("h", 3)}</h1><p>{Words("a", 260)}</p><p>{Words("b", 260)}</p>", "body{columns:2}"),
            ["columns, left to right"] = ($"<p>{Words("a", 260)}</p><p>{Words("b", 260)}</p>", "html{writing-mode:vertical-lr}body{columns:2}"),
            ["text directly in columns"] = ($"<div>{Words("a", 500)}</div><p>{Words("b", 20)}</p>", "div{columns:2}"),
            ["columns of a box in the text"] = ($"<p>{Words("a", 90)}</p><div><p>{Words("b", 200)}</p><ul><li>{Words("c", 40)}</li></ul></div><p>{Words("d", 90)}</p>", "div{columns:2;border:1pt solid;padding:3pt}"),
            ["heading across the columns"] = ($"<p>{Words("a", 90)}</p><h1>{Words("h", 3)}</h1><p>{Words("b", 260)}</p>", "body{columns:2}h1{column-span:all}"),
            ["table in columns"] = ($"<p>{Words("a", 60)}</p><table>{Rows(40)}</table><p>{Words("b", 60)}</p>", "body{columns:2}td{border:1pt solid}"),
            ["notes"] = ($"<p>{Words("a", 80)}<span>{Words("n", 12)}</span></p><p>{Words("b", 160)}<span>{Words("m", 30)}</span> {Words("c", 90)}</p>", "span{float:footnote}"),
            ["a note longer than a page"] = ($"<p>{Words("a", 80)}<span>{Words("n", 420)}</span></p><p>{Words("b", 160)}</p>", "span{float:footnote}"),
            ["a note in a table cell"] = ($"<table>{Rows(6)}<tr><td>x0<span>{Words("n", 12)}</span></td><td>y0</td></tr>{Rows(0)}</table><p>{Words("b", 200)}</p>", "span{float:footnote}td{border:1pt solid}"),
            ["notes in columns"] = ($"<p>{Words("a", 120)}<span>{Words("n", 12)}</span></p><p>{Words("b", 260)}<span>{Words("m", 8)}</span></p>", "body{columns:2}span{float:footnote}"),
            ["forced breaks"] = ($"<p>{Words("a", 20)}</p><h1>{Words("h", 2)}</h1><p>{Words("b", 200)}</p>", "h1{break-before:page}"),
            ["indented first lines"] = ($"<p>{Words("a", 150)}</p><p>{Words("b", 200)}</p>", "p{text-indent:2em}"),
        };

        public static TheoryData<string> DocumentNames => [.. Documents.Keys];

        [Theory]
        [MemberData(nameof(DocumentNames))]
        public async Task EveryWordIsPrintedOnce_InsideItsPage_AndOverNoOther(string name)
        {
            var (body, css) = Documents[name];
            var (_, container, words) = await PrintAsync(body, css);

            var expected = System.Text.RegularExpressions.Regex.Matches(System.Text.RegularExpressions.Regex.Replace(body, "<[^>]*>", " "), @"[a-z]\d+").Select(m => m.Value).Order();
            var printed = words.Where(word => System.Text.RegularExpressions.Regex.IsMatch(word.Text, @"^[a-z]\d+$")).ToList();
            Assert.Equal(expected, printed.Select(word => word.Text).Order());
            Assert.True(container.FragmentTree!.Fragmentainers.Count > 1, "the document takes more than one page");

            Assert.All(printed, word =>
                Assert.True(word.Rect.Left >= 19.5 && word.Rect.Right <= 380.5 && word.Rect.Top >= 19.5 && word.Rect.Bottom <= 280.5, $"{word.Text} is at {word.Rect} of page {word.Page}"));

            foreach (var page in printed.GroupBy(word => word.Page))
            {
                var ofPage = page.ToList();
                for (var i = 0; i < ofPage.Count; i++)
                    for (var j = i + 1; j < ofPage.Count; j++)
                    {
                        var (a, b) = (ofPage[i].Rect, ofPage[j].Rect);
                        var width = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
                        var height = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
                        Assert.False(width > 3 && height > 1, $"{ofPage[i].Text} and {ofPage[j].Text} overlap on page {page.Key}");
                    }
            }

            Assert.All(Enumerable.Range(0, container.FragmentTree.Fragmentainers.Count), page => Assert.Contains(words, word => word.Page == page));
        }

        [Fact]
        public async Task ThePagesAreFilledFromTheRight_OneAfterTheOther()
        {
            var (_, _, words) = await PrintAsync($"<p>{Words("a", 300)}</p>");

            var firstOfPage = words.GroupBy(word => word.Page).ToDictionary(page => page.Key, page => page.OrderBy(word => int.Parse(word.Text[1..])).ToList());
            Assert.All(firstOfPage.Values, page => Assert.True(page[0].Rect.Right > 360 && page[0].Rect.Top < 21, "a page begins in its upper right corner"));

            // The words of the first page are the first words, and the second takes up where it ends.
            Assert.Equal(firstOfPage[0].Count, int.Parse(firstOfPage[1][0].Text[1..]));
        }

        [Fact]
        public async Task ALongTable_HasItsHeaderAndFooterOnEveryPage()
        {
            var (_, container, words) = await PrintAsync($"<table><caption>cap</caption><thead><tr><th>head</th><th>top</th></tr></thead><tfoot><tr><td>foot</td><td>end</td></tr></tfoot>{Rows(40)}</table>",
                "td,th{border:1pt solid;padding:3pt}");

            var pages = container.FragmentTree!.Fragmentainers.Count;
            Assert.True(pages > 1);
            Assert.Equal(Enumerable.Range(0, pages), words.Where(word => word.Text == "head").Select(word => word.Page).Order());
            Assert.Equal(Enumerable.Range(0, pages), words.Where(word => word.Text == "foot").Select(word => word.Page).Order());
            Assert.Single(words, word => word.Text == "cap");

            // The header is the first (rightmost) row of its page, the footer the last.
            Assert.All(Enumerable.Range(0, pages), page =>
            {
                var ofPage = words.Where(word => word.Page == page && word.Text != "cap").ToList();
                Assert.Equal(ofPage.Max(word => word.Rect.Right), ofPage.First(word => word.Text == "head").Rect.Right, 1);
                Assert.Equal(ofPage.Min(word => word.Rect.Left), ofPage.First(word => word.Text == "foot").Rect.Left, 1);
            });
        }

        [Fact]
        public async Task TheHeaderOfATable_IsNotLeftAloneAtTheEndOfAPage()
        {
            // Rows of 20 with a header of 20: the paragraph leaves room for the header only.
            var (_, _, words) = await PrintAsync($"<p style='width:330pt'>before</p><table><thead><tr><th>head</th></tr></thead><tr><td>one</td></tr><tr><td>two</td></tr></table>",
                "td,th{padding:0;width:20pt}table{border-spacing:0}");

            Assert.Equal(0, words.Single(word => word.Text == "before").Page);
            Assert.Equal(1, words.Single(word => word.Text == "head").Page);
            Assert.Equal(1, words.Single(word => word.Text == "one").Page);
        }

        [Fact]
        public async Task ATableWithCollapsedBorders_ThatFillsThePage_LeavesNoEmptyPageBehind()
        {
            // The room along the lines was stated with the borders the cells had before they were collapsed, so the table was a border longer than the page.
            var (root, container, _) = await PrintAsync("<table id=t><tr><td>a</td><td>b</td></tr></table>", "table{border-collapse:collapse;height:100%}td{border:4pt solid}");

            var table = LayoutHarness.FindById(root, "t")!;
            Assert.True(table.ActualBottom <= 280.01, $"the table ends at {table.ActualBottom}");
            Assert.Single(container.FragmentTree!.Fragmentainers);
        }

        [Fact]
        public async Task ABoxThatGoesOn_FillsThePageAlongItsLines_AndTheRoomItTakesAcrossThem()
        {
            var (root, container, _) = await PrintAsync($"<div id=box>{Words("a", 300)}</div>", "#box{background:#eee}");
            var box = LayoutHarness.FindById(root, "box")!;

            var first = Assert.Single(FragmentsOf(container, box, 0));
            var second = Assert.Single(FragmentsOf(container, box, 1));

            Assert.Equal((20d, 260d), (Math.Round(first.Y, 1), Math.Round(first.Height, 1)));
            Assert.Equal((20d, 260d), (Math.Round(second.Y, 1), Math.Round(second.Height, 1)));
            Assert.Equal(380, first.Right, 1);
            Assert.Equal(380, second.Right, 1);
            Assert.True(first.Left is >= 20 and < 40, $"the background ends at {first.Left}");
        }

        [Fact]
        public async Task ANote_StandsAtTheEndSideOfItsPage_WithTheRuleBeforeIt()
        {
            // The foot of a page of vertical-rl text is its left side (css-gcpm-3 section 2.4: the footnote area is at the block-end of the page).
            var (_, _, words) = await PrintAsync($"<p>{Words("a", 40)}<span>{Words("n", 5)}</span> {Words("b", 160)}</p>", "span{float:footnote}");

            var notes = words.Where(word => word.Text[0] == 'n').ToList();
            var text = words.Where(word => word.Page == 0 && word.Text[0] is 'a' or 'b').Where(word => word.Page == 0).ToList();
            Assert.All(notes, word => Assert.Equal(0, word.Page));
            Assert.All(notes, word => Assert.True(word.Rect.Left < 50, $"{word.Text} is at {word.Rect}"));
            Assert.True(text.Min(word => word.Rect.Left) > notes.Max(word => word.Rect.Right), "the text ends before the note");
        }

        [Fact]
        public async Task ANote_OfTextThatRunsToTheRight_StandsAtTheRight()
        {
            var (_, _, words) = await PrintAsync($"<p>{Words("a", 40)}<span>{Words("n", 5)}</span></p>", "html{writing-mode:vertical-lr}span{float:footnote}");

            Assert.All(words.Where(word => word.Text[0] == 'n'), word => Assert.True(word.Rect.Left > 350, $"{word.Text} is at {word.Rect}"));
        }

        [Fact]
        public async Task AVerticalBoxAsTallAsThePage_WithANote_GoesToTheNextPage()
        {
            // In a horizontal document: the box takes a page of its own, and its note stands on it as in any other text.
            var (_, _, words) = await PrintAsync($"<p>before</p><div>{Words("a", 20)}<span>{Words("n", 3)}</span></div>",
                "html{writing-mode:horizontal-tb}div{writing-mode:vertical-rl;height:220pt}span{float:footnote}", pageHeight: 300);

            Assert.Equal(23, words.Count(word => word.Text[0] is 'a' or 'n'));
            Assert.All(words.Where(word => word.Text[0] == 'a'), word => Assert.True(word.Rect.Bottom <= 280.5 && word.Rect.Top >= 19.5, $"{word.Text} is at {word.Rect} of page {word.Page}"));
        }

        // A column that starts where the page before it ends keeps its first margin, and the first column is filled first. The margin was taken
        // for one that crossed out of that page, so the first column stayed empty.
        [Theory]
        [InlineData("<p id='first' style='margin: 10pt 0'>first</p>")]
        [InlineData("<div><p id='first' style='margin: 10pt 0'>first</p></div>")]
        public async Task ColumnsAtTheTopOfAPage_StartInTheFirstColumn(string first)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<p>before</p><div id='columns' style='break-before: page; columns: 3'>{first}<p style='margin: 0'>one two three four five six seven eight nine ten eleven twelve</p></div>"),
                pageWidth: 300, pageHeight: 300, margin: 20);

            var columns = LayoutHarness.FindById(root, "columns")!;
            var paragraph = LayoutHarness.FindById(root, "first")!;

            Assert.Equal(columns.Location.X, paragraph.Location.X, 1);
            Assert.Equal(columns.Location.Y + 10, paragraph.Location.Y, 1);
        }

        [Fact]
        public async Task TheFirstMarginOfColumns_CountsOnce()
        {
            var (_, _, vertical) = await PrintAsync("<div><p>first</p></div>", "div{columns:2}p{margin:0 30pt 0 0}");
            Assert.Equal(350, Math.Ceiling(vertical[0].Rect.Right + (16 - vertical[0].Rect.Width) / 2), 0.0 + 2);

            var (_, _, horizontal) = await PrintAsync("<div><p>first</p></div>", "html{writing-mode:horizontal-tb}div{columns:2}p{margin:30pt 0 0}");
            Assert.InRange(horizontal[0].Rect.Top, 48, 55);
        }

        [Fact]
        public async Task TheMarginOfALastChild_IsBehindTheBoxAroundIt()
        {
            // CSS 2.1 section 8.3.1 along the block axis of vertical text: the end margins of a box without a border and of its last child are one margin.
            var (root, _, _) = await PrintAsync("<div id=outer><p id=last>x</p></div><p id=next>y</p>", "#last{width:30pt;margin-left:25pt}#outer{margin-left:10pt}");

            var outer = LayoutHarness.FindById(root, "outer")!;
            Assert.Equal(30, outer.ActualRight - outer.Location.X, 1);
            Assert.Equal(25, outer.Location.X - LayoutHarness.FindById(root, "next")!.ActualRight, 1);
        }

        [Fact]
        public async Task TheDefaultMargins_AreBeforeAndBehindTheLines()
        {
            // HTML 15.3: h1 and p have margin-block, blockquote margin-block and margin-inline, hr margin-block with auto along the lines.
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>html{writing-mode:vertical-rl;font-size:10pt}body{margin:0}</style><p id=p>a</p><blockquote id=q>b</blockquote><hr id=r><p id=own style='margin-top:7pt;margin-right:0'>c</p>"),
                pageWidth: 400, pageHeight: 300);
            CssBox Of(string id) => LayoutHarness.FindById(root, id)!;

            Assert.Equal(20, Of("p").Location.Y, 1);
            Assert.Equal(10, Of("p").Location.X - Of("q").ActualRight, 1);
            Assert.Equal(50, Of("q").Location.Y, 1);
            Assert.Equal(250, Of("q").ActualBottom, 1);
            Assert.Equal((20d, 280d), (Of("r").Location.Y, Of("r").ActualBottom));

            // What an author states for a side replaces the default that stands there.
            Assert.Equal(27, Of("own").Location.Y, 1);
            Assert.Equal(5, Of("r").Location.X - Of("own").ActualRight, 1);
        }

        [Theory]
        [InlineData("text-indent:20pt", 40, 20)]
        [InlineData("text-indent:-10pt;padding-top:10pt", 20, 30)]
        [InlineData("text-indent:10%", 46, 20)]
        [InlineData("text-indent:20pt hanging", 20, 40)]
        public async Task TextIndent_MovesTheStartOfTheLine(string css, double first, double second)
        {
            var (_, _, words) = await PrintAsync($"<p>{Words("a", 60)}</p>", $"p{{{css}}}");

            var lines = words.GroupBy(word => Math.Round(word.Rect.X)).OrderByDescending(line => line.Key).Select(line => line.Min(word => word.Rect.Top)).ToList();
            Assert.Equal(first, lines[0], 1);
            Assert.Equal(second, lines[1], 1);
        }

        [Fact]
        public async Task TextIndent_FollowsAForcedBreakWithEachLine_AndBeginsAtTheFootInRightToLeftText()
        {
            var (_, _, each) = await PrintAsync("<p>a1<br>a2</p>", "p{text-indent:20pt each-line}");
            Assert.All(each, word => Assert.Equal(40, word.Rect.Top, 1));

            var (_, _, rtl) = await PrintAsync("<p>a1<br>a2</p>", "p{text-indent:20pt;direction:rtl}");
            Assert.Equal(260, rtl.Single(word => word.Text == "a1").Rect.Bottom, 1);
            Assert.Equal(280, rtl.Single(word => word.Text == "a2").Rect.Bottom, 1);
        }

        [Fact]
        public async Task ABlockWithoutText_IsAsLongAsTheTextAroundIt()
        {
            var (root, _, _) = await PrintAsync("<div id=a></div><div id=b></div>", "div{width:10pt;border:1pt solid}#b{height:50%}");

            Assert.Equal(260, LayoutHarness.FindById(root, "a")!.ActualBottom - 20, 1);
            // Of the 260 the text has, plus the borders.
            Assert.Equal(132, LayoutHarness.FindById(root, "b")!.ActualBottom - 20, 1);
        }

        [Fact]
        public async Task ACellOrBlock_IsPlacedInItsRoom_ByAutoMargins()
        {
            var (root, _, _) = await PrintAsync("<p id=a>x</p><p id=b>x</p>", "p{height:60pt}#a{margin:auto 0}#b{margin-top:auto}");

            Assert.Equal(120, LayoutHarness.FindById(root, "a")!.Location.Y, 1);
            Assert.Equal(220, LayoutHarness.FindById(root, "b")!.Location.Y, 1);
        }
    }
}

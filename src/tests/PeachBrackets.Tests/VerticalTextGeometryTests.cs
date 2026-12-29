using PeachBrackets.Selection;
using PeachBrackets.Text;
using PeachDrawing;
using PeachDrawing.Core;

namespace PeachBrackets.Tests;

/// <summary>
/// The text geometry of lines that run down (or up) the page: where <see cref="HtmlDocument.TextRuns"/> says the characters are is where they are drawn, and hit testing, selection,
/// highlights and caret movement follow the line along y and the lines along x.
/// </summary>
public class VerticalTextGeometryTests
{
    private const double Size = 20;
    private const double Spacing = 14;

    private static async Task<(RasterRenderContext Context, HtmlDocument Document)> LoadAsync(string style, string body, string head = "", double height = 260, double width = 300)
    {
        var options = new HtmlDocumentOptions { RecordTextRuns = true, EnableSelectionStyling = true, PageWidthPoints = width, PageHeightPoints = height };
        options.SetMargins(20);
        return await TestDocument.LoadAsync(TestDocument.Wrap(body, $"<style>html {{ {style} }} body {{ font-size: {Size}pt }} p {{ margin: 0 }}</style>{head}"), options);
    }

    private static TextPosition End(HtmlDocument document) => new(document.TextRuns.Count - 1, document.TextRuns[^1].Text.Length);

    private static bool IsRed((byte R, byte G, byte B, byte A) pixel) => pixel.R > 240 && pixel.G < 20 && pixel.B < 20;

    private static bool IsBlue((byte R, byte G, byte B, byte A) pixel) => pixel.B > 200 && pixel.R < 90 && pixel.G < 90;

    [Theory]
    [InlineData("writing-mode: vertical-rl")]
    [InlineData("writing-mode: vertical-lr")]
    [InlineData("writing-mode: sideways-rl")]
    [InlineData("writing-mode: sideways-lr")]
    [InlineData("writing-mode: vertical-rl; text-orientation: upright")]
    [InlineData("writing-mode: vertical-lr; text-orientation: upright")]
    public async Task ACharacterIsDrawn_BetweenItsOwnOffsets(string style)
    {
        var (context, document) = await LoadAsync(style, $"<p style='letter-spacing: {Spacing}pt'>WiH</p>");
        var run = Assert.Single(document.TextRuns);
        using var canvas = await TestDocument.PaintAsync(context, document);

        Assert.True(run.IsVertical);
        Assert.Equal("WiH", run.Text);
        Assert.Equal(4, run.CharacterOffsets.Count);

        var up = style.Contains("sideways-lr", StringComparison.Ordinal);
        var left = (int)run.Bounds.Left - 2;
        var across = (int)run.Bounds.Width + 4;
        for (var i = 0; i < run.Text.Length; i++)
        {
            var from = run.CharacterOffsets[i];
            var to = run.CharacterOffsets[i + 1];
            Assert.True(up ? to < from : to > from, $"the character {i} runs from {from} to {to}");
            Assert.True(TestDocument.HasInk(canvas, left, (int)Math.Min(from, to), across, (int)Math.Abs(to - from)), $"nothing is drawn of the character {i}");

            // The letter spacing follows its character, and nothing is drawn in it.
            var gap = up ? to + 1 : to - Spacing + 1;
            Assert.False(TestDocument.HasInk(canvas, left, (int)Math.Ceiling(gap), across, (int)Spacing - 3), $"something is drawn in the space after the character {i}");
        }

        // The rectangle and the line's middle are where the ink is.
        Assert.Equal(run.Bounds.Left + (run.Bounds.Width / 2), run.Baseline, 1);
        Assert.Equal(run.Bounds.Right, run.Baseline + run.Ascent, 3);
        Assert.Equal(run.Bounds.Left, run.Baseline - run.Descent, 3);
        Assert.Equal(run.Bounds.Top, Math.Min(run.CharacterOffsets[0], run.CharacterOffsets[^1]), 3);
        Assert.Equal(run.Bounds.Bottom, Math.Max(run.CharacterOffsets[0], run.CharacterOffsets[^1]), 3);
        Assert.False(TestDocument.HasInk(canvas, 0, 0, left, 260));
        Assert.False(TestDocument.HasInk(canvas, left + across, 0, 300 - left - across, 260));
    }

    [Theory]
    [InlineData("vertical-rl", true)]
    [InlineData("vertical-lr", false)]
    [InlineData("sideways-rl", true)]
    [InlineData("sideways-lr", false)]
    public async Task AParagraph_IsOneRunPerLine_AndEveryCharacterIsHitWhereItIs(string mode, bool linesGoLeft)
    {
        const string text = "Lunch at twelve? See the menu of the day, and ask for the soup.";
        var (_, document) = await LoadAsync($"writing-mode: {mode}", $"<p>{text}</p>");
        var runs = document.TextRuns;

        Assert.True(runs.Count >= 3, $"{runs.Count} lines");
        Assert.Single(runs.Select(run => run.BlockId).Distinct());
        Assert.Equal(text, document.GetText(new TextPosition(0, 0), End(document)));
        Assert.Equal(new TextRange(new TextPosition(0, 0), new TextPosition(0, 5)), document.FindText("lunch", ignoreCase: true).Single());

        for (var i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            if (i > 0) Assert.Equal(linesGoLeft, run.Bounds.Right <= runs[i - 1].Bounds.Left + 0.01);

            for (var k = 0; k < run.Text.Length; k++)
            {
                var (from, to) = (run.CharacterOffsets[k], run.CharacterOffsets[k + 1]);
                if (Math.Abs(to - from) < 0.01) continue;

                Assert.Equal(new TextPosition(i, k), document.HitTest(0, run.Baseline, (from + to) / 2));
                Assert.Equal(new TextPosition(i, k), document.GetCaretPosition(0, run.Baseline, from + ((to - from) * 0.2)));
                Assert.Equal(new TextPosition(i, k + 1), document.GetCaretPosition(0, run.Baseline, from + ((to - from) * 0.8)));
            }
        }
    }

    [Fact]
    public async Task SelectionRectangles_CoverTheSelectedPartOfEachLine()
    {
        var (_, document) = await LoadAsync("writing-mode: vertical-rl", "<p>Lunch at twelve? See the <a href='x'>menu of the day</a>, and ask for the soup.</p>");
        var lines = document.TextRuns.GroupBy(run => run.Baseline).ToArray();
        Assert.True(lines.Length < document.TextRuns.Count, "the link should have split a line");

        var rects = document.GetSelectionRects(new TextPosition(0, 2), End(document));

        Assert.Equal(lines.Length, rects.Count);
        Assert.Equal(document.TextRuns[0].CharacterOffsets[2], rects[0].Top, 3);
        for (var i = 0; i < lines.Length; i++)
        {
            Assert.Equal(lines[i].Min(run => run.Bounds.Left), rects[i].Left, 3);
            Assert.Equal(lines[i].Max(run => run.Bounds.Right), rects[i].Right, 3);
            Assert.Equal(lines[i].Max(run => run.CharacterOffsets[^1]), rects[i].Bottom, 3);
        }
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    [InlineData("sideways-lr")]
    [InlineData("vertical-rl; text-orientation: upright")]
    public async Task ASelection_IsFilledAndColored_WhereItsCharactersAre(string style)
    {
        const string rules = "<style>::selection { background: rgb(255, 0, 0); color: rgb(0, 0, 255) }</style>";
        var (context, document) = await LoadAsync($"writing-mode: {style}", "<p>HHH HHH</p>", rules);
        var run = Assert.Single(document.TextRuns);
        document.SetSelectedRanges([new TextRange(new TextPosition(0, 1), new TextPosition(0, 5))]);
        using var canvas = await TestDocument.PaintAsync(context, document);

        var x = (int)Math.Floor(run.Bounds.Right) - 1;
        for (var i = 0; i < run.Text.Length; i++)
        {
            var (from, to) = (Math.Min(run.CharacterOffsets[i], run.CharacterOffsets[i + 1]), Math.Max(run.CharacterOffsets[i], run.CharacterOffsets[i + 1]));
            var selected = i is >= 1 and < 5;
            Assert.Equal(selected, IsRed(TestDocument.Pixel(canvas, x, (int)((from + to) / 2))));
            if (run.Text[i] == ' ') continue;

            var blue = 0;
            for (var y = (int)from + 1; y < (int)to; y++)
            {
                for (var px = (int)run.Bounds.Left; px < (int)run.Bounds.Right; px++)
                {
                    if (IsBlue(TestDocument.Pixel(canvas, px, y))) blue++;
                }
            }

            Assert.Equal(selected, blue > 0);
        }

        // Beside the line nothing is filled.
        Assert.False(IsRed(TestDocument.Pixel(canvas, (int)run.Bounds.Left - 12, (int)run.CharacterOffsets[2])));
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    [InlineData("sideways-lr")]
    public async Task TheCaret_MovesFromLineToLine_AndKeepsItsPlaceAlongThem(string mode)
    {
        var (_, document) = await LoadAsync($"writing-mode: {mode}", "<p>nnnnnnnnnnnnnnnnnn nnnnnnnnnnnnnnnnnn nnnnnnnnnnnnnnnnnn</p>");
        Assert.Equal(3, document.TextRuns.Count);

        var selection = document.Selection;
        selection.Collapse(new TextPosition(0, 7));
        var caret = selection.GetCaretBounds()!.Value.Bounds;
        Assert.True(caret.Width > caret.Height, "the caret lies across the line");
        Assert.Equal(document.TextRuns[0].CharacterOffsets[7], caret.Y + (caret.Height / 2), 3);

        selection.Modify(extend: false, SelectionDirection.Forward, SelectionGranularity.Line);
        Assert.Equal(new TextPosition(1, 7), selection.Focus);
        selection.Modify(extend: false, SelectionDirection.Forward, SelectionGranularity.Line);
        Assert.Equal(new TextPosition(2, 7), selection.Focus);
        selection.Modify(extend: false, SelectionDirection.Forward, SelectionGranularity.Line);
        Assert.Equal(End(document), selection.Focus);
        selection.Collapse(new TextPosition(2, 7));
        selection.Modify(extend: false, SelectionDirection.Backward, SelectionGranularity.Line);
        Assert.Equal(new TextPosition(1, 7), selection.Focus);
    }

    [Fact]
    public async Task HorizontalTextWithAVerticalPart_IsHitInBoth_AndTheCaretGoesThroughBoth()
    {
        var (_, document) = await LoadAsync("", "<p>First</p><div style='writing-mode: vertical-rl; height: 80pt'>Second</div><p>Third</p>");
        Assert.Equal(["First", "Second", "Third"], document.TextRuns.Select(run => run.Text));
        Assert.Equal([false, true, false], document.TextRuns.Select(run => run.IsVertical));

        foreach (var (run, index) in document.TextRuns.Select((run, index) => (run, index)))
        {
            var middle = (run.CharacterOffsets[2] + run.CharacterOffsets[3]) / 2;
            Assert.Equal(new TextPosition(index, 2), run.IsVertical ? document.HitTest(0, run.Baseline, middle) : document.HitTest(0, middle, run.Baseline - 2));
        }

        var selection = document.Selection;
        selection.Collapse(new TextPosition(0, 3));
        selection.Modify(extend: false, SelectionDirection.Forward, SelectionGranularity.Line);
        Assert.Equal(1, selection.Focus!.Value.RunIndex);
        selection.Modify(extend: false, SelectionDirection.Forward, SelectionGranularity.Line);
        Assert.Equal(2, selection.Focus!.Value.RunIndex);
        selection.Modify(extend: false, SelectionDirection.Backward, SelectionGranularity.Line);
        Assert.Equal(1, selection.Focus!.Value.RunIndex);
        selection.Modify(extend: false, SelectionDirection.Backward, SelectionGranularity.Line);
        Assert.Equal(0, selection.Focus!.Value.RunIndex);
    }

    [Fact]
    public async Task TheCellsOfUprightText_AreItsCharacters_AndCombinedDigitsHaveAPlaceEach()
    {
        var (_, document) = await LoadAsync("writing-mode: vertical-rl; text-orientation: upright", "<p>ab<span style='text-combine-upright: all'>12</span>c\u0301d</p>");
        var run = Assert.Single(document.TextRuns);
        Assert.Equal("ab12c\u0301d", run.Text);

        // The combining accent stands on its letter: an index inside the character has the place before it.
        Assert.Equal([0, 1, 2, 3, 4, 6, 7], run.CharacterBoundaries);
        Assert.Equal(run.CharacterOffsets[4], run.CharacterOffsets[5]);

        double Height(int from, int to) => run.CharacterOffsets[to] - run.CharacterOffsets[from];
        Assert.Equal(Height(0, 1), Height(1, 2), 3);
        Assert.Equal(Height(0, 1), Height(4, 6), 3);
        Assert.Equal(Height(0, 1), Height(6, 7), 3);
        Assert.Equal(Height(2, 3), Height(3, 4), 3);
        Assert.Equal(Size, Height(2, 4), 1);
    }

    [Fact]
    public async Task TextInAVerticalLine_IsEditedInPlace_LikeTheEditedMarkup()
    {
        static HtmlDocumentOptions Options() => new() { RecordTextRuns = true, EnableIncrementalUpdates = true, PageWidthPoints = 200, PageHeightPoints = 200 };
        const string head = "<style>html { writing-mode: vertical-rl } body { font-size: 14pt }</style>";
        static string Body(string word) => string.Concat(Enumerable.Range(1, 30).Select(n => $"<p>Paragraph {n} of the {(n == 2 ? word : "long")} text in vertical lines.</p>"));

        var (context, document) = await TestDocument.LoadAsync(TestDocument.Wrap(Body("long"), head), Options());
        Assert.True(document.Pages.Count > 1);
        using var measuring = context.CreateCanvas(1, 1);
        var at = document.FindText("Paragraph 2 of the long").Single();

        var result = await document.InsertTextAsync(at.End, "est and most tedious", measuring);

        Assert.True(result.Applied, result.Reason);
        var (_, fresh) = await TestDocument.LoadAsync(TestDocument.Wrap(Body("longest and most tedious"), head), Options());
        Assert.Equal(fresh.Pages.Count, document.Pages.Count);
        Assert.Equal(
            fresh.TextRuns.Select(run => (run.Text, run.PageIndex, Math.Round(run.Baseline, 2), Math.Round(run.CharacterOffsets[^1], 2))),
            document.TextRuns.Select(run => (run.Text, run.PageIndex, Math.Round(run.Baseline, 2), Math.Round(run.CharacterOffsets[^1], 2))));
    }

    [Fact]
    public async Task RightToLeftText_RunsUpTheLine()
    {
        var context = await TestDocument.NewContextAsync();
        await using (var font = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "NotoSansHebrewSubset.ttf")))
            await context.AddFont(font, "WordFont");

        var options = new HtmlDocumentOptions { RecordTextRuns = true, PageWidthPoints = 300, PageHeightPoints = 260 };
        var document = await HtmlDocument.LoadAsync(
            TestDocument.Wrap("<div dir='rtl' style='writing-mode: vertical-rl; font: 20pt WordFont; height: 150pt'>\u05E9\u05D5</div>"), context, options);
        using var measuring = context.CreateCanvas(1, 1);
        await document.LayoutAsync(measuring);

        var run = Assert.Single(document.TextRuns);
        Assert.True(run.IsRtl);
        Assert.Equal("\u05E9\u05D5", run.Text);
        Assert.Equal(run.Bounds.Bottom, run.CharacterOffsets[0], 3);
        Assert.Equal(run.Bounds.Top, run.CharacterOffsets[2], 3);

        // The first letter is the wide one.
        Assert.True(run.CharacterOffsets[0] - run.CharacterOffsets[1] > run.CharacterOffsets[1] - run.CharacterOffsets[2]);
    }

    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("sideways-lr")]
    [InlineData("vertical-rl; text-orientation: upright")]
    public async Task ATextShadow_LiesToTheRightAndDown_WhateverWayTheTextIsTurned(string style)
    {
        var (context, document) = await LoadAsync($"writing-mode: {style}", "<p style='font-size: 40pt; margin: 100pt; text-shadow: 60pt 80pt rgb(255, 0, 0)'>H</p>", height: 400, width: 400);
        var run = Assert.Single(document.TextRuns);
        using var canvas = await TestDocument.PaintAsync(context, document);

        var red = new List<(int X, int Y)>();
        for (var y = 0; y < 400; y++)
        {
            for (var x = 0; x < 400; x++)
            {
                if (IsRed(TestDocument.Pixel(canvas, x, y))) red.Add((x, y));
            }
        }

        Assert.NotEmpty(red);
        Assert.All(red, at => Assert.True(
            at.X >= run.Bounds.Left + 59 && at.X <= run.Bounds.Right + 61 && at.Y >= run.Bounds.Top + 79 && at.Y <= run.Bounds.Bottom + 81, $"{at} for {run.Bounds}"));
    }
}

using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration;

/// <summary>
/// Notes that do not fit on the page of their call and go on at the foot of the next pages (<c>HtmlContainerInt.FootnoteContinuation.cs</c>). BookProof
/// #418: a note longer than its page ran out of the page, and its last lines were on no page.
/// </summary>
public class FootnoteContinuationIntegrationTests
{
    private const string Style = "<style>@page { counter-reset: none } body { margin: 0; font: 10pt/14pt sans-serif } p { margin: 0 } "
        + "aside { float: footnote; font: 8pt/10pt sans-serif } aside p { margin: 0 } aside::footnote-call { content: '*' }</style>";

    [Theory]
    [InlineData(3)]
    [InlineData(40)]
    [InlineData(70)]
    [InlineData(200)]
    public async Task ALongNote_BeginsOnThePageOfItsCall_AndGoesOnInOrder(int lines)
    {
        var container = await Layout($"<p>Before</p><p>Call{Note("n", lines)}</p>{Paragraphs(30)}");

        AssertNothingOverlaps(container);
        Assert.Equal(Words("n", lines), NoteWords(container));
        Assert.Equal(Enumerable.Range(0, 30).Select(i => "t" + i), TextWords(container).Where(word => word[0] == 't'));
        Assert.Contains("n1", NoteWordsOf(container.FragmentTree!.Fragmentainers[0]));
        AssertPagesFollowOneAnother(container);
    }

    // The text ends before the notes do: they get pages of their own, also where nothing follows the paragraph of the call.
    [Fact]
    public async Task NotesLeftAtTheEndOfTheText_GetPagesOfTheirOwn()
    {
        var container = await Layout($"<p>Call{Note("n", 100)}</p>");

        Assert.Equal(Words("n", 100), NoteWords(container));
        Assert.Equal(4, container.FragmentTree!.Fragmentainers.Count);
        AssertPagesFollowOneAnother(container);
        AssertNothingOverlaps(container);
    }

    // A chapter begins on a page of its own, below no note of the chapter before.
    [Theory]
    [InlineData("page", 40, 2)]
    [InlineData("page", 90, 3)]
    [InlineData("right", 40, 2)]
    [InlineData("right", 90, 4)]
    [InlineData("right", 10, 2)]
    public async Task AForcedBreak_LeavesThePagesToTheNotesThatGoOn(string side, int lines, int chapterPage)
    {
        var container = await Layout(
            $"<p>Call{Note("n", lines)}</p><h1 style='break-before: {side}'>Chapter</h1><p>More{Note("m", 2)}</p>");

        var pages = container.FragmentTree!.Fragmentainers;
        var chapter = pages.Single(page => WordsOf(page.Root).Contains("Chapter"));

        Assert.Equal(chapterPage, chapter.SlotIndex);
        Assert.DoesNotContain(NoteWordsOf(chapter), word => word[0] == 'n');
        Assert.Equal([.. Words("n", lines), .. Words("m", 2)], NoteWords(container));
        AssertPagesFollowOneAnother(container);
        AssertNothingOverlaps(container);
    }

    // Two calls on one line used to be moved on together for ever, or to print their notes over the text.
    [Fact]
    public async Task ThreeLongNotesOfOneLine_FollowOneAnother()
    {
        var container = await Layout(
            $"{Paragraphs(12)}<p>One{Note("a", 25)} two{Note("b", 25)} three{Note("c", 25)}</p>{Paragraphs(40)}");

        Assert.Equal([.. Words("a", 25), .. Words("b", 25), .. Words("c", 25)], NoteWords(container));
        AssertNothingOverlaps(container);
        AssertPagesFollowOneAnother(container);
    }

    // A note that finds room when its line moves to the next page stays whole where little of the page is left blank by that.
    [Fact]
    public async Task ANoteAtTheFootOfAPage_MovesWithItsCallAndStaysWhole()
    {
        var container = await Layout($"{Paragraphs(22)}<p>Call{Note("n", 5)}</p>{Paragraphs(10)}");

        var page = Assert.Single(container.FragmentTree!.Fragmentainers, page => NoteWordsOf(page).Any());
        Assert.Equal(Words("n", 5), NoteWordsOf(page));
        Assert.Equal(1, page.SlotIndex);
    }

    // The number of a note made of paragraphs had no line of its own, and the paragraphs of every note but the first stood over those of the first.
    [Fact]
    public async Task NotesMadeOfParagraphs_StandUnderOneAnother()
    {
        var container = await Layout($"<p>One{Note("a", 3)} two{Note("b", 3)}</p>");

        var area = Assert.Single(container.FragmentTree!.Fragmentainers.Single().FootnoteAreas!);
        Assert.Equal([.. Words("a", 3), .. Words("b", 3)], NoteWords(container));
        Assert.True(area.Bodies[1].Rect.Top >= area.Bodies[0].Rect.Bottom);
        Assert.True(area.Bodies[1].Rect.Height > 30);
        AssertNothingOverlaps(container);
    }

    // The border and background of a note are open at the cut, and its picture and table stay in one piece.
    [Fact]
    public async Task WhatStandsInANote_IsCutBetweenItsLinesOnly()
    {
        var note = "<aside style='border: 1pt solid; padding: 3pt'>" + string.Concat(Enumerable.Range(1, 6).Select(i =>
            $"<p>{string.Join("<br>", Words("n", 6).Select(word => word + "x" + i))}</p><table><tr><td>r{i}a</td></tr><tr><td>r{i}b</td></tr><tr><td>r{i}c</td></tr></table>")) + "</aside>";
        var container = await Layout($"<p>Call{note}</p>{Paragraphs(30)}");

        var parts = container.FragmentTree!.Fragmentainers.SelectMany(page => page.FootnoteAreas ?? []).SelectMany(area => area.Bodies).ToList();
        Assert.True(parts.Count > 1);
        Assert.Equal([true, .. Enumerable.Repeat(false, parts.Count - 1)], parts.Select(part => part.Lines[0].Slice.HasTopEdge));
        Assert.Equal([.. Enumerable.Repeat(false, parts.Count - 1), true], parts.Select(part => part.Lines[0].Slice.HasBottomEdge));

        for (var i = 1; i <= 6; i++)
        {
            string[] rows = [$"r{i}a", $"r{i}b", $"r{i}c"];
            Assert.Single(container.FragmentTree.Fragmentainers, page => NoteWordsOf(page).Intersect(rows).Any());
            Assert.Equal(rows, NoteWords(container).Intersect(rows));
        }

        AssertNothingOverlaps(container);
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "p { orphans: 2; widows: 2 }")]
    [InlineData(3, "p { orphans: 3; widows: 3 } h2 { break-after: avoid }")]
    [InlineData(4, "p { break-inside: avoid }")]
    [InlineData(5, "h2 { break-before: page }")]
    [InlineData(6, "h2 { break-before: right; } p { orphans: 2; widows: 2 }")]
    [InlineData(7, "h2 { break-after: avoid } p { margin: 0 0 6pt; orphans: 2; widows: 2 }")]
    [InlineData(8, "body { columns: 2 }")]
    public async Task EveryLineOfABookIsPrintedOnce(uint seed, string styles)
    {
        var (html, text, notes) = Book(seed, 160);
        var container = await Layout($"<style>{styles}</style>{html}");

        Assert.Equal(text, TextWords(container));
        Assert.Equal(notes, NoteWords(container));
        AssertPagesFollowOneAnother(container);
        if (!styles.Contains("columns")) AssertNothingOverlaps(container);
        if (styles.Contains("break-before")) AssertHeadingsBeginPages(container);
        Assert.True(container.FootnoteLoopSettled, "the notes did not settle");
        Assert.Equal(1, container.FootnoteResolvePasses);
        Assert.InRange(container.FootnotePassReruns, 1, 3 * container.FragmentTree!.Fragmentainers.Count);

        // Hardly a page is left partly blank between two others where nothing asks for a new page: only by a line of two calls, the second of whose notes
        // has no room for its first lines there.
        if (!styles.Contains("break-before") && !styles.Contains("break-inside") && !styles.Contains("columns"))
            Assert.InRange(container.FragmentTree.Fragmentainers.SkipLast(1).Count(page => UsedHeight(page) < 0.7 * page.Rect.Height), 0, 1);
    }

    // Boxes in one piece, lists, tables and numbered calls between the paragraphs. Each of these once ended the breaking of the book into pages, lost the
    // room of a page's notes, or left something above that room when its line went to the next page.
    [Theory]
    [InlineData(1, 25, "h2 { break-after: avoid }")]
    [InlineData(1055, 1, "h2 { break-after: avoid }")]
    [InlineData(1072, 1, "h2 { break-after: avoid }")]
    [InlineData(101, 25, "p { orphans: 2; widows: 2 } h2 { break-after: avoid; font-size: 16pt; margin: 12pt 0 6pt }")]
    [InlineData(2070, 1, "p { orphans: 2; widows: 2 } h2 { break-after: avoid; font-size: 16pt; margin: 12pt 0 6pt }")]
    [InlineData(201, 25, "p { orphans: 3; widows: 3; margin: 0 0 6pt } h2 { break-before: page }")]
    [InlineData(3006, 1, "p { orphans: 3; widows: 3; margin: 0 0 6pt } h2 { break-before: page }")]
    public async Task EveryLineOfAMixedBookIsPrintedOnce(uint firstSeed, uint books, string styles)
    {
        for (var seed = firstSeed; seed < firstSeed + books; seed++)
        {
            var (html, text, notes) = Book(seed, 60, mixed: true);
            var container = await Layout($"<style>@page {{ counter-reset: footnote }} .one {{ break-inside: avoid; border: 1pt solid }} {styles}</style>{html}");

            Assert.True(text.SequenceEqual(TextWords(container)), $"seed {seed}: the text is not in order");
            Assert.True(notes.SequenceEqual(NoteWords(container)), $"seed {seed}: the notes are not in order");
            AssertPagesFollowOneAnother(container);
            AssertNothingOverlaps(container);
            if (styles.Contains("break-before")) AssertHeadingsBeginPages(container);
            Assert.True(container.FootnoteLoopSettled || notes.Count == 0, $"seed {seed}: the notes did not settle");
        }
    }

    private static async Task<HtmlContainerInt> Layout(string html) =>
        (await LayoutAsync("<!DOCTYPE html>" + Style + html, pageWidth: 260, pageHeight: 400, margin: 30)).Container;

    private static string Note(string name, int lines) => $"<aside><p>{string.Join("<br>", Words(name, lines))}</p></aside>";

    private static IEnumerable<string> Words(string name, int count) => Enumerable.Range(1, count).Select(i => name + i);

    private static string Paragraphs(int count) => string.Concat(Enumerable.Range(0, count).Select(i => $"<p>t{i}</p>"));

    private static (string Html, List<string> Text, List<string> Notes) Book(uint seed, int paragraphs, bool mixed = false)
    {
        var (html, text, notes) = (new StringBuilder(), new List<string>(), new List<string>());

        for (var i = 0; i < paragraphs; i++)
        {
            if (Next(9) == 0)
            {
                text.Add(mixed ? NextWord() : "h" + i);
                html.Append($"<h2>{text[^1]}</h2>");
            }

            var kind = mixed ? Next(8) : 0;

            if (kind == 1)
            {
                html.Append("<div class=one>");
                Paragraph(i, 3 + Next(16));
                Paragraph(i, 3 + Next(16));
                html.Append("</div>");
            }
            else if (kind == 2)
            {
                html.Append("<ul>");

                for (var item = 0; item < 5; item++)
                {
                    html.Append("<li>");
                    Paragraph(i, 2 + Next(9));
                    html.Append("</li>");
                }

                html.Append("</ul>");
            }
            else if (kind == 3)
            {
                text.Add(NextWord());
                text.Add(NextWord());
                html.Append($"<table><tr><td>{text[^2]}</td></tr><tr><td>{text[^1]}</td></tr></table>");
            }
            else Paragraph(i, 3 + Next(50));
        }

        return (html.ToString(), text, notes);

        string NextWord() => $"w{text.Count:00000}";

        void Paragraph(int i, int count)
        {
            html.Append("<p>");

            for (var w = 0; w < count; w++)
            {
                text.Add(mixed ? NextWord() : $"w{i}-{w}");
                html.Append(text[^1]);

                if (Next(60) == 0)
                {
                    var length = Next(4) switch { 0 => 100 + Next(300), 1 => 30 + Next(80), _ => 2 + Next(15) };
                    var words = Enumerable.Range(0, length).Select(n => mixed ? $"n{notes.Count + n:00000}" : $"n{i}-{w}-{n}").ToList();
                    notes.AddRange(words);
                    html.Append("<aside><p>").Append(string.Join(' ', words)).Append("</p></aside>");
                }

                html.Append(' ');
            }

            html.Append("</p>");
        }

        int Next(int below)
        {
            seed = seed * 1664525u + 1013904223u;
            return (int)(seed >> 16) % below;
        }
    }

    private static IEnumerable<BoxFragment> Under(BoxFragment fragment) => fragment.Children.SelectMany(Under).Prepend(fragment);

    // A hyphenated number is several words of the layout, and the star of a call stands at the end of one.
    private static IEnumerable<string> WordsOf(BoxFragment fragment)
    {
        var lines = Under(fragment).SelectMany(part => part.Words).GroupBy(word => word.Word.Line)
            .Select(line => string.Concat(line.OrderBy(word => word.Rect.X).Select(TextOf)));
        return Regex.Matches(string.Join(' ', lines).Replace("*", ""), @"\S+").Select(match => match.Value);

        static string TextOf(TextFragment word) => (word.Word.HasSpaceBefore ? " " : "") + word.Word.Text + (word.Word.HasSpaceAfter ? " " : "");
    }

    private static IEnumerable<string> TextWords(HtmlContainerInt container) => container.FragmentTree!.Fragmentainers.SelectMany(page => WordsOf(page.Root))
        .Where(word => Regex.IsMatch(word, @"^[thw]\d"));

    private static IEnumerable<string> NoteWordsOf(FragmentainerFragment page) => (page.FootnoteAreas ?? []).SelectMany(area => area.Bodies).SelectMany(WordsOf)
        .Where(word => Regex.IsMatch(word, @"^[a-z]\d"));

    private static List<string> NoteWords(HtmlContainerInt container) => [.. container.FragmentTree!.Fragmentainers.SelectMany(NoteWordsOf)];

    private static double UsedHeight(FragmentainerFragment page)
    {
        var text = Under(page.Root).SelectMany(part => part.Words).Select(word => word.Rect.Bottom).DefaultIfEmpty(page.Rect.Top).Max() - page.Rect.Top;
        var notes = (page.FootnoteAreas ?? []).Select(area => page.Rect.Bottom - area.DividerRect.Top).DefaultIfEmpty().Max();
        return text + notes;
    }

    private static void AssertPagesFollowOneAnother(HtmlContainerInt container) =>
        Assert.Equal(Enumerable.Range(0, container.FragmentTree!.Fragmentainers.Count), container.FragmentTree.Fragmentainers.Select(page => page.SlotIndex));

    private static void AssertHeadingsBeginPages(HtmlContainerInt container)
    {
        foreach (var page in container.FragmentTree!.Fragmentainers)
        {
            var headings = Under(page.Root).Where(part => part.Box.HtmlTag?.Name == "h2").SelectMany(Under).SelectMany(part => part.Words).ToList();
            var first = Under(page.Root).SelectMany(part => part.Words).Select(word => word.Rect.Top).DefaultIfEmpty().Min();
            Assert.All(headings, word => Assert.True(word.Rect.Top <= first, $"page {page.SlotIndex + 1}: the heading {word.Word.Text} is not at the top of its page"));
        }
    }

    // The text ends above the line over the notes, and the notes end within the page.
    private static void AssertNothingOverlaps(HtmlContainerInt container)
    {
        foreach (var page in container.FragmentTree!.Fragmentainers)
        {
            var bottoms = Under(page.Root).SelectMany(part => part.Words).Select(word => word.Rect.Bottom).ToList();

            // The underline or background of an inline belongs to a line that is there.
            foreach (var line in Under(page.Root).Concat((page.FootnoteAreas ?? []).SelectMany(area => area.Bodies).SelectMany(Under)).SelectMany(part => part.Lines))
                Assert.True(line.Line is null || line.Line.OwnerBox.LineBoxes.Contains(line.Line), $"page {page.SlotIndex + 1}: a part of an inline at {line.Rect} is of a line that is gone");

            foreach (var area in page.FootnoteAreas ?? [])
            {
                var notes = area.Bodies.SelectMany(Under).SelectMany(part => part.Words).ToList();
                Assert.All(bottoms, bottom => Assert.True(bottom <= area.DividerRect.Top + 0.5, $"page {page.SlotIndex + 1}: text ends at {bottom}, the notes begin at {area.DividerRect.Top}"));
                Assert.All(notes, word => Assert.InRange(word.Rect.Top, area.DividerRect.Bottom - 0.5, page.Rect.Bottom));
                Assert.All(notes, word => Assert.True(word.Rect.Bottom <= page.Rect.Bottom + 0.5, $"page {page.SlotIndex + 1}: a note ends at {word.Rect.Bottom}, the page at {page.Rect.Bottom}"));

                var lines = notes.GroupBy(word => word.Word.Line).Select(line => (Top: line.Min(word => word.Rect.Top), Bottom: line.Max(word => word.Rect.Bottom))).OrderBy(line => line.Top).ToList();
                Assert.All(lines.Zip(lines.Skip(1)), pair => Assert.True(pair.Second.Top >= pair.First.Bottom - 3 || pair.Second.Top == pair.First.Top, $"page {page.SlotIndex + 1}: note lines at {pair.First} and {pair.Second}"));
            }
        }
    }
}

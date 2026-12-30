using PeachPDF.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A word longer than several lines is hyphenated on each of them (css-text-3 section 5.3: every hyphenation opportunity is a place a line may end).
    /// It was hyphenated once, and its rest ran over the edge of the box or the page. The expected lines are those of Chromium.
    /// </summary>
    public class LongWordHyphenationTests
    {
        private const string Word = "Donau&shy;dampf&shy;schifffahrts&shy;gesellschafts&shy;kapitäns&shy;mütze";
        private const string Style = "font:14px/20px DejaVu Serif,serif;";

        [Theory]
        [InlineData("horizontal-tb")]
        [InlineData("vertical-rl")]
        public async Task ALongWord_IsHyphenatedOnEveryLine(string mode)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id=a style='{Style}writing-mode:{mode};inline-size:112px'>{Word} x</div>"), pageWidth: 400, pageHeight: 400);

            Assert.Equal(["Donaudampf-", "schifffahrts-", "gesellschafts-", "kapitänsmütze", "x"], Lines(LayoutHarness.FindById(root, "a")!));
        }

        /// <summary>
        /// A part wider than the line does not take the parts after it along: "gesellschafts-" is wider than the 90 pixels.
        /// </summary>
        [Fact]
        public async Task APartWiderThanTheLine_StandsAlone()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id=a style='{Style}width:90px'>{Word} x</div>"), pageWidth: 400, pageHeight: 400);

            Assert.Equal(["Donau-", "dampf-", "schifffahrts-", "gesellschafts-", "kapitäns-", "mütze x"], Lines(LayoutHarness.FindById(root, "a")!));
        }

        /// <summary>
        /// <c>hyphenate-limit-lines</c> holds for the rest of a word as for a word.
        /// </summary>
        [Fact]
        public async Task TheLimitOfHyphenatedLines_HoldsForTheRestOfTheWord()
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id=a style='{Style}width:90px;hyphenate-limit-lines:2'>{Word}</div>"), pageWidth: 400, pageHeight: 400);

            Assert.Equal(["Donau-", "dampf-", "schifffahrtsgesellschaftskapitänsmütze"], Lines(LayoutHarness.FindById(root, "a")!));
        }

        /// <summary>
        /// The narrowest a box can be is the widest part of the word with its hyphen, so a table column takes no more than that.
        /// </summary>
        [Theory]
        [InlineData("<div id=a style='width:min-content'>{0}</div>")]
        [InlineData("<table style='width:100px'><tr><td id=a style='padding:0'>{0}</td><td>Text neben der Spalte</td></tr></table>")]
        public async Task TheNarrowestWidth_IsTheWidestPart(string html)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='{Style}'>{string.Format(html, Word)}<div id=b style='float:left'>gesellschafts-</div></div>"), pageWidth: 500, pageHeight: 500);
            var box = LayoutHarness.FindById(root, "a")!;

            Assert.Equal(LayoutHarness.FindById(root, "b")!.Size.Width, box.ClientRight - box.ClientLeft, 0.6);
            Assert.Equal(["Donaudampf-", "schifffahrts-", "gesellschafts-", "kapitäns-", "mütze"], Lines(box));
        }

        /// <summary>
        /// The parts go on on the next page, none lost and none twice, also where <c>hyphenate-limit-last</c> takes the last hyphen of a page away.
        /// </summary>
        [Theory]
        [InlineData("none", 60)]
        [InlineData("none", 80)]
        [InlineData("none", 100)]
        [InlineData("always", 60)]
        [InlineData("always", 80)]
        [InlineData("always", 100)]
        public async Task ALongWordOverAPageBreak_KeepsItsText(string last, int height)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div id=a style='{Style}orphans:1;widows:1;width:125px;hyphenate-limit-last:{last}'>Ein {Word} und {Word} aus {Word} x</div>"),
                pageWidth: 400, pageHeight: height, margin: 0);

            Assert.True(container.FragmentTree!.Fragmentainers.Count > 1);
            Assert.Equal("EinDonaudampfschifffahrtsgesellschaftskapitänsmützeundDonaudampfschifffahrtsgesellschaftskapitänsmützeausDonaudampfschifffahrtsgesellschaftskapitänsmützex",
                string.Concat(Lines(LayoutHarness.FindById(root, "a")!)).Replace("-", "").Replace(" ", ""));
            Assert.Equal(Words(container).Count, Words(container).Distinct().Count());
        }

        private static List<CssRect> Words(PeachBrackets.Html.HtmlContainerInt container)
        {
            var words = new List<CssRect>();
            foreach (var page in container.FragmentTree!.Fragmentainers) Collect(page.Root);
            return words;

            void Collect(PeachBrackets.Html.Fragments.BoxFragment fragment)
            {
                words.AddRange(fragment.Words.Select(word => word.Word));
                foreach (var child in fragment.Children) Collect(child);
            }
        }

        private static string[] Lines(CssBox box) =>
            [.. box.LineBoxes.Select(line => string.Join(' ', line.Words.Select(word => word.Text)))];
    }
}

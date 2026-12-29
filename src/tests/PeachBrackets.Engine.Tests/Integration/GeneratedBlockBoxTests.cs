using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachDrawing.Core;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Generated content that is a box of its own (`display: block`, a float, an absolutely positioned or an inline-block one) is sized, aligned and painted as
    /// the element with the same style would be: css-content-3 section 2 has it laid out as if it were a child element. A step number in a round badge
    /// (`li::before { position: absolute; width: 18pt; height: 18pt; ... }`) had its background drawn round the digit alone.
    /// </summary>
    public class GeneratedBlockBoxTests
    {
        private const string Long = "Chapter one two three four five six seven eight nine ten eleven twelve";

        public static TheoryData<string, string> Boxes => new()
        {
            { "position: absolute; left: 0; top: 0; width: 40pt; height: 30pt; line-height: 30pt; text-align: center; border: 1pt solid red", "1" },
            { "display: block; padding: 3pt; border: 1pt solid red", "Chapter 1" },
            { "display: block; padding: 3pt 9pt; border: 1pt solid red", Long },
            { "display: block; width: 60pt; margin: 0 auto; text-align: right", "one" },
            { "display: block; margin-left: 12pt; text-align: center", "one" },
            { "float: left; width: 40pt; height: 30pt; text-align: center; border: 1pt solid red", "5" },
            { "float: left; padding: 2pt 4pt; font-size: 30pt; line-height: 1", "M" },
            { "display: inline-block; width: 40pt; height: 30pt; text-align: center; border: 1pt solid red", "7" },
            { "display: inline-block; width: 40pt; padding: 2pt; text-align: center", "one two three" },
            { "display: flex; align-items: center; justify-content: center; width: 40pt; height: 30pt; border: 1pt solid red", "2" },
            { "display: grid; padding: 4pt; text-align: center", "one" },
            { "display: inline-flex; padding: 4pt", "one" },
        };

        [Theory]
        [MemberData(nameof(Boxes))]
        public async Task AGeneratedBox_IsPlacedAndPainted_AsAnElementWithItsStyle(string style, string text)
        {
            var generated = await BoxAsync($"#p::before {{ content: '{text}'; background: #fc9; {style} }}", "");
            var element = await BoxAsync($"#p div {{ background: #fc9; {style} }}", $"<div>{text}</div>");

            Assert.Equal(element.Box.X, generated.Box.X, 0.05);
            Assert.Equal(element.Box.Y, generated.Box.Y, 0.05);
            Assert.Equal(element.Box.Width, generated.Box.Width, 0.05);
            Assert.Equal(element.Box.Height, generated.Box.Height, 0.05);

            Assert.Equal(element.Words.Count, generated.Words.Count);
            Assert.NotEmpty(generated.Words);
            Assert.All(element.Words.Zip(generated.Words), pair =>
            {
                Assert.Equal(pair.First.X, pair.Second.X, 0.05);
                Assert.Equal(pair.First.Y, pair.Second.Y, 0.05);
            });
        }

        // The number of a page inside generated content is known after layout only, and the text is then set again: that of a flex container is in a box inside it.
        [Fact]
        public async Task TheTextOfAGeneratedFlexBox_IsSetAgain_WhenAPageNumberIsKnown()
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>#l::before { display: flex; content: target-counter(attr(href), page) }</style><a id='l' href='#t'></a><p id='t' style='break-before: page'>x</p>"));

            Assert.Contains(WordsUnder(container.FragmentTree!.Fragmentainers[0].Root), word => word.Word.Text == "2");
        }

        private static async Task<(Rect Box, List<Rect> Words)> BoxAsync(string css, string content)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<style>{css}</style><div id='p' style='position: relative; width: 200pt; font: 10pt Arial'>{content}<b>text beside it</b></div>"));

            var parent = LayoutHarness.FindById(root, "p")!;
            var box = LayoutHarness.Descendants(parent).First(b => b.IsBeforePseudoElement || (content.Length > 0 && b.HtmlTag?.Name == "div" && b != parent));
            var fragment = FragmentOf(container.FragmentTree!.Fragmentainers[0].Root, box)!;

            return (Assert.Single(fragment.Lines).Rect, [.. WordsUnder(fragment).Select(word => word.Rect)]);
        }

        private static BoxFragment? FragmentOf(BoxFragment fragment, CssBox box) =>
            ReferenceEquals(fragment.Box, box) ? fragment : fragment.Children.Select(child => FragmentOf(child, box)).FirstOrDefault(found => found is not null);

        private static IEnumerable<TextFragment> WordsUnder(BoxFragment fragment) => fragment.Words.Concat(fragment.Children.SelectMany(WordsUnder));
    }
}

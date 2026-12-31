using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Generated content in a line of text (part of BookProof issue 450). <c>vertical-align</c> puts a <c>::before</c>, <c>::after</c> or <c>::first-letter</c> where it puts a
    /// <c>&lt;span&gt;</c>, and a picture in a <c>content</c> list has the size and the place an <c>&lt;img&gt;</c> in that box has
    /// (<see href="https://www.w3.org/TR/CSS2/visudet.html#line-height">CSS 2.1 section 10.8</see>, <see href="https://www.w3.org/TR/css-content-3/#content-property">css-content-3 section 2</see>).
    /// </summary>
    public class GeneratedContentInALineTests
    {
        private const string Picture = "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 width=%2216%22 height=%2240%22/%3E";
        private const string PictureOfAShapeOnly = "data:image/svg+xml,%3Csvg xmlns=%22http://www.w3.org/2000/svg%22 viewBox=%220 0 4 1%22/%3E";

        public static TheoryData<string, string> Aligned()
        {
            var data = new TheoryData<string, string>();

            foreach (var align in (string[])["super", "sub", "top", "bottom", "middle", "text-top", "text-bottom", "4pt", "-20%"])
            {
                data.Add(align, "font-size:6pt;line-height:1");
                data.Add(align, "font-size:14pt");
            }

            return data;
        }

        [Theory]
        [MemberData(nameof(Aligned))]
        public async Task VerticalAlignOfGeneratedContent_IsThatOfASpan(string align, string font)
        {
            var style = $"vertical-align:{align};{font}";

            var spans = await WordsOf($"<p><span style='{style}'>1</span>text <b>note<span style='{style}'>2</span></b> x</p><p>z</p>");
            var generated = await WordsOf($"<style>p.a::before{{content:'1';{style}}}b::after{{content:'2';{style}}}</style><p class='a'>text <b>note</b> x</p><p>z</p>");
            var letters = await WordsOf($"<style>p.a::first-letter{{{style}}}</style><p class='a'>1text <b>note<span style='{style}'>2</span></b> x</p><p>z</p>");

            Assert.Equal(spans, generated);
            Assert.Equal(spans, letters);
        }

        [Theory]
        [InlineData("")]
        [InlineData("vertical-align:super")]
        [InlineData("vertical-align:top")]
        [InlineData("vertical-align:text-bottom")]
        [InlineData("display:inline-block")]
        [InlineData("display:inline-block;width:12pt;height:24pt")]
        [InlineData("display:inline-block;padding:4pt;border:1pt solid")]
        [InlineData("display:block")]
        [InlineData("display:block;text-align:center")]
        [InlineData("float:left;margin-right:5pt")]
        [InlineData("position:absolute;right:0")]
        [InlineData("padding:4pt;margin:0 6pt")]
        public async Task PictureInGeneratedContent_IsThatOfAnImageElement(string style)
        {
            foreach (var picture in (string[])[Picture, PictureOfAShapeOnly])
            {
                foreach (var (before, after) in ((string, string)[])[("", ""), ("a ", ""), ("a", "b")])
                {
                    var content = $"{(before.Length > 0 ? $"'{before}' " : "")}url(\"{picture}\"){(after.Length > 0 ? $" '{after}'" : "")}";

                    var elements = await WordsOf($"<p style='position:relative'><span style='{style}'>{before}<img src='{picture}'>{after}</span>x y</p><p>z</p>");
                    var generated = await WordsOf($"<style>p.a{{position:relative}}p.a::before{{content:{content};{style}}}</style><p class='a'>x y</p><p>z</p>");

                    if (picture == Picture) Assert.Contains(elements, word => word.StartsWith('#'));
                    Assert.Equal(elements, generated);
                }
            }
        }

        [Fact]
        public async Task PictureThatCannotBeRead_IsNothing()
        {
            Assert.Equal(await WordsOf("<p>x y</p><p>z</p>"),
                (await WordsOf("<style>p.a::before{content:url(\"missing.png\")}</style><p class='a'>x y</p><p>z</p>")).Where(word => !word.StartsWith('#')));
        }

        /// <summary>A page number beside a picture is known only once the pages are: the content is worked out again, and the picture stays one.</summary>
        [Fact]
        public async Task PageNumberBesideAPicture_IsThatOfTheTargetsPage()
        {
            var words = await WordsOf($"<style>a::after{{content:' (' url(\"{Picture}\") target-counter(attr(href), page) ')'}}</style>"
                + "<p><a href='#t'>see</a></p><p style='break-before:page'>two</p><p id='t' style='break-before:page'>three</p>");

            Assert.Single(words, word => word.StartsWith('#'));
            Assert.Single(words, word => word.StartsWith("3)", StringComparison.Ordinal));
        }

        [Fact]
        public async Task PictureOfContent_IsStretchedOverTheSizeTheElementStates()
        {
            // An element whose content is one picture is replaced by it, so its own size is the picture's (css-content-3 section 2).
            var words = await WordsOf($"<style>i{{content:url(\"{Picture}\");width:30pt;height:15pt}}</style><p><i>u</i> x</p>");

            Assert.Contains(words, word => word.StartsWith('#') && word.EndsWith(" 30x15"));
            Assert.DoesNotContain(words, word => word.StartsWith('u'));
        }

        [Theory]
        [InlineData("content:'x' / 'cross'")]
        [InlineData("content:'x' / 'a' attr(title)")]
        public async Task AlternativeTextAfterASlash_IsNotShown(string content)
        {
            Assert.Equal(await WordsOf("<style>p.a::before{content:'x'}</style><p class='a'>y</p>"), await WordsOf($"<style>p.a::before{{{content}}}</style><p class='a'>y</p>"));
        }

        [Theory]
        [InlineData("content:'x' /")]
        [InlineData("content:/ 'x'")]
        [InlineData("content:'x' / url(\"a.png\")")]
        public async Task ContentWithNothingOnOneSideOfASlash_IsInvalid(string content)
        {
            Assert.Equal(await WordsOf("<p>y</p>"), await WordsOf($"<style>p.a::before{{{content}}}</style><p class='a'>y</p>"));
        }

        /// <summary>
        /// The picture before a list item has its own size and stands on the baseline of the item's first line, which is as high as the picture; in Chromium too the letters of an
        /// item at 10pt/20pt are 17.1pt lower beside one 30pt high.
        /// </summary>
        [Theory]
        [InlineData("<li>x</li>", "outside")]
        [InlineData("<li><p>x</p></li>", "outside")]
        [InlineData("<li><ul style='list-style:none;margin:0;padding:0'><li>x</li></ul></li>", "outside")]
        [InlineData("<li>x</li>", "inside")]
        public async Task PictureOfAList_StandsOnTheFirstLine_WhichHasRoomForIt(string item, string position)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<div style='font:10pt/20pt Arial'><p style='margin:0'>a</p><ul style='margin:0;padding:0 0 0 40pt;list-style-position:{position};list-style-image:url(\"{Picture}\")'>{item}</ul></div>"
                    .Replace("url(\"" + Picture + "\")", "url(&quot;" + Picture + "&quot;)")));

            var words = All(container.FragmentTree!.Fragmentainers[0].Root).SelectMany(fragment => fragment.Words).ToList();
            var picture = Assert.Single(words, word => word.Word.IsImage);
            var above = Assert.Single(words, word => word.Word.Text == "a");
            var text = Assert.Single(words, word => word.Word.Text == "x");

            Assert.Equal((12, 30), (Math.Round(picture.Rect.Width, 2), Math.Round(picture.Rect.Height, 2)));
            Assert.Equal(text.Rect.Y + text.Word.OwnerBox.ActualFont.Ascent, picture.Rect.Bottom, 1);
            Assert.True(picture.Rect.Y >= above.Rect.Bottom, $"the picture at {picture.Rect.Y} is over the line that ends at {above.Rect.Bottom}");
            Assert.NotNull(root);
        }

        /// <summary>A picture of no size of its own, and a gradient, has one em each way before an item (<see href="https://www.w3.org/TR/css-lists-3/#image-markers">css-lists-3 section 3.1</see>).</summary>
        [Theory]
        [InlineData(PictureOfAShapeOnly, "10x2.5")]
        [InlineData(null, "10x10")]
        public async Task PictureOfAListWithoutASize_IsAnEm(string? picture, string size)
        {
            var image = picture is null ? "linear-gradient(red,blue)" : $"url(\"{picture}\")";

            foreach (var rule in (string[])[$"ul{{list-style-image:{image}}}", $"ul{{list-style:inside {image}}}", $"li::marker{{content:{image}}}"])
            {
                var words = await WordsOf($"<style>{rule}</style><ul><li>x</li></ul>");
                Assert.EndsWith(" " + size, Assert.Single(words, word => word.StartsWith('#')));
            }
        }

        [Theory]
        [InlineData("text-top")]
        [InlineData("text-bottom")]
        [InlineData("top")]
        [InlineData("bottom")]
        public async Task TextAlignedToAnEdge_IsAlignedByTheBoxOfItsLineHeight(string align)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                $"<p id='p' style='font:10pt/20pt Arial;margin:0'>x<span id='s' style='font-size:6pt;line-height:12pt;vertical-align:{align}'>1</span></p>"));

            var line = Assert.Single(LayoutHarness.FindById(root, "p")!.LineBoxes);
            var text = Assert.Single(line.Words, word => word.Text == "x");
            var mark = Assert.Single(line.Words, word => word.Text == "1");
            var lineBottom = line.LineTop + line.BaselineExtent!.Value.Height;
            var halfLeading = (12 - mark.OwnerBox.ActualFont.Height) / 2;

            var expected = align switch
            {
                "top" => line.LineTop,
                "bottom" => lineBottom - 12,
                "text-top" => text.Top,
                _ => text.Top + text.OwnerBox.ActualFont.Height - 12
            } + halfLeading;

            Assert.Equal(expected, mark.Top, 2);
        }

        /// <summary>The words and pictures of the first page, each with its place, and a picture with its size.</summary>
        private static async Task<List<string>> WordsOf(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<style>p{{margin:0}}</style><div style='font:10pt/20pt Arial'>{body}</div>"));

            return [.. All(container.FragmentTree!.Fragmentainers[0].Root).SelectMany(fragment => fragment.Words)
                .Where(word => word.Word.IsImage || word.Word.Text?.Trim() is { Length: > 0 })
                .Select(word => word.Word.IsImage ? $"# {word.Rect.X:0.##} {word.Rect.Y:0.##} {word.Rect.Width:0.##}x{word.Rect.Height:0.##}" : $"{word.Word.Text!.Trim()} {word.Rect.X:0.##} {word.Rect.Y:0.##}")
                .Order(StringComparer.Ordinal)];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

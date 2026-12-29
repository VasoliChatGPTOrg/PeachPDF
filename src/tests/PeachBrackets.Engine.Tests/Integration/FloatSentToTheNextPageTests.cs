using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A float whose first content has no room at the foot of a page is on the next one (css-break-3 §4.4). The text of the page before takes the whole
    /// width, and on the next page it goes round the float for all of its height.
    /// </summary>
    public class FloatSentToTheNextPageTests
    {
        private const string Picture = "<svg xmlns='http://www.w3.org/2000/svg' width='90' height='130' {0}><rect width='90' height='130' fill='#c66'/></svg>";

        private static string Text(int words) => string.Join(" ", Enumerable.Repeat("word", words));

        public static TheoryData<string, string> Floats() => new()
        {
            { "a picture", "<p id='t'>" + string.Format(Picture, "id='f' style='float:left'") + Text(260) + "</p>" },
            { "a picture on the right", "<p id='t'>" + string.Format(Picture, "id='f' style='float:right'") + Text(260) + "</p>" },
            { "a picture after words on its line", "<p id='t'>one two " + string.Format(Picture, "id='f' style='float:left'") + Text(260) + "</p>" },
            { "a picture before the paragraph", string.Format(Picture, "id='f' style='float:left'") + $"<p id='t'>{Text(260)}</p>" },
            { "a block picture", string.Format(Picture, "id='f' style='float:left;display:block'") + $"<p id='t'>{Text(260)}</p>" },
            { "a picture with a caption", "<div id='f' style='float:left'>" + string.Format(Picture, "") + $"<div>Caption</div></div><p id='t'>{Text(260)}</p>" },
            { "a picture with a caption and a border", "<div id='f' style='float:left;border:1pt solid;margin:6pt'>" + string.Format(Picture, "") + $"<div>Caption</div></div><p id='t'>{Text(260)}</p>" },
        };

        [Theory]
        [MemberData(nameof(Floats))]
        public async Task TheText_GoesRoundTheFloatOnItsPage_AndNotOnThePageBefore(string shape, string content)
        {
            // The band is 210pt high: 150pt are taken, so four lines of 12pt fit and the picture does not.
            var (root, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 250pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/12pt Arial } p { margin: 0; orphans: 1; widows: 1 }</style></head><body>" +
                $"<div style='height: 150pt'></div>{content}</body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            var floated = FloatOf(LayoutHarness.FindById(root, "f")!);
            var text = LayoutHarness.FindById(root, "t")!;
            var nextPage = container.PageTopOf(1);

            Assert.True(floated.Location.Y >= nextPage - 0.1, $"{shape}: the float is at {floated.Location.Y}, before the page at {nextPage}");

            var words = new List<CssRect>();
            Collect(text, floated, words);

            var before = words.Where(w => w.Top < nextPage - 1).ToList();
            Assert.NotEmpty(before);
            Assert.InRange(before.Min(w => w.Left), text.ClientLeft - 0.1, text.ClientLeft + 0.1);
            Assert.True(before.Max(w => w.Right) > text.ClientRight - 25, $"{shape}: the text before the float ends at {before.Max(w => w.Right)} of {text.ClientRight}");

            var beside = words.Where(w => w.Bottom > floated.Location.Y + 1 && w.Top < floated.ActualBottom - 1).ToList();
            Assert.True(beside.Count > 20, "the text has to stand beside the float, or this asserts nothing");
            foreach (var word in beside)
                Assert.False(word.Left < floated.ActualRight - 0.1 && word.Right > floated.Location.X + 0.1, $"{shape}: a word at {word.Left}..{word.Right}, {word.Top} is on the float");
        }

        [Fact]
        public async Task AFloatThatKeepsALineOnThePage_StaysThere()
        {
            var (root, container) = await PdfGeneratorLayoutHarness.LayoutAsync(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>@page { size: 300pt 250pt; margin: 20pt } " +
                "body { margin: 0; font: 10pt/12pt Arial } p { margin: 0; orphans: 1; widows: 1 }</style></head><body>" +
                "<div style='height: 150pt'></div><div id='f' style='float:left'><p id='first'>Above</p>" + string.Format(Picture, "") +
                $"</div><p id='t'>{Text(260)}</p></body></html>",
                new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);

            Assert.True(LayoutHarness.FindById(root, "f")!.Location.Y < container.PageTopOf(1));
            Assert.True(LayoutHarness.FindById(root, "first")!.Location.Y < container.PageTopOf(1));
        }

        // A block picture is laid out as a line inside a block that takes the float over from it.
        private static CssBox FloatOf(CssBox box) => box.IsFloated ? box : FloatOf(box.ParentBox!);

        private static void Collect(CssBox box, CssBox floated, List<CssRect> words)
        {
            if (ReferenceEquals(box, floated)) return;
            words.AddRange(box.Words.Where(w => !w.IsSpaces && !w.IsLineBreak));
            foreach (var child in box.Boxes) Collect(child, floated, words);
        }
    }
}

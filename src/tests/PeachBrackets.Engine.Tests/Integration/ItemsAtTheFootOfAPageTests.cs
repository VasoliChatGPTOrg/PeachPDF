using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A paragraph in a flex or grid item that has too little room for its orphans and widows goes to the next page (css-break-3 section 4.3). The item was moved there as it
    /// was laid out, with the blank foot of the page before between its lines, and the text after the container was printed over it.
    /// </summary>
    public class ItemsAtTheFootOfAPageTests
    {
        private const string Flex = "display: flex";
        private const string Grid = "display: grid; grid-template-columns: 1fr 1fr";

        /// <summary>A page has 150pt, a line 16pt and a paragraph 3pt under it. The container goes along: it would leave an empty box.</summary>
        [Theory]
        [InlineData(Flex, 7)]
        [InlineData(Flex, 8)]
        [InlineData(Grid, 7)]
        [InlineData(Grid, 8)]
        public async Task ItemsWithoutRoom_BeginTheNextPageWithTheirContainer(string container, int linesBefore)
        {
            var (words, boxes) = await PagesAsync($"<p>{Lines("a", linesBefore)}</p><div id='c' style='{container}'><div><p>{Lines("f", 3)}</p><p>{Lines("h", 3)}</p></div><div><p>{Lines("g", 3)}</p></div></div><p>{Lines("n", 2)}</p>");

            Assert.Equal(["f1@20 g1@20 f2@36 g2@36 f3@52 g3@52 h1@71 h2@87 h3@103 n1@122 n2@138"], words[1..]);
            Assert.Equal([0, 1], boxes);
        }

        /// <summary>An item that has room keeps its container on the page; the one beside it goes on alone, and the text after the container is under both.</summary>
        [Theory]
        [InlineData(Flex)]
        [InlineData(Grid)]
        public async Task ItemWithoutRoomBesideOneThatHasIt_GoesOnAlone(string container)
        {
            var (words, boxes) = await PagesAsync($"<p>{Lines("a", 7)}</p><div id='c' style='{container}'><div><p>{Lines("f", 3)}</p></div><div><p>{Lines("g", 1)}</p></div></div><p>{Lines("n", 2)}</p>");

            Assert.EndsWith("a7@116 g1@135", words[0]);
            Assert.Equal(["f1@20 f2@36 f3@52 n1@71 n2@87"], words[1..]);
            Assert.Equal([1, 1], boxes);
        }

        private static string Lines(string name, int count) => string.Join("<br>", Enumerable.Range(1, count).Select(line => name + line));

        /// <summary>The words of each page with the tops of their lines, from the top and then the left; and how many boxes the container has on it.</summary>
        private static async Task<(List<string> Words, List<int> Boxes)> PagesAsync(string body)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body{margin:0;font:10pt/16pt serif}p{margin:0 0 3pt}#c>div{flex:1}</style>" + body), pageWidth: 240, pageHeight: 190, margin: 20);
            var item = LayoutHarness.FindById(root, "c");
            var pages = container.FragmentTree!.Fragmentainers;

            return (
                [.. pages.Select(page => string.Join(' ', All(page.Root).SelectMany(box => box.Words).Where(word => word.Word.Text!.Trim().Length > 0).OrderBy(word => System.Math.Round(word.Rect.Y)).ThenBy(word => word.Rect.X)
                    .Select(word => $"{word.Word.Text}@{System.Math.Round(word.Rect.Y - (16 - word.Rect.Height) / 2)}")))],
                [.. pages.Select(page => All(page.Root).Count(box => ReferenceEquals(box.Box, item)))]);
        }

        private static IEnumerable<BoxFragment> All(BoxFragment box) => box.Children.SelectMany(All).Prepend(box);
    }
}

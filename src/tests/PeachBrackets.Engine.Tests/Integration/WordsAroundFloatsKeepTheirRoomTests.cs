using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachDrawing.Core;
using Xunit;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Whatever floats with margins of either sign stand among the text, in paragraphs, between them and in columns, every word is on a page and no word is drawn
    /// over another (CSS 2.1 section 9.5: a line that a float leaves no room is moved down). A line for which there was no room below a float at the foot of a
    /// column was drawn over the next column, and a float in the second column gave its edge to the lines of the first one on the next page: 132 pairs of words in
    /// 600 of these documents. Seeded, so a document that fails is the same one every time.
    /// </summary>
    public class WordsAroundFloatsKeepTheirRoomTests
    {
        private static string Document(Random random, out int words)
        {
            var count = 0;
            var html = new StringBuilder("<style>body{margin:0;font:10px/14px Arial}p{margin:0 0 6px}</style><div style='width:260px'>");

            for (int block = 0, blocks = random.Next(3, 9); block < blocks; block++)
            {
                html.Append(random.Next(6) switch
                {
                    0 => Float(),
                    1 => $"<p>{Float()}{Words(5, 60)}</p>",
                    2 => $"<p>{Words(3, 20)} {Float()}{Words(5, 60)}</p>",
                    3 => $"<div style='padding:4px'>{Float()}<p>{Words(5, 40)}</p><p>{Words(5, 40)}</p></div>",
                    4 => $"<div style='columns:2;clear:both'>{Words(5, 30)} {Float()}{Words(5, 60)}</div>",
                    _ => $"<p>{Words(5, 70)}</p>"
                });
            }

            words = count;
            return html.Append("</div>").ToString();

            string Words(int from, int to) =>
                string.Join(" ", Enumerable.Range(0, random.Next(from, to)).Select(_ => $"q{count++}z{new string('m', random.Next(0, 6))}"));

            string Float() =>
                $"<div style='float:{(random.Next(3) == 0 ? "right" : "left")};width:{random.Next(20, 160)}px;height:{random.Next(10, 150)}px;"
                + $"margin:{string.Join(" ", Enumerable.Range(0, 4).Select(_ => random.Next(-6, 20) + "px"))}'></div>";
        }

        private static IEnumerable<BoxFragment> WithDescendants(BoxFragment fragment) =>
            fragment.Children.SelectMany(WithDescendants).Prepend(fragment);

        private static bool Overlap(Rect a, Rect b) =>
            Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left) > 0.6 && Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top) > 0.6;

        [Theory]
        [InlineData(0)]
        [InlineData(300)]
        [InlineData(400)]
        [InlineData(530)]
        public async Task NoWordIsLostOrDrawnOverAnother(int firstSeed)
        {
            for (var seed = firstSeed; seed < firstSeed + 40; seed++)
            {
                var random = new Random(seed);
                var (_, container) = await LayoutAsync(Wrap(Document(random, out var expected)), pageHeight: random.Next(200, 420));
                var found = new HashSet<string>();

                foreach (var page in container.FragmentTree!.Fragmentainers)
                {
                    var words = WithDescendants(page.Root).SelectMany(f => f.Words).Where(w => w.Word.Text?.Trim().StartsWith('q') == true).ToList();
                    found.UnionWith(words.Select(w => w.Word.Text!.Trim()));

                    for (var i = 0; i < words.Count; i++)
                    {
                        for (var j = i + 1; j < words.Count; j++)
                            Assert.False(Overlap(words[i].Rect, words[j].Rect), $"document {seed}: {words[i].Word.Text} and {words[j].Word.Text} overlap");
                    }
                }

                Assert.Equal(expected, found.Count);
            }
        }
    }
}

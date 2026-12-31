using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// <c>vertical-align</c> applies to inline boxes and table cells (<see href="https://www.w3.org/TR/CSS2/visudet.html#propdef-vertical-align">CSS 2.1 section 10.8.1</see>): on a paragraph,
    /// a caption, a list item, a floated or absolutely placed box or a flex item it moves none of the text inside.
    /// </summary>
    public class VerticalAlignOfABlockTests
    {
        public static TheoryData<string, string> Blocks()
        {
            var blocks = new TheoryData<string, string>();

            foreach (var align in (string[])["top", "middle", "bottom", "super", "sub", "text-top", "6pt"])
            {
                blocks.Add("<p {0}>a <b>b</b></p>", align);
                blocks.Add("<table><caption {0}>a</caption><tr><td>c</td></tr></table>", align);
                blocks.Add("<ul><li {0}>a</li></ul>", align);
                blocks.Add("<div style='float:left' {0}>a</div>", align);
                blocks.Add("<div style='display:flex'><div {0}>a</div><span {0}>b</span></div>", align);
                blocks.Add("<p>x <span style='display:inline-block'><span class='k' {0}>a</span></span></p>", align);
            }

            return blocks;
        }

        [Theory]
        [MemberData(nameof(Blocks))]
        public async Task TextOfABlock_StandsWhereItStandsWithoutTheProperty(string body, string align)
        {
            Assert.Equal(await WordsOf(string.Format(body, "")), await WordsOf(string.Format(body, $"data-align='{align}'"), align));
        }

        private static async Task<List<string>> WordsOf(string body, string? align = null)
        {
            var rule = align is null ? "" : $"[data-align]{{vertical-align:{align}}}";
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<style>.k{{display:block}}{rule}</style><div style='font:10pt/20pt serif'>{body}</div>"));

            return [.. All(container.FragmentTree!.Fragmentainers[0].Root).SelectMany(fragment => fragment.Words).Where(word => word.Word.Text?.Trim() is { Length: > 0 })
                .Select(word => $"{word.Word.Text!.Trim()} {word.Rect.X:0.##} {word.Rect.Y:0.##}")];
        }

        private static IEnumerable<BoxFragment> All(BoxFragment fragment) => fragment.Children.SelectMany(All).Prepend(fragment);
    }
}

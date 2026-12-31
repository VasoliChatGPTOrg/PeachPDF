using System.Threading.Tasks;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The mark of an unordered list follows how deep it is in lists of any kind: a circle in one, a square in two or more
    /// (<see href="https://html.spec.whatwg.org/multipage/rendering.html#lists">HTML, section 15.3.8</see>).
    /// </summary>
    public class NestedListMarksTests
    {
        [Theory]
        [InlineData("<ul id='a'><li>x</li></ul>", "disc")]
        [InlineData("<ol><li><ul id='a'><li>x</li></ul></li></ol>", "circle")]
        [InlineData("<ul><li><ul id='a'><li>x</li></ul></li></ul>", "circle")]
        [InlineData("<ol><li><ol><li><ul id='a'><li>x</li></ul></li></ol></li></ol>", "square")]
        [InlineData("<ul><li><ol><li><ul id='a'><li>x</li></ul></li></ol></li></ul>", "square")]
        [InlineData("<ol><li><ul><li><ul id='a'><li>x</li></ul></li></ul></li></ol>", "square")]
        public async Task Mark_FollowsTheDepth(string lists, string expected)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(lists));

            Assert.Equal(expected, LayoutHarness.FindById(root, "a")!.ListStyleType);
        }
    }
}

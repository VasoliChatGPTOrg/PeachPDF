using System.Linq;
using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A <c>text-indent</c> in <c>em</c> is that many times the font size (css-values-4 section 6.1.1). It was rounded to a tenth of a point, which could take a word
    /// that has room to the next line.
    /// </summary>
    public class TextIndentPrecisionTests
    {
        [Theory]
        [InlineData("1em", 10.05)]
        [InlineData("2.5em", 25.125)]
        [InlineData("-.35em", -3.5175)]
        [InlineData("1em each-line", 10.05)]
        public async Task AnIndentInEmIsNotRounded(string indent, double expected)
        {
            var (root, _) = await LayoutAsync(Wrap($"<p id='p' style='font-size:10.05pt;text-indent:{indent}'>word</p>"));
            var p = FindById(root, "p")!;

            Assert.Equal(expected, Descendants(p).SelectMany(box => box.Words).First().Left - p.Location.X, tolerance: 0.001);
        }
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using PeachDrawing.Core;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// How large a form control is when its author says nothing about it: HTML section 15.5.6 ("average character width multiplied by the size"), 15.5.12 (a button is as wide as its
    /// label), 15.5.16 (a <c>select</c> as wide as its widest option, a list box as high as its rows) and 15.5.17. Protects sizes that were the same for every control, whatever its
    /// font, its label or its <c>size</c> were.
    /// </summary>
    public class FormControlSizesTests
    {
        private const string Bare = "border:0;padding:0;margin:0";

        private static async Task<Rect> SizeOfAsync(string control)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<div style='font:10pt/12pt Arial'>{control}</div>"), pageWidth: 600, pageHeight: 400, margin: 20,
                configureRenderContext: BundledFonts.PinSansSerifAsync);

            return LayoutHarness.FindById(root, "a")!.Rectangles.Values.Single();
        }

        [Theory]
        [InlineData("<input id=a size=10 style='{0}'>", "<input id=a size=30 style='{0}'>", 3)]
        [InlineData("<input id=a style='{0}'>", "<input id=a size=20 style='{0}'>", 1)]
        [InlineData("<input id=a style='{0};font-size:10pt'>", "<input id=a style='{0};font-size:20pt'>", 2)]
        [InlineData("<input id=a type=submit value=aaa style='{0}'>", "<input id=a type=submit value=aaaaaa style='{0}'>", 2)]
        [InlineData("<input id=a type=button value=aaa style='{0}'>", "<input id=a type=reset value=aaaaaa style='{0}'>", 2)]
        [InlineData("<textarea id=a cols=10 style='{0}'></textarea>", "<textarea id=a cols=20 style='{0}'></textarea>", 2)]
        public async Task TheWidthGrowsWithTheContentItIsMadeFor(string control, string other, double times)
        {
            var one = await SizeOfAsync(string.Format(control, Bare));
            var two = await SizeOfAsync(string.Format(other, Bare));

            Assert.True(one.Width > 0);
            Assert.Equal(times, two.Width / one.Width, 0.01);
        }

        [Fact]
        public async Task ASelectIsAsWideAsItsWidestOption()
        {
            var narrow = await SizeOfAsync($"<select id=a style='{Bare}'><option>aa<option>a</select>");
            var wide = await SizeOfAsync($"<select id=a style='{Bare}'><option>aa<option>aaaaaaaaaa</select>");
            var text = await SizeOfAsync("<span id=a>aaaaaaaa</span>");

            Assert.Equal(text.Width, wide.Width - narrow.Width, 0.01);
        }

        [Theory]
        [InlineData("<select id=a style='{0}'><option>a</select>", "<select id=a multiple style='{0}'><option>a</select>", 4)]
        [InlineData("<select id=a style='{0}'><option>a</select>", "<select id=a multiple size=6 style='{0}'><option>a</select>", 6)]
        [InlineData("<select id=a style='{0}'><option>a</select>", "<select id=a size=3 style='{0}'><option>a</select>", 3)]
        [InlineData("<textarea id=a rows=1 style='{0}'></textarea>", "<textarea id=a rows=5 style='{0}'></textarea>", 5)]
        [InlineData("<input id=a style='{0};font-size:10pt'>", "<input id=a style='{0};font-size:20pt'>", 2)]
        public async Task TheHeightIsThatOfTheRows(string oneLine, string control, int rows)
        {
            var line = await SizeOfAsync(string.Format(oneLine, Bare));
            var size = await SizeOfAsync(string.Format(control, Bare));

            Assert.True(line.Height > 0);
            Assert.Equal(rows, size.Height / line.Height, 0.01);
        }

        [Fact]
        public async Task TheLabelIsTheOneOfTheStandardWhenNoneIsStated()
        {
            var submit = await SizeOfAsync($"<input id=a type=submit style='{Bare}'>");
            var reset = await SizeOfAsync($"<input id=a type=reset style='{Bare}'>");

            Assert.True(submit.Width > reset.Width, $"submit {submit.Width}, reset {reset.Width}");
        }

        [Fact]
        public async Task AMeterIsFiveEmWide()
        {
            // HTML section 15.5.14: "... an 'inline-size' of '5em'".
            var meter = await SizeOfAsync("<meter id=a value=0.5></meter>");

            Assert.Equal(50, meter.Width, 0.01);
        }
    }
}

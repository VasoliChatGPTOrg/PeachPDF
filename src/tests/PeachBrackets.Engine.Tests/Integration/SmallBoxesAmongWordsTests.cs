using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// An inline-block among the words of a line: the space before and after it is drawn where the text has one and only there (css-text-3 section 4.1.1), and the width of a
    /// box that is sized to its content includes the indent of its first line (css-text-3 section 8.1). All compared with Chromium in random documents.
    /// </summary>
    public class SmallBoxesAmongWordsTests
    {
        private const string Box = "<span id='b' style='display:inline-block;width:20pt;height:5pt'></span>";

        [Theory]
        [InlineData("aa{0}cc", false, false)]
        [InlineData("aa {0}cc", true, false)]
        [InlineData("aa{0} cc", false, true)]
        [InlineData("aa {0} cc", true, true)]
        [InlineData("<b>aa </b>{0}<i> cc</i>", true, true)]
        [InlineData("<b>aa</b>{0}<i>cc</i>", false, false)]
        [InlineData("aa <a>{0}</a> cc", true, true)]
        public async Task TheSpacesAreThoseOfTheText(string text, bool before, bool after)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<p style='margin:0;font:10pt serif'>{string.Format(System.Globalization.CultureInfo.InvariantCulture, text, Box)}</p>"));

            var words = LayoutHarness.Descendants(root).SelectMany(box => box.Words).ToList();
            var first = words.Single(word => word.Text == "aa");
            var last = words.Single(word => word.Text == "cc");
            var box = LayoutHarness.FindById(root, "b")!;
            var space = first.OwnerBox.ActualWordSpacing;

            Assert.True(space > 1);
            Assert.Equal(before ? space : 0, box.Location.X - first.Right, 0.5);
            Assert.Equal(after ? space : 0, last.Left - (box.Location.X + 20), 0.5);
        }

        [Theory]
        [InlineData("<div id='a' style='float:left;text-indent:12pt'>word</div><div id='b' style='float:left'>word</div>")]
        [InlineData("<div><span id='a' style='display:inline-block;text-indent:12pt'>word</span> <span id='b' style='display:inline-block'>word</span></div>")]
        [InlineData("<div style='display:flex'><div id='a' style='text-indent:12pt'>word</div><div id='b'>word</div></div>")]
        [InlineData("<table style='border-spacing:0'><tr><td id='a' style='padding:0;text-indent:12pt'>word<td id='b' style='padding:0'>word</table>")]
        public async Task TheIndentOfTheFirstLineIsPartOfTheWidth(string html)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(html));
            var indented = LayoutHarness.FindById(root, "a")!;
            var plain = LayoutHarness.FindById(root, "b")!;

            Assert.Equal(12, indented.ActualRight - indented.Location.X - (plain.ActualRight - plain.Location.X), 0.1);
            Assert.Equal(12, LayoutHarness.Descendants(indented).SelectMany(box => box.Words).First().Left - indented.Location.X, 0.1);
        }

        /// <summary>
        /// A table without a width that has less room than its text needs: each column gets the same part of what it lacks to the width of its unbroken text (css-tables-3 section
        /// 4.4.3). The room was shared equally, so a long description stood in a narrow column beside a wide one of few words.
        /// </summary>
        [Fact]
        public async Task TheColumnsOfATableShareTheRoomByWhatTheyLack()
        {
            const string Cells = "<td id='a' style='padding:0'>aaa bbb ccc ddd eee fff ggg hhh iii jjj kkk lll mmm nnn ooo ppp</td><td id='b' style='padding:0'>aaa bbb ccc ddd</td>";
            var wide = (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<table style='border-spacing:0;font:10pt serif'><tr>{Cells}</table>"), pageWidth: 1000)).Item1;
            var narrow = (await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<div style='width:200pt'><table style='border-spacing:0;font:10pt serif'><tr>{Cells}</table></div>"), pageWidth: 1000)).Item1;

            Assert.Equal(PartOfWhatItLacks("a"), PartOfWhatItLacks("b"), 0.01);
            Assert.InRange(PartOfWhatItLacks("a"), 0.3, 0.9);
            Assert.Equal(200, WidthOf(narrow, "a") + WidthOf(narrow, "b"), 0.1);

            static double WidthOf(CssBox root, string id) => LayoutHarness.FindById(root, id)!.ActualBoxSizingWidth;

            double PartOfWhatItLacks(string id)
            {
                var least = LayoutHarness.Descendants(LayoutHarness.FindById(wide, id)!).SelectMany(box => box.Words).Max(word => word.Width);
                return (WidthOf(narrow, id) - least) / (WidthOf(wide, id) - least);
            }
        }
    }
}

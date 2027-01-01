using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Where the content of a flex or grid container begins when it is larger than the container: on both sides of it with <c>center</c> and on the start side with
    /// <c>end</c>, unless the alignment is a <c>safe</c> one, and at the start with the <c>space-*</c> distributions (css-align-3 sections 4.3 and 4.4).
    /// The places were measured in Chromium. Protects content that stood at the start whatever the alignment was.
    /// </summary>
    public class OverflowAlignmentTests
    {
        private static async Task<CssBox> LayOut(string body)
        {
            var (root, _) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 400, pageHeight: 400, margin: 80);
            return root;
        }

        private static double Across(CssBox root) =>
            LayoutHarness.FindById(root, "a")!.Location.X - LayoutHarness.FindById(root, "c")!.Location.X;

        private static double Down(CssBox root) =>
            LayoutHarness.FindById(root, "a")!.Location.Y - LayoutHarness.FindById(root, "c")!.Location.Y;

        public static TheoryData<string, double> Alignments => new()
        {
            { "start", 0 },
            { "center", -30 },
            { "end", -60 },
            { "unsafe center", -30 },
            { "unsafe end", -60 },
            { "safe center", 0 },
            { "safe end", 0 },
            { "space-between", 0 },
            { "space-around", 0 },
            { "space-evenly", 0 },
        };

        [Theory]
        [MemberData(nameof(Alignments))]
        public async Task TheItemsOfAFlexRow(string alignment, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='display:flex;width:100pt;justify-content:{alignment}'><div id='a' style='flex:none;width:80pt;height:10pt'></div><div style='flex:none;width:80pt;height:10pt'></div></div>");

            Assert.Equal(expected, Across(root), 1);
        }

        [Theory]
        [MemberData(nameof(Alignments))]
        public async Task TheItemsOfAFlexColumn(string alignment, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='display:flex;flex-direction:column;height:100pt;justify-content:{alignment}'><div id='a' style='flex:none;height:80pt'></div><div style='flex:none;height:80pt'></div></div>");

            Assert.Equal(expected, Down(root), 1);
        }

        [Theory]
        [MemberData(nameof(Alignments))]
        public async Task TheLinesOfAFlexContainer(string alignment, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='display:flex;flex-wrap:wrap;width:100pt;height:100pt;align-content:{alignment}'><div id='a' style='width:80pt;height:80pt'></div><div style='width:80pt;height:80pt'></div></div>");

            Assert.Equal(expected, Down(root), 1);
        }

        [Theory]
        [MemberData(nameof(Alignments))]
        public async Task TheColumnsOfAGrid(string alignment, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='display:grid;width:100pt;grid-template-columns:80pt 80pt;justify-content:{alignment}'><div id='a' style='height:10pt'></div><div></div></div>");

            Assert.Equal(expected, Across(root), 1);
        }

        [Theory]
        [MemberData(nameof(Alignments))]
        public async Task TheRowsOfAGrid(string alignment, double expected)
        {
            var root = await LayOut(
                $"<div id='c' style='display:grid;height:100pt;grid-template-rows:80pt 80pt;align-content:{alignment}'><div id='a'></div><div></div></div>");

            Assert.Equal(expected, Down(root), 1);
        }

        [Theory]
        [InlineData("safe right", 60)]
        [InlineData("unsafe right", 60)]
        [InlineData("safe left", 0)]
        public async Task APhysicalSideKeepsItsMeaning_WhereThereIsRoom(string alignment, double expected)
        {
            foreach (var direction in (string[])["ltr", "rtl"])
            {
                var root = await LayOut(
                    $"<div id='c' style='display:grid;direction:{direction};width:100pt;grid-template-columns:40pt;justify-content:{alignment}'><div id='a' style='height:10pt'></div></div>");

                Assert.Equal(expected, Across(root), 1);
            }
        }
    }
}

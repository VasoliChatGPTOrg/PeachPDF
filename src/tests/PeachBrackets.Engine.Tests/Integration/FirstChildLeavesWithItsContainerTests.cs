using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html;
using PeachBrackets.Html.Dom;
using PeachBrackets.Html.Fragments;
using PeachPDF.Tests.TestSupport;
using Xunit;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The break point before the first child of a container is the one before the container (css-break-3 section 3.1). When the first line of that child has no
    /// room on the page (or fewer lines than <c>orphans</c> asks for have), the container goes to the next page with it: left behind, it painted a strip of its
    /// background at the foot of the page, and an absolutely positioned box in it, such as the number of a step, was cut by the page edge.
    /// </summary>
    public class FirstChildLeavesWithItsContainerTests
    {
        private const string Badge = "<span style='position: absolute; left: 0; top: 0; width: 9pt; height: 9pt; background: red'></span>";
        private const string Item = "position: relative; background: #fc9";

        // A page holds ten lines of 10pt; the filler leaves room for less than one of them.
        [Theory]
        [InlineData("<div id='c'><div style='" + Item + "'>" + Badge + "one</div></div>")]
        [InlineData("<div id='c'><div style='" + Item + "'>one" + Badge + "</div></div>")]
        [InlineData("<div id='c'><div><div style='" + Item + "'>" + Badge + "one</div></div><p>two</p></div>")]
        [InlineData("<div id='c' style='" + Item + "'>" + Badge + "<div><p>one</p></div></div>")]
        [InlineData("<ol id='c' style='margin: 0'><li style='" + Item + "'>" + Badge + "one</li><li>two</li></ol>")]
        public async Task NothingOfTheContainer_IsLeft_WhenItsFirstLineHasNoRoom(string body)
        {
            var (root, container) = await LayoutAsync(94, body);
            var pages = container.FragmentTree!.Fragmentainers;

            Assert.Equal(2, pages.Count);
            Assert.DoesNotContain(FragmentsUnder(pages[0].Root), f => IsIn(f.Box, LayoutHarness.FindById(root, "c")!) && f.Lines.Any(line => line.Rect.Height > 0));

            var badge = LayoutHarness.Descendants(root).Single(b => b.IsAbsolutelyPositioned);
            Assert.Equal(PageTop(container, 1), badge.Location.Y, 0.05);
            Assert.Equal(PageTop(container, 1), LayoutHarness.FindById(root, "c")!.Location.Y, 0.05);
        }

        [Theory]
        [InlineData(2, 1)]
        [InlineData(1, 0)]
        public async Task TheFirstParagraphOfAContainer_KeepsItsOrphans(int orphans, int pageOfTheFirstLine)
        {
            var (root, container) = await LayoutAsync(85, $"<blockquote style='margin: 0'><p style='orphans: {orphans}; widows: 1'>one<br>two<br>three<br>four</p></blockquote>");

            var first = LayoutHarness.Descendants(root).SelectMany(b => b.Words).Single(word => word.Text == "one");
            Assert.Equal(pageOfTheFirstLine, container.SlotStartingAt(first.Top));
        }

        // The heading kept with the list that follows it goes along, as it does with a paragraph.
        [Fact]
        public async Task AHeadingAboveTheContainer_GoesWithIt()
        {
            var (root, container) = await LayoutAsync(84, "<p id='h' style='break-after: avoid'>Heading</p><div><div><p>one</p></div></div>");

            Assert.Equal(1, container.SlotStartingAt(LayoutHarness.FindById(root, "h")!.Location.Y));
        }

        // One that has more above its first line than a page holds with it would not fit there either.
        [Theory]
        [InlineData(70, 1)]
        [InlineData(95, 0)]
        public async Task AContainerThatWouldNotFitTheNextPage_StaysThere(int padding, int page)
        {
            var (root, container) = await LayoutAsync(96 - padding, $"<div id='c' style='padding-top: {padding}pt'><div><p>one</p></div></div>");

            Assert.Equal(page, container.SlotStartingAt(LayoutHarness.FindById(root, "c")!.Location.Y));
        }

        // With nothing above it on the page there is no break before the container.
        [Fact]
        public async Task AContainerThatBeginsThePage_StaysThere()
        {
            var (root, container) = await LayoutAsync(0, "<div id='c' style='padding-top: 95pt; border-top: 1pt solid'><div><p>one</p></div></div>");

            Assert.Equal(0, container.SlotStartingAt(LayoutHarness.FindById(root, "c")!.Location.Y));
            Assert.Equal(1, container.SlotStartingAt(LayoutHarness.Descendants(root).SelectMany(b => b.Words).Single().Top));
        }

        private static Task<(CssBox Root, HtmlContainerInt Container)> LayoutAsync(double filler, string body) =>
            LayoutHarness.LayoutAsync(LayoutHarness.Wrap(
                "<style>body { margin: 0; font: 8pt/10pt Arial } p { margin: 0 }</style>" + (filler > 0 ? $"<div style='height: {filler}pt; font-size: 6pt'>x</div>" : "") + body), pageHeight: 140);

        private static double PageTop(HtmlContainerInt container, int slot) => container.PageTopOf(slot);

        private static bool IsIn(CssBox box, CssBox container)
        {
            for (CssBox? at = box; at is not null; at = at.ParentBox)
            {
                if (ReferenceEquals(at, container)) return true;
            }

            return false;
        }

        private static IEnumerable<BoxFragment> FragmentsUnder(BoxFragment fragment) => fragment.Children.SelectMany(FragmentsUnder).Prepend(fragment);
    }
}

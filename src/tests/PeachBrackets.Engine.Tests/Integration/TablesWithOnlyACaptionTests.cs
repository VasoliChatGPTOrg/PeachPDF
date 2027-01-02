using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A table without rows is as wide as its caption needs. The expected places are those of Chromium.
    /// </summary>
    public class TablesWithOnlyACaptionTests
    {
        // A table is at least as wide as its captions ask for (css-tables-3 section 4.3), also where it has no columns.
        [Theory]
        [InlineData("<table id='p' style='width:auto;margin:0 auto'><caption>one three</caption></table>", 118.6, 0, 22.8, 40)]
        [InlineData("<table id='p' style='width:auto;margin-left:auto;border:3px solid;border-collapse:separate'><caption>one three</caption></table>", 237.2, 0, 22.8, 46)]
        [InlineData("<table id='p' style='width:auto;float:right'><caption>one three</caption></table>", 237.2, 0, 22.8, 40)]
        public Task ATableWithoutRowsIsAsWideAsItsCaption(string body, double left, double top, double width, double height) =>
            BoxPlaces.AssertAsync(body, left, top, width, height);
    }
}

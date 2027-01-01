using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A heading that spans the columns of a container and begins it, at the foot of a page that has room for the heading but not for a line below it. It stays with what it is the
    /// heading of (css-break-3 section 3.1), which Chromium does not do; the places are those the columns have at the top of the next page.
    /// </summary>
    public class SpanningHeadingsAtTheFootOfAPageTests
    {
        // The heading went to the next page alone, and left an empty strip of the background of its container.
        [Theory]
        [InlineData("<p style='height:180px'>top</p><div class='cols tint'><h3 class=span>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.5 | h1 0,7.5; a1-a2 0,22.5; a3-a4 97.5,22.5; tint 0-45")]
        [InlineData("<p style='height:160px'>top</p><div class='cols tint'><h3 class=span>h1</h3><div class=whole><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.5 | h1 0,7.5; a1-a4 0,22.5; tint 0-75")]
        [InlineData("<p style='height:180px'>top</p><div class=tint><div class=cols><h3 class=span>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div></div>",
            "top 0,7.5 | h1 0,7.5; a1-a2 0,22.5; a3-a4 97.5,22.5; tint 0-45")]
        public Task TheContainer_GoesWithTheHeadingItBeginsWith(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // Nothing moves where a line has room below the heading.
        [Theory]
        [InlineData("<p style='height:140px'>top</p><div class='cols tint'><h3 class=span>h1</h3><p>a1<br>a2<br>a3<br>a4</p></div>",
            "top 0,7.5; h1 0,112.5; a1-a2 0,127.5; a3-a4 97.5,127.5; tint 105-150")]
        public Task TheContainer_StaysWhereTheHeadingDoes(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A heading a column begins with, or several, in columns balanced to their content: what it is the heading of stays below it, and the columns are as high as that takes (css-break-3 section 3.1). The places were measured in Chromium's print.
    /// </summary>
    public class HeadingsThatBeginColumnsTests
    {
        // The heading was alone in the first column and the box at the top of the second.
        [Theory]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class=whole><p>u1</p></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1 0,37.1; b1 0,52.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class=whole><p>u1<br>u2</p></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u2 0,37.1; b1 0,67.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u3 0,37.1; b1 0,82.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class=whole><p>u1<br>u2<br>u3<br>u4</p></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u4 0,37.1; b1 0,97.1")]
        public Task ABoxThatAvoidsABreak_StaysBelowTheHeading(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // All of its lines were in the second column.
        [Theory]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><p>u1</p></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1 0,37.1; b1 0,52.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><p>u1<br>u2</p></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u2 0,37.1; b1 0,67.1")]
        public Task AParagraph_StaysBelowTheHeading(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The second one went on with what follows it, and left the first behind.
        [Theory]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><h3>h2</h3><div class=whole><p>u1</p></div></div><p>b1</p>",
            "top 0,7.1; h1-h2 0,22.1; u1 0,52.1; b1 0,67.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><h3>h2</h3><div class=whole><p>u1<br>u2<br>u3</p></div></div><p>b1</p>",
            "top 0,7.1; h1-h2 0,22.1; u1-u3 0,52.1; b1 0,97.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><h3>h2</h3><p>u1<br>u2</p></div><p>b1</p>",
            "top 0,7.1; h1-h2 0,22.1; u1-u2 0,52.1; b1 0,82.1")]
        public Task TwoHeadings_StayAboveWhatFollowsThem(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The break after the box is the one after the heading at its end.
        [Theory]
        [InlineData("<p>top</p><div class=cols><div><h3>h1</h3></div><div class=whole><p>u1</p></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1 0,37.1; b1 0,52.1")]
        [InlineData("<p>top</p><div class=cols><div><h3>h1</h3></div><p>u1<br>u2</p></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u2 0,37.1; b1 0,67.1")]
        public Task AHeadingInABoxOfItsOwn_StaysAboveWhatFollowsIt(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // How high they are is known from the measurement the columns are balanced by.
        [Theory]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><table class=whole><tr><td><p>u1</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1 0,37.1; b1 0,52.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><h3>h2</h3><table class=whole><tr><td><p>u1<br>u2<br>u3</p></td></tr></table></div><p>b1</p>",
            "top 0,7.1; h1-h2 0,22.1; u1-u3 0,52.1; b1 0,97.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class='grid whole'><div><p>u1<br>u2</p></div></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u2 0,37.1; b1 0,67.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><div class=row><div class=whole><p>u1<br>u2<br>u3</p></div></div></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u3 0,37.1; b1 0,82.1")]
        [InlineData("<p>top</p><div class=cols><h3>h1</h3><ul><li class=whole><p>u1<br>u2<br>u3</p></li></ul></div><p>b1</p>",
            "top 0,7.1; h1 0,22.1; u1-u3 15,37.1; b1 0,82.1")]
        public Task ATableAGridAFlexRowOrAList_StaysBelowTheHeading(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// List items with a marker and nothing else. The expected places are those of Chromium, but for the markers, which stand 1.7 points further from the text here.
    /// </summary>
    public class EmptyListItemsTests
    {
        // The marker stands on a line, and the item is as high as that line, so that the marker of the next item is below it (CSS Lists 3 section 3.5).
        [Theory]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px'><li></li><li></li><li>a1</li></ol><p>b1</p>", "1. 5,7.1; 2. 5,22.1; 3. 5,37.1; a1 15,37.1; b1 0,52.1")]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px'><li><div style='float:left;width:20px;height:50px'></div></li><li>a1</li></ol>", "1. 5,7.1; 2. 20,22.1; a1 30,22.1")]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px'><li style='line-height:40px'></li><li>a1</li></ol>", "1. 5,14.6; 2. 5,37.1; a1 15,37.1")]
        [InlineData("<div style='height:180px'>a1</div><ol style='margin:0;padding:0 0 0 20px'><li></li><li></li><li>b1</li></ol>", "a1 0,7.1; 1. 5,142.1 | 2. 5,7.1; 3. 5,22.1; b1 15,22.1")]
        public Task AnEmptyItemIsAsHighAsTheLineOfItsMarker(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // An item without a marker or with a line of its own gets no other, and a stated height stays.
        [Theory]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px;list-style:none'><li></li><li>a1</li></ol>", "a1 15,7.1")]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px'><li style='height:0'></li><li>a1</li></ol>", "2. 5,7.1; a1 15,7.1; 1. 5,7.1")]
        [InlineData("<ol style='margin:0;padding:0 0 0 20px'><li><p></p><p>a1</p></li></ol>", "1. 5,7.1; a1 15,7.1")]
        public Task OtherItemsKeepTheirHeight(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

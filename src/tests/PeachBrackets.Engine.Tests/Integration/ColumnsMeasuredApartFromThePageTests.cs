using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Columns in a grid or flex item, which is measured at a place where it does not stay: the foot of the page that runs through it there says nothing about how high it is. The places were measured in Chromium's print.
    /// </summary>
    public class ColumnsMeasuredApartFromThePageTests
    {
        // The item was measured lower than its columns are, and the row below it was printed over their last lines.
        [Theory]
        [InlineData("<div style='height:140px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a5 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a5 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=row><div><p>l1</p></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a5 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a5 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><div class=grid><div><p>l1</p></div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,97.1; a1-a3 97.5,97.1; a4-a5 146.2,97.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a6 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a6 146.2,112.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4</p><p>c1</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a2 97.5,112.1; a3-a4 146.2,112.1; c1 146.2,142.1 | b1-b2 0,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4</p><p>c1</p></div></div></div><p>b1<br>b2</p>",
            "top 0,7.1; l1 0,112.1; a1-a2 97.5,112.1; a3-a4 146.2,112.1; c1 146.2,142.1 | b1-b2 0,7.1")]
        public Task TheNextRow_IsBelowTheColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A line that reached the foot of the page in the measurement was taken to the next column.
        [Theory]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5</p></div></div></div><div class=grid><div><p>b1<br>b2</p></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,112.1; a1-a3 97.5,112.1; a4-a5 146.2,112.1 | b1-b2 0,7.1; e1 97.5,7.1")]
        [InlineData("<div style='height:120px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7</p></div></div></div><div class=grid><div><p>b1<br>b2</p></div><div><p>e1<br>e2<br>e3<br>e4</p></div></div>",
            "top 0,7.1; l1 0,97.1; a1-a4 97.5,97.1; a5-a7 146.2,97.1 | b1-b2 0,7.1; e1-e4 97.5,7.1")]
        [InlineData("<div style='height:100px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><p>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9</p></div></div></div><div class=row><div><p>b1<br>b2</p></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,82.1; a1-a5 97.5,82.1; a6-a9 146.2,82.1 | b1-b2 0,7.1; e1 97.5,7.1")]
        public Task ColumnsThatFillTheRestOfThePage_KeepTheirLines(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // A paragraph moved below the foot of the page in the measurement made the item higher or lower than it is.
        [Theory]
        [InlineData("<div style='height:70px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><div class=whole><p>u1<br>u2</p></div><p>v1<br>v2<br>v3<br>v4<br>v5<br>v6<br>v7<br>v8<br>v9</p></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,59.6; u1-u2 97.5,59.6; v5-v9 146.2,59.6; v1-v4 97.5,89.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:90px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7<br>u8<br>u9</p></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,74.6; u1-u5 97.5,74.6; u6-u9 146.2,74.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:90px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><div class=gap><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7<br>u8<br>u9</p></div></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,74.6; u1-u4 97.5,80.6; u5-u9 146.2,74.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:110px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7</p></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,89.6; u1-u4 97.5,89.6; u5-u7 146.2,89.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:120px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><div class=whole><p>u1<br>u2</p></div><p>v1<br>v2<br>v3<br>v4<br>v5</p></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,97.1; u1-u2 97.5,97.1; v3-v5 146.2,97.1; v1-v2 97.5,127.1 | e1 97.5,7.1")]
        [InlineData("<div style='height:130px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><div class=gap><p>u1<br>u2<br>u3<br>u4<br>u5</p></div></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,104.6; u1-u2 97.5,110.6; u3-u5 146.2,104.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=grid><div><p>l1</p></div><div><div class=cols><p>u1<br>u2<br>u3<br>u4<br>u5</p></div></div></div><div class=grid><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,112.1; u1-u3 97.5,112.1; u4-u5 146.2,112.1 | e1 97.5,7.1")]
        [InlineData("<div style='height:70px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><div class=whole><p>u1<br>u2</p></div><p>v1<br>v2<br>v3<br>v4<br>v5<br>v6<br>v7<br>v8<br>v9</p></div></div></div><div class=row><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,59.6; u1-u2 97.5,59.6; v5-v9 146.2,59.6; v1-v4 97.5,89.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:90px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><div class=gap><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7<br>u8<br>u9</p></div></div></div></div><div class=row><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,74.6; u1-u4 97.5,80.6; u5-u9 146.2,74.6 | e1 97.5,7.1")]
        [InlineData("<div style='height:120px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><p>u1<br>u2<br>u3<br>u4<br>u5<br>u6<br>u7</p></div></div></div><div class=row><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,97.1; u1-u4 97.5,97.1; u5-u7 146.2,97.1 | e1 97.5,7.1")]
        [InlineData("<div style='height:140px'>top</div><div class=row><div><p>l1</p></div><div><div class=cols><div class=whole><p>u1<br>u2</p></div><p>v1<br>v2<br>v3</p></div></div></div><div class=row><div></div><div><p>e1</p></div></div>",
            "top 0,7.1; l1 0,112.1; u1-u2 97.5,112.1; v1-v3 146.2,112.1 | e1 97.5,7.1")]
        public Task TheRowIsAsHighAsItsColumns(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

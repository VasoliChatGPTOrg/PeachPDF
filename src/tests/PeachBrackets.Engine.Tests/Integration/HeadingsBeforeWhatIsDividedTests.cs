using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A heading stays with what begins the box below it, where that box is divided although it asks not to be (css-break-3 section 4.4). The places were measured in Chromium's print.
    /// </summary>
    public class HeadingsBeforeWhatIsDividedTests
    {
        // The heading stayed alone at the foot of the page, or the box began a page of its own.
        [Theory]
        [InlineData("<div style='height:20px'>top</div><h3>h1</h3><table class=whole><tr><td>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12<br>a13</table><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a9 0,22.1 | a10-a13 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:20px'>top</div><h3>h1</h3><table class=whole><tr><td>a1<br>a2<br>a3<br>a4<br>a5<br>a6<tr><td>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7</table><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a6 0,22.1; b1-b3 0,112.1 | b4-b7 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:20px'>top</div><h3>h1</h3><div class='stack whole'><div>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12<br>a13</div></div><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a9 0,22.1 | a10-a13 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><table class=whole><tr><td>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12<br>a13</table><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a9 0,22.1 | a10-a13 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><table class=whole><tr><td>a1<br>a2<br>a3<br>a4<br>a5<br>a6<tr><td>b1<br>b2<br>b3<br>b4<br>b5<br>b6<br>b7</table><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a6 0,22.1; b1-b3 0,112.1 | b4-b7 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><div class='stack whole'><div>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10<br>a11<br>a12<br>a13</div></div><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a9 0,22.1 | a10-a13 0,7.1; c1 0,67.1")]
        [InlineData("<div style='height:20px'>top</div><h3>p1</h3><div class='stack whole'><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12</p><p>r1<br>r2<br>r3<br>r4<br>r5<br>r6<br>r7<br>r8<br>r9<br>r10<br>r11<br>r12</p></div>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q12 0,7.1; r1-r7 0,52.1 | r8-r12 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table class=whole><tr><td>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12</td></tr></table><p>z1</p>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q12 0,7.1; z1 0,52.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table class=whole><tr><td>q1<br>q2<br>q3<br>q4<br>q5<br>q6</td></tr><tr><td>r1<br>r2<br>r3<br>r4<br>r5<br>r6</td></tr></table><p>z1</p>",
            "top 0,7.1 | p1 0,7.1; q1-q6 0,22.1; r1-r3 0,112.1 | r4-r6 0,7.1; z1 0,52.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><div class='row whole'><div>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12<br>q13</div></div><p>z1</p>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q13 0,7.1; z1 0,67.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><div class='cols whole'><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12<br>q13<br>q14<br>q15<br>q16<br>q17<br>q18<br>q19<br>q20<br>q21<br>q22<br>q23<br>q24<br>q25</p></div><p>z1</p>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1; q10-q18 97.5,22.1 | q19-q22 0,7.1; q23-q25 97.5,7.1; z1 0,67.1")]
        public Task BeforeABoxHigherThanAPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The box has room on a page of its own, but not with its heading.
        [Theory]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><div class=whole>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10</div><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a8 0,22.1 | a9-a10 0,7.1; c1 0,37.1")]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><table class=whole><tr><td>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10</table><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a8 0,22.1 | a9-a10 0,7.1; c1 0,37.1")]
        [InlineData("<div style='height:120px'>top</div><h3>h1</h3><div class='row whole'><div>a1<br>a2<br>a3<br>a4<br>a5<br>a6<br>a7<br>a8<br>a9<br>a10</div></div><p>c1</p>",
            "top 0,7.1 | h1 0,7.1; a1-a8 0,22.1 | a9-a10 0,7.1; c1 0,37.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table class=whole><tr><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q8 0,22.1 | q9-q10 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><div class='row whole'><div>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11</div><div>x</div></div>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1; x 97.5,22.1 | q10-q11 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table class=whole><tr><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6</p><p>r1<br>r2<br>r3<br>r4</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q6 0,22.1; r1-r2 0,112.1 | r3-r4 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table class=whole><tr><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6</p><p>r1<br>r2<br>r3<br>r4<br>r5</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q6 0,22.1; r1-r3 0,112.1 | r4-r5 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><div class='stack whole'><div><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12<br>q13</p></div><div>x</div></div>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q13 0,7.1; x 0,67.1")]
        public Task BeforeABoxThatFillsAPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The same with a row that asks not to be divided.
        [Theory]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q8 0,22.1 | q9-q10 0,7.1")]
        [InlineData("<p>top</p><h3  style='break-before:page'>p1</h3><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q8 0,22.1 | q9-q10 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q11 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><header><h3>p1</h3></header><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q11 0,7.1")]
        [InlineData("<p>top</p><h3  style='break-before:page'>p1</h3><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q12 0,7.1")]
        [InlineData("<div style='height:120px'>top</div><h3>p1</h3><table><tr class=whole><td><p>q1<br>q2<br>q3<br>q4<br>q5<br>q6<br>q7<br>q8<br>q9<br>q10<br>q11<br>q12<br>q13<br>q14<br>q15</p></td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q9 0,22.1 | q10-q15 0,7.1")]
        public Task BeforeARowThatFillsAPage(string body, string places) => WordsOnPages.AssertAsync(body, places);

        // The heading or the table is in a box of its own.
        [Theory]
        [InlineData("<div style='height:20px'>top</div><h3>p1</h3><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table>",
            "top 0,7.1 | p1 0,7.1; q1-q4 0,22.1; r1-r4 0,82.1 | s1-s4 0,7.1; t1-t4 0,67.1")]
        [InlineData("<div style='height:100px'>top</div><h3>p1</h3><div class='tint whole'><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table></div>",
            "top 0,7.1 | p1 0,7.1; q1-q4 0,22.1; r1-r4 0,82.1; tint 15-150 | s1-s4 0,7.1; t1-t4 0,67.1; tint 0-120")]
        [InlineData("<div style='height:20px'>top</div><div class=tint><header><h3>p1</h3></header><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table></div>",
            "top 0,7.1 | p1 0,7.1; q1-q4 0,22.1; r1-r4 0,82.1; tint 0-150 | s1-s4 0,7.1; t1-t4 0,67.1; tint 0-120")]
        [InlineData("<div style='height:20px'>top</div><header><h3>p1</h3></header><div class=tint><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table></div>",
            "top 0,7.1 | p1 0,7.1; q1-q4 0,22.1; r1-r4 0,82.1; tint 15-150 | s1-s4 0,7.1; t1-t4 0,67.1; tint 0-120")]
        [InlineData("<div style='height:20px'>top</div><div class='tint pad'><header><h3>p1</h3></header><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table></div>",
            "top 0,7.1 | p1 3,10.1; q1-q4 3,25.1; r1-r4 3,85.1; tint 0-150 | s1-s4 3,7.1; t1-t4 3,67.1; tint 0-123")]
        [InlineData("<div style='height:80px'>top</div><div class='tint pad'><p>o1<br>o2</p><header><h3>p1</h3></header><table class=whole><tr><td>q1<br>q2<br>q3<br>q4</td></tr><tr><td>r1<br>r2<br>r3<br>r4</td></tr><tr><td>s1<br>s2<br>s3<br>s4</td></tr><tr><td>t1<br>t2<br>t3<br>t4</td></tr></table></div>",
            "top 0,7.1; o1-o2 3,70.1; tint 60-150 | p1 3,7.1; q1-q4 3,22.1; r1-r4 3,82.1; tint 0-150 | s1-s4 3,7.1; t1-t4 3,67.1; tint 0-123")]
        public Task InTheBoxAround(string body, string places) => WordsOnPages.AssertAsync(body, places);
    }
}

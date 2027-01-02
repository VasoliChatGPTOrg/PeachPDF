using PeachBrackets.Engine.Tests.TestSupport;
using PeachPDF.Tests.TestSupport;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// A picture that floats to the next page, and a table beside it. The table asked in turn for the page it was on and for the one after it, and the layout of
    /// the document did not end.
    /// </summary>
    /// <remarks>The timeout only guards against a layout that does not end. The layout keeps its thread busy, so it runs on another one.</remarks>
    public class TablesBesideFloatsOfTheNextPageTests
    {
        private const string Picture = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAB4AAAA8CAAAAABUP1VDAAAAF0lEQVR4nIuKGgWjYBSMglEwCkYBOQAAXk+OB/3h8sEAAAAASUVORK5CYII=";

        private const string Style = """
            <style>p{margin:0 0 8px} ol{margin:8px 0;padding:0 0 0 20px;list-style:none} table{border-collapse:collapse;margin:8px auto}
            td{padding:2px 4px;border:1px solid #888;vertical-align:top} .whole{padding:12px;break-inside:avoid} .whole img{float:right;margin:0 0 8px 8px;width:40%}</style>
            """;

        [Theory(Timeout = 60000)]
        [InlineData(180)]
        [InlineData(184)]
        [InlineData(188.8)]
        [InlineData(192)]
        public async Task TheLayoutEnds_AndEveryWordIsPrintedOnce(double height)
        {
            var body = $"<div style='font:13.4px/15px Arial'><hr><p><br> w59 w60 w61 w62</p><div class='whole'><p>w63 w64 w65 w66 w67 w68</p><img src='{Picture}' style='height:{height}px'></div>"
                + "<p>w102 w103 <b>w104</b></p><table><tr><td><ol><li><p>w189 w190 w191 w192 <code style='padding:0 3px'>w193 w194</code> w195</p></li></ol></td>"
                + "<td>w218 w219 w220 w221 w222</td></tr><tr><td></td><td>w229 w230</td><td>w231 w232 w233</td></tr></table></div>";

            var (_, container) = await Task.Run(() => LayoutHarness.LayoutAsync(
                LayoutHarness.Wrap(Style + body), pageWidth: 225, pageHeight: 180, margin: 15, configureRenderContext: BundledFonts.PinSansSerifAsync), TestContext.Current.CancellationToken);

            var canvas = new TestRecordingGraphics();
            for (var page = 0; page < container.FragmentTree!.Fragmentainers.Count; page++) FragmentPaintHarness.PaintPage(container, canvas, page);

            Assert.Equal(
                Regex.Matches(body, @"\bw\d{2,3}\b").Select(match => match.Value).Order(),
                canvas.DrawStringCalls.Select(call => call.Text.Trim()).Where(word => word.Length > 0).Order());
        }

        // The table went to the next page with its caption and its header, and had the header above its first row there again, one over the other. Chromium
        // leaves the two at the foot of the first page and repeats the header; this engine keeps them with the first row.
        [Theory]
        [InlineData("height:100px;margin-bottom:60px", "b1 85.8,7.5; c1 85.8,23.3; d1 52.5,39")]
        [InlineData("height:140px;break-inside:avoid", "b1 33.3,7.5; c1 33.3,23.3; d1 0,39")]
        public Task TheHeadingsOfTheTableArePrintedOnce_AboveItsFirstRow(string size, string table) =>
            WordsOnPages.AssertAsync(
                $"<p>z1</p><div style='padding:10px;height:100px'><p>a1</p><div style='float:left;width:60px;{size}'></div></div>"
                + "<table style='width:100px'><caption>b1</caption><thead><tr><th>c1</th></tr></thead><tr><td>d1</td></tr></table>",
                $"z1 0,7.5; a1 7.5,30 | {table}");
    }
}

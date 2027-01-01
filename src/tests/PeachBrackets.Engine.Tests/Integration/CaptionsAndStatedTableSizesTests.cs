using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Captions and the size a table states (CSS 2.1 section 17.4: the caption is outside the table box, so a stated height is that of the rows alone; section 17.6.1: a table without cells has no border
    /// spacing). The places were measured in Chromium. Protects vertical captions as narrow as their longest word and tables made too short by the caption above them.
    /// </summary>
    public class CaptionsAndStatedTableSizesTests
    {
        [Theory]
        [InlineData("<table style='border-spacing:0'><caption>aaaa bbbb cccc</caption><tr><td style='padding:0'>dd<td style='padding:0'>eeee</table>f", "aaaa 290.6,16.7; bbbb 270.6,16.7; cccc 250.6,16.7; dd 230.6,5.6; eeee 230.6,22.2; f 210.6,1.4")]
        [InlineData("<table style='border-spacing:0;height:100pt'><caption>aa</caption><tr><td style='padding:0'>dd</table>f", "aa 290.6,50; dd 270.6,5.6; f 250.6,1.4")]
        [InlineData("<table style='border-spacing:0;height:100pt'><caption style='text-align:left;margin:10pt 5pt'>aa</caption><tr><td style='padding:0'>dd</table>f", "aa 285.6,15.6; dd 260.6,5.6; f 240.6,1.4")]
        [InlineData("<table style='border-spacing:0'><caption style='caption-side:bottom'>aa</caption><tr><td style='padding:0'>dddd</table>f", "aa 270.6,11.1; dddd 290.6,11.1; f 250.6,1.4")]
        public Task AVerticalCaption(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("<table style='border-spacing:0;height:60pt'><caption>aa</caption><tr><td style='padding:0;vertical-align:top'>dd</table>f", "aa 5.6,9.4; dd 5.6,29.4; f 1.4,89.4")]
        [InlineData("<table style='border-spacing:0;height:60pt'><caption style='caption-side:bottom'>aa</caption><tr><td style='padding:0;vertical-align:top'>dd</table>f", "aa 5.6,69.4; dd 5.6,9.4; f 1.4,89.4")]
        [InlineData("<table style='border-spacing:0;height:60pt'><caption style='caption-side:bottom;text-align:left'>aa</caption></table>f", "aa 5.6,69.4; f 1.4,89.4")]
        [InlineData("<table style='border-spacing:10pt'><caption style='text-align:left'>aa</caption></table>f", "aa 5.6,9.4; f 1.4,29.4")]
        public Task AStatedHeightIsThatOfTheRows(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

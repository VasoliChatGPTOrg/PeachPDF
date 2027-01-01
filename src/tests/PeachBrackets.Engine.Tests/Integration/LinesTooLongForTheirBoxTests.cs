using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// CSS Text 3 section 6.1: "If (after justification, if any) the inline contents of a line box are too long to fit within it, then the contents are start-aligned: any content that doesn't fit overflows the
    /// line box's end edge." The places were measured in Chromium. Protects the start of a long word, which went over the left edge of the page.
    /// </summary>
    public class LinesTooLongForTheirBoxTests
    {
        [Theory]
        [InlineData("<div style='direction:ltr;text-align:center;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 67.8,49.4")]
        [InlineData("<div style='direction:rtl;text-align:center;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 32.2,49.4")]
        [InlineData("<div style='direction:ltr;text-align:right;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 67.8,49.4")]
        [InlineData("<div style='direction:rtl;text-align:right;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 32.2,49.4")]
        [InlineData("<div style='direction:ltr;text-align:left;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 67.8,49.4")]
        [InlineData("<div style='direction:rtl;text-align:left;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 32.2,49.4")]
        [InlineData("<div style='direction:ltr;text-align:end;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 67.8,49.4")]
        [InlineData("<div style='direction:rtl;text-align:end;width:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 32.2,49.4")]
        public Task StartsAtTheStart_Horizontal(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        [Theory]
        [InlineData("<div style='direction:ltr;text-align:center;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,67.8")]
        [InlineData("<div style='direction:rtl;text-align:center;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,32.2")]
        [InlineData("<div style='direction:ltr;text-align:right;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,67.8")]
        [InlineData("<div style='direction:rtl;text-align:right;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,32.2")]
        [InlineData("<div style='direction:ltr;text-align:left;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,67.8")]
        [InlineData("<div style='direction:rtl;text-align:left;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,32.2")]
        [InlineData("<div style='direction:ltr;text-align:end;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,67.8")]
        [InlineData("<div style='direction:rtl;text-align:end;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 250.6,32.2")]
        public Task StartsAtTheStart_Vertical(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:vertical-rl", places);

        [Theory]
        [InlineData("<div style='direction:ltr;text-align:center;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,132.2")]
        [InlineData("<div style='direction:rtl;text-align:center;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,167.8")]
        [InlineData("<div style='direction:ltr;text-align:right;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,132.2")]
        [InlineData("<div style='direction:rtl;text-align:right;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,167.8")]
        [InlineData("<div style='direction:ltr;text-align:left;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,132.2")]
        [InlineData("<div style='direction:rtl;text-align:left;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,167.8")]
        [InlineData("<div style='direction:ltr;text-align:end;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,132.2")]
        [InlineData("<div style='direction:rtl;text-align:end;height:20pt;margin:40pt'>aaaaaaaaaa</div>", "aaaaaaaaaa 49.4,167.8")]
        public Task StartsAtTheStart_Upwards(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:sideways-lr", places);

        // CSS Writing Modes 4 section 7.4: line-left is the bottom in sideways-lr.
        [Theory]
        [InlineData("<div style='text-align:left'>aa</div>", "aa 9.4,194.4")]
        [InlineData("<div style='text-align:right'>aa</div>", "aa 9.4,5.6")]
        public Task LeftAndRightWhenTheLineRunsUpwards(string body, string places) => PlacesInABox.AssertAsync(body, "writing-mode:sideways-lr", places);
    }
}

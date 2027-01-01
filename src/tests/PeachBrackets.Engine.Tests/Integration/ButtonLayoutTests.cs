using PeachBrackets.Engine.Tests.TestSupport;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// HTML section 15.5.3, the button layout: the box fits its content when its width is <c>auto</c>, whatever its display is, and its content stands in the middle of its height. The places were
    /// measured in Chromium. Protects both, which were those of any other box.
    /// </summary>
    public class ButtonLayoutTests
    {
        // HTML section 15.5.3: "Otherwise, center the anonymous box vertically in the button's content box" in effect; <c>align-content</c> of CSS Box Alignment 3 section 5.1.1.
        [Theory]
        [InlineData("<button style='border:0;padding:0;font:inherit;height:80px'>a</button>b", "a 2.8,29.4; b 8.3,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;height:80px;width:120px'>a</button>b", "a 45,29.4; b 92.8,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;height:80px;width:60px'>aaa bbb ccc</button>", "aaa 12.8,19.4; bbb 32.2,19.4; ccc 22.5,39.4")]
        [InlineData("<button style='border:4px solid;padding:10px;font:inherit;height:120px;width:120px'>a</button>", "a 45,44.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;height:80px;width:120px;text-align:left'>a</button>b", "a 2.8,29.4; b 92.8,29.4")]
        public Task ItsContentIsInTheMiddleOfItsHeight(string body, string places) => PlacesInABox.AssertAsync(body, "", places);

        // HTML section 15.5.3: "If the computed value of 'inline-size' is 'auto', then the used value is the fit-content inline size."
        [Theory]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:block'>aa</button>b", "aa 5.6,9.4; b 2.8,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:block;margin:0 auto'>aa</button>b", "aa 150,9.4; b 2.8,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:block;margin-left:auto'>aa</button>b", "aa 294.4,9.4; b 2.8,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:block;width:200px'>aa</button>b", "aa 75,9.4; b 2.8,29.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:inline;width:100px'>aa</button>b", "aa 37.5,9.4; b 77.8,9.4")]
        [InlineData("<button style='border:0;padding:0;font:inherit;display:block;width:50%'>aa</button>b", "aa 75,9.4; b 2.8,29.4")]
        public Task ItsWidthIsThatOfItsContent(string body, string places) => PlacesInABox.AssertAsync(body, "", places);
    }
}

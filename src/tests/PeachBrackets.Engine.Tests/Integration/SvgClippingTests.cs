using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a clip path covers: text, overlapping shapes, a clip on the clip, and nothing at all.
    /// Each page is painted into a bitmap of one pixel a point and compared at single pixels, whose colors were measured in Chromium.
    /// </summary>
    public class SvgClippingTests
    {
        // CSS Masking 1 §6.1: "the silhouettes of the child elements are logically OR’d together", and §6.2: clip-rule is for each shape.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"><rect width=\"60\" height=\"60\"/><rect x=\"30\" y=\"30\" width=\"60\" height=\"60\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "10,10=#f00 45,45=#f00 80,80=#f00 80,10=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"><path d=\"M0 0H60V60H0z\"/><path d=\"M90 30H30V90H90z\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "10,10=#f00 45,45=#f00 80,80=#f00")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"><path clip-rule=\"evenodd\" d=\"M0 0H50V50H0zM10 10H40V40H10z\"/><path d=\"M50 50H100V100H50zM60 60H90V90H60z\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "5,25=#f00 25,25=- 55,75=#f00 75,75=#f00")]
        public Task EveryShapeOfAClipPathAddsToIt_ByItsOwnRule(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // CSS Masking 1 §6.1: text is a child a clip path can have.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"><text x=\"0\" y=\"90\" font-size=\"120\" font-weight=\"bold\">I</text></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "17,50=#f00 80,50=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"><text x=\"0\" y=\"90\" font-size=\"120\" font-weight=\"bold\">I</text><rect x=\"60\" width=\"20\" height=\"20\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "17,50=#f00 70,10=#f00 80,50=-")]
        public Task TextIsAClip(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // CSS Masking 1 §6.1: clip-path on the clipPath element, and on a shape in it, cuts what it covers.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"d\"><rect width=\"100\" height=\"50\"/></clipPath><clipPath id=\"c\" clip-path=\"url(#d)\"><rect width=\"50\" height=\"100\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "25,25=#f00 25,75=- 75,25=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"d\"><rect width=\"100\" height=\"50\"/></clipPath><clipPath id=\"c\"><rect width=\"50\" height=\"100\" clip-path=\"url(#d)\"/><rect x=\"60\" y=\"60\" width=\"40\" height=\"40\"/></clipPath><rect width=\"100\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/></svg>",
            "25,25=#f00 25,75=- 80,80=#f00")]
        public Task AClipPathIsClippedByItsOwnClip(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // CSS Masking 1 §6.1: "An empty clipping path will completely clip away the element that had the clip-path property applied."
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><clipPath id=\"c\"/><rect width=\"50\" height=\"100\" fill=\"#f00\" clip-path=\"url(#c)\"/><rect x=\"50\" width=\"50\" height=\"100\" fill=\"#f00\" clip-path=\"url(#no)\"/></svg>",
            "25,50=- 75,50=#f00")]
        [InlineData("<svg width=\"0\" height=\"0\" style=\"position:absolute\"><clipPath id=\"c\"/></svg><div style=\"width:50pt;height:50pt;background:#f00;clip-path:url(#c)\"></div><div style=\"width:50pt;height:50pt;background:#f00\"></div>",
            "25,25=- 25,75=#f00")]
        public Task AClipPathThatCoversNothingLeavesNothing(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);
    }
}

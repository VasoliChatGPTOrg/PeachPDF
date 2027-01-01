using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Masks, filters, opacity and blending of an element as one finished picture, in the order SVG gives them.
    /// Each page is painted into a bitmap of one pixel a point and compared at single pixels, whose colors were measured in Chromium.
    /// </summary>
    public class SvgGroupCompositingTests
    {
        // Compositing 1 §5 and SVG 2 §3.5: opacity is for the element with all its parts, so where two of them lie over one another only the upper one shows.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><mask id=\"m\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"100\" height=\"100\"><rect width=\"100\" height=\"50\" fill=\"#fff\"/></mask><g mask=\"url(#m)\" opacity=\".5\"><rect width=\"60\" height=\"60\" fill=\"#f00\"/><rect x=\"30\" y=\"30\" width=\"60\" height=\"60\" fill=\"#00f\"/></g></svg>",
            "10,10=#f00/128 45,45=#00f/128 80,80=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><filter id=\"f\"><feOffset dx=\"5\"/></filter><g filter=\"url(#f)\" opacity=\".5\"><rect width=\"60\" height=\"60\" fill=\"#f00\"/><rect x=\"30\" y=\"30\" width=\"60\" height=\"60\" fill=\"#00f\"/></g></svg>",
            "20,10=#f00/128 45,45=#00f/128 92,80=#00f/128")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><filter id=\"f\"><feOffset dx=\"10\"/></filter><mask id=\"m\" maskUnits=\"userSpaceOnUse\" x=\"0\" y=\"0\" width=\"100\" height=\"100\"><rect width=\"100\" height=\"50\" fill=\"#fff\"/></mask><g filter=\"url(#f)\" mask=\"url(#m)\"><rect width=\"60\" height=\"60\" fill=\"#f00\"/><rect x=\"30\" y=\"30\" width=\"60\" height=\"60\" fill=\"#00f\"/></g></svg>",
            "5,10=- 65,20=#f00 95,45=#00f 95,60=-")]
        public Task TheOpacityOfAMaskedOrFilteredElementIsThatOfTheWhole(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // CSS Masking 1 §9.2: with mask-type: alpha "the alpha values of the mask should be used", so black content lets all through.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><mask id=\"m\" style=\"mask-type:alpha\"><rect width=\"50\" height=\"100\"/><rect x=\"50\" width=\"30\" height=\"100\" fill-opacity=\".5\"/></mask><rect width=\"100\" height=\"100\" fill=\"#f00\" mask=\"url(#m)\"/></svg>",
            "25,50=#f00 65,50=#f00/128 90,50=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><mask id=\"m\" mask-type=\"alpha\"><rect width=\"50\" height=\"100\"/></mask><rect width=\"100\" height=\"100\" fill=\"#f00\" mask=\"url(#m)\"/></svg>",
            "25,50=#f00 90,50=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><mask id=\"m\"><rect width=\"50\" height=\"100\"/><rect x=\"50\" width=\"50\" height=\"100\" fill=\"#fff\"/></mask><rect width=\"100\" height=\"100\" fill=\"#f00\" mask=\"url(#m)\"/></svg>",
            "25,50=- 90,50=#f00")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><mask id=\"m\" maskContentUnits=\"objectBoundingBox\"><rect width=\".5\" height=\"1\" fill=\"#fff\"/></mask><rect x=\"20\" width=\"60\" height=\"100\" fill=\"#f00\" mask=\"url(#m)\"/></svg>",
            "25,50=#f00 45,50=#f00 55,50=-")]
        public Task AMaskOfAlphaIsAsOpaqueAsItsContent(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // Compositing 1 §5: mix-blend-mode applies to SVG elements, within the nearest isolated group, and an inline graphic is not one.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"60\" height=\"100\" fill=\"#ff0\"/><rect x=\"30\" width=\"60\" height=\"100\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/></svg>",
            "10,50=#ff0 45,50=#0f0 80,50=#0ff")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"60\" height=\"100\" fill=\"#ff0\"/><g style=\"isolation:isolate\"><rect x=\"30\" width=\"60\" height=\"100\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/></g></svg>",
            "45,50=#0ff")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"60\" height=\"100\" fill=\"#ff0\"/><g opacity=\".99\"><rect x=\"30\" width=\"60\" height=\"100\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/></g></svg>",
            "45,50=#03ffff")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><style>.b{mix-blend-mode:difference}</style><rect width=\"60\" height=\"100\" fill=\"#ff0\"/><g class=\"b\"><rect x=\"30\" width=\"60\" height=\"100\" fill=\"#0ff\"/></g></svg>",
            "45,50=#f0f")]
        [InlineData("<div style=\"background:#ff0;width:100pt\"><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"50\" height=\"100\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/></svg></div>",
            "25,50=#0f0 75,50=#ff0")]
        [InlineData("<div style=\"background:#ff0;width:100pt\"><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block;isolation:isolate\"><rect width=\"50\" height=\"100\" fill=\"#0ff\" style=\"mix-blend-mode:multiply\"/></svg></div>",
            "25,50=#0ff 75,50=#ff0")]
        public Task AnElementBlendsWithWhatIsBehindIt(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // Filter Effects 1 §8: the region is a part of the bounding box of the element, which a text has as well.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><filter id=\"f\" x=\"0\" y=\"0\" width=\"1\" height=\"1\"><feFlood flood-color=\"#f00\"/></filter><text x=\"10\" y=\"50\" font-size=\"20\" filter=\"url(#f)\">HHHH</text></svg>",
            "30,45=#f00 90,45=- 30,10=- 30,90=-")]
        public Task TheRegionOfAFilterOnTextIsTheBoxOfTheText(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);
    }
}

using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// Where the colors of a gradient lie: in the box of the shape, under its own transform, and when what it states comes from another gradient.
    /// Each page is painted into a bitmap of one pixel a point and compared at single pixels, whose colors were measured in Chromium.
    /// </summary>
    public class SvgGradientPaintTests
    {
        // SVG 2 §14.2.1: "href" names a template for the stops and every attribute the gradient does not state, over any number of them. Drawing programs write the colors in one gradient and the geometry in another.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><linearGradient id=\"g\" href=\"#a\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" x2=\"50\"/><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "1,50=#fa0005 48,50=#0700f8 90,50=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><linearGradient id=\"b\" xlink:href=\"#a\" x1=\"0\" y1=\"0\" x2=\"0\" y2=\"1\"/><linearGradient id=\"g\" xlink:href=\"#b\"/><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "50,1=#fb0004 50,98=#0400fb")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><radialGradient id=\"g\" href=\"#a\" r=\".4\"/><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "50,50=#fc0003 5,50=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\" href=\"#b\"/><linearGradient id=\"b\" href=\"#g\"/><linearGradient id=\"a\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/><rect width=\"20\" height=\"20\" fill=\"url(#a)\"/></svg>",
            "50,50=-")]
        public Task AGradientTakesWhatItDoesNotState_FromTheOneItRefersTo(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §14.2.2: with objectBoundingBox units the unit square is laid over the box, so the circle of a radial gradient is an ellipse there, and gradientTransform applies in the square before that.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><radialGradient id=\"g\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></radialGradient><rect y=\"25\" width=\"100\" height=\"50\" fill=\"url(#g)\"/></svg>",
            "50,50=#f00 72,50=#f00 78,50=#00f 50,61=#f00 50,64=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\" gradientTransform=\"rotate(90)\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></linearGradient><rect width=\"100\" height=\"40\" fill=\"url(#g)\"/></svg>",
            "5,18=#f00 95,18=#f00 5,22=#00f 95,22=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\" x2=\"1\" y2=\"1\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></linearGradient><rect width=\"100\" height=\"50\" fill=\"url(#g)\"/></svg>",
            "4,45=#f00 96,45=#00f 4,4=#f00 70,10=#f00 80,15=#00f 30,40=#00f 20,35=#f00")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\"><stop stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><path d=\"M10 50H90\" stroke=\"url(#g)\" stroke-width=\"10\"/></svg>",
            "50,50=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\"><stop stop-color=\"#f00\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><path d=\"M10 50H90\" stroke=\"url(#g) #0f0\" stroke-width=\"10\"/></svg>",
            "50,50=#0f0")]
        public Task TheBoxOfTheShapeIsTheUnitOfAGradient_AndItsTransformIsWrittenInside(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // Of two stops at one place the order makes the edge, in every cycle and not only in the first ones.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" x2=\"4\" spreadMethod=\"repeat\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/><stop offset=\"1\" stop-color=\"#00f\"/></linearGradient><rect width=\"100\" height=\"20\" fill=\"url(#g)\"/></svg>",
            "0,10=#f00 2,10=#00f 48,10=#f00 50,10=#00f 88,10=#f00 90,10=#00f 97,10=#f00 99,10=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><linearGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" x2=\"10\" spreadMethod=\"reflect\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></linearGradient><rect width=\"100\" height=\"20\" fill=\"url(#g)\"/></svg>",
            "2,10=#f00 7,10=#00f 12,10=#00f 17,10=#f00 82,10=#f00 92,10=#00f")]
        [InlineData("<div style=\"width:100pt;height:20pt;background:repeating-linear-gradient(90deg,#f00 0,#f00 2pt,#00f 2pt,#00f 4pt)\"></div>",
            "0,10=#f00 2,10=#00f 48,10=#f00 50,10=#00f 88,10=#f00 90,10=#00f 97,10=#f00 99,10=#00f")]
        public Task TheStopsOfARepeatedGradientStayInTheirOrder(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §14.2.3: fr is the radius of the circle the first color fills. When that circle is not within the outer one the two make a cone, and nothing is painted outside it.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"50\" cy=\"50\" r=\"40\" fr=\"20\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></radialGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "50,50=#f00 78,50=#f00 82,50=#00f 98,50=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"50\" cy=\"50\" r=\"20\" fr=\"10\" spreadMethod=\"repeat\"><stop offset=\".5\" stop-color=\"#f00\"/><stop offset=\".5\" stop-color=\"#00f\"/></radialGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "62,50=#f00 67,50=#00f 72,50=#f00 77,50=#00f 52,50=#f00 57,50=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><radialGradient id=\"g\" gradientUnits=\"userSpaceOnUse\" cx=\"60\" cy=\"50\" r=\"20\" fx=\"20\" fr=\"5\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"0\" stop-color=\"#00f\"/></radialGradient><rect width=\"100\" height=\"100\" fill=\"url(#g)\"/></svg>",
            "14,50=#f00 60,50=#00f 20,80=- 20,20=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><radialGradient id=\"g\" cx=\".5\" cy=\".5\" r=\".4\" fx=\".4\" fr=\".2\"><stop offset=\"0\" stop-color=\"#f00\"/><stop offset=\"0\" stop-color=\"#00f\"/></radialGradient><rect y=\"25\" width=\"100\" height=\"50\" fill=\"url(#g)\"/></svg>",
            "40,50=#f00 23,50=#f00 17,50=#00f 57,50=#f00 63,50=#00f 40,58=#f00 40,62=#00f")]
        public Task ARadialGradientStartsAtTheCircleAroundItsFocalPoint(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §13.1, "fallback": the color after url() is for a reference to no paint server.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"40\" height=\"100\" fill=\"url(#no) #0f0\"/><rect x=\"40\" width=\"20\" height=\"100\" fill=\"url(#no)\"/><rect x=\"60\" width=\"40\" height=\"100\" fill=\"url(#no) currentColor\" color=\"#f00\"/></svg>",
            "20,50=#0f0 50,50=- 80,50=#f00")]
        public Task WhatFollowsAReferenceIsPaintedWhenThereIsNothingThere(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §14.3: a pattern is a paint server for strokes too, and patternContentUnits="objectBoundingBox" measures its content in the box.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><pattern id=\"p\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"10\" height=\"20\" fill=\"#f00\"/><rect x=\"10\" width=\"10\" height=\"20\" fill=\"#00f\"/></pattern><path d=\"M0 50H100\" stroke=\"url(#p)\" stroke-width=\"20\"/></svg>",
            "5,50=#f00 15,50=#00f 65,45=#f00 75,55=#00f 5,30=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><pattern id=\"p\" width=\".5\" height=\"1\" patternContentUnits=\"objectBoundingBox\"><rect width=\".25\" height=\"1\" fill=\"#f00\"/><rect x=\".25\" width=\".25\" height=\"1\" fill=\"#00f\"/></pattern><rect width=\"80\" height=\"40\" fill=\"url(#p)\"/></svg>",
            "10,20=#f00 30,20=#00f 50,20=#f00 70,20=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><pattern id=\"q\" width=\"20\" height=\"20\" patternUnits=\"userSpaceOnUse\"><rect width=\"20\" height=\"20\" fill=\"#f00\"/></pattern><pattern id=\"p\" href=\"#q\"/><rect width=\"80\" height=\"40\" fill=\"url(#p)\"/></svg>",
            "10,20=#f00 70,35=#f00")]
        public Task APatternPaintsStrokes_AndTakesItsUnitsFromTheBox(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);
    }
}

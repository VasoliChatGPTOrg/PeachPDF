using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What a graphic in a page takes from elsewhere: from another graphic of the page, from the CSS around it, and from its own edge.
    /// Each page is painted into a bitmap of one pixel a point and compared at single pixels, whose colors were measured in Chromium.
    /// </summary>
    public class SvgReferencesInAPageTests
    {
        // HTML has one tree, so url(#id) and href="#id" find an element of any inline graphic: the usual sheet of icons is one hidden graphic that the others use.
        [Theory]
        [InlineData("<svg width=\"0\" height=\"0\" style=\"position:absolute\"><symbol id=\"i\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\" fill=\"#f00\"/></symbol></svg><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><use href=\"#i\" width=\"50\" height=\"50\"/></svg>",
            "25,25=#f00 75,75=-")]
        [InlineData("<svg width=\"0\" height=\"0\" style=\"position:absolute\"><path id=\"i\" d=\"M0 0H50V50H0z\"/></svg><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><use xlink:href=\"#i\" x=\"50\" fill=\"#00f\"/></svg>",
            "25,25=- 75,25=#00f")]
        [InlineData("<svg width=\"0\" height=\"0\" style=\"position:absolute\"><linearGradient id=\"i\"><stop stop-color=\"#f00\"/></linearGradient></svg><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"50\" height=\"50\" fill=\"url(#i)\"/></svg>",
            "25,25=#f00")]
        [InlineData("<svg width=\"100pt\" height=\"50pt\" viewBox=\"0 0 100 50\" style=\"display:block\"><use href=\"#i\"/></svg><svg width=\"100pt\" height=\"50pt\" viewBox=\"0 0 100 50\" style=\"display:block\"><rect id=\"i\" width=\"50\" height=\"50\" fill=\"#f00\"/></svg>",
            "25,25=#f00 25,75=#f00 75,25=-")]
        [InlineData("<svg width=\"0\" height=\"0\" style=\"position:absolute\"><symbol id=\"i\"><rect width=\"50\" height=\"50\"/></symbol></svg><svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><g fill=\"#f00\"><use href=\"#i\"/></g><use href=\"#i\" x=\"50\" fill=\"#00f\"/></svg>",
            "25,25=#f00 75,25=#00f")]
        public Task AGraphicUsesWhatAnotherGraphicOfThePageDefines(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // CSS Color 4 §9.2: currentColor is the value of the color property there, which each element of a graphic can state and its children inherit.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><g color=\"#f00\"><rect width=\"50\" height=\"50\" fill=\"currentColor\"/><rect x=\"50\" width=\"50\" height=\"50\" fill=\"currentColor\" style=\"color:#00f\"/></g></svg>",
            "25,25=#f00 75,25=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><defs><rect id=\"r\" width=\"50\" height=\"50\" fill=\"currentColor\"/></defs><use href=\"#r\" color=\"#f00\"/><use href=\"#r\" x=\"50\" color=\"#00f\"/></svg>",
            "25,25=#f00 75,25=#00f")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><g fill=\"currentColor\" color=\"#f00\"><rect width=\"50\" height=\"50\"/><rect x=\"50\" width=\"50\" height=\"50\" color=\"#00f\"/></g></svg>",
            "25,25=#f00 75,25=#00f")]
        public Task CurrentColorIsTheColorOfTheElementItself(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // Selectors 4 §14: the structural selectors hold for the direct children of the svg element as for any others.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><style>rect{fill:#f00}rect:nth-child(3){fill:#00f}rect+circle{fill:#0f0}circle~path{fill:#ff0}</style><rect width=\"50\" height=\"50\"/><rect x=\"50\" width=\"50\" height=\"50\"/><circle cx=\"25\" cy=\"75\" r=\"20\"/><path d=\"M50 50H100V100H50z\"/></svg>",
            "25,25=#f00 75,25=#00f 25,75=#0f0 75,75=#ff0")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><rect width=\"50\" height=\"50\"/><rect x=\"50\" width=\"50\" height=\"50\"/><style>rect:first-child{fill:#f00}rect:last-of-type{fill:#00f}</style></svg>",
            "25,25=#f00 75,25=#00f")]
        public Task TheChildrenOfTheGraphicAreCountedAsSiblings(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §8.10: the edge of a viewport cuts its content unless overflow is visible, for the svg element, a symbol, a marker and a nested svg.
        [Theory]
        [InlineData("<svg width=\"50pt\" height=\"50pt\" viewBox=\"0 0 50 50\" style=\"display:block;overflow:visible\"><rect width=\"80\" height=\"40\" fill=\"#f00\"/></svg>",
            "25,20=#f00 70,20=#f00")]
        [InlineData("<svg width=\"50pt\" height=\"50pt\" viewBox=\"0 0 50 50\" style=\"display:block\"><rect width=\"80\" height=\"40\" fill=\"#f00\"/></svg>",
            "25,20=#f00 70,20=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><symbol id=\"s\" viewBox=\"0 0 10 10\" overflow=\"visible\"><rect width=\"20\" height=\"5\" fill=\"#f00\"/></symbol><symbol id=\"t\" viewBox=\"0 0 10 10\"><rect width=\"20\" height=\"5\" fill=\"#f00\"/></symbol><use href=\"#s\" width=\"40\" height=\"40\"/><use href=\"#t\" y=\"50\" width=\"40\" height=\"40\"/></svg>",
            "20,10=#f00 60,10=#f00 20,60=#f00 60,60=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><marker id=\"m\" markerUnits=\"userSpaceOnUse\" markerWidth=\"10\" markerHeight=\"10\" style=\"overflow:visible\"><rect width=\"30\" height=\"30\" fill=\"#f00\"/></marker><marker id=\"n\" markerUnits=\"userSpaceOnUse\" markerWidth=\"10\" markerHeight=\"10\"><rect width=\"30\" height=\"30\" fill=\"#f00\"/></marker><path d=\"M10 10H20\" marker-start=\"url(#m)\"/><path d=\"M60 10H70\" marker-start=\"url(#n)\"/></svg>",
            "15,15=#f00 35,35=#f00 65,15=#f00 85,35=-")]
        public Task WhatReachesOverTheEdgeIsShownWhereOverflowIsVisible(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);

        // SVG 2 §10.4: a radius that is not stated is auto, which is the other radius.
        [Theory]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><ellipse cx=\"50\" cy=\"50\" rx=\"30\" fill=\"#f00\"/></svg>",
            "50,50=#f00 50,25=#f00 75,50=#f00 50,15=-")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><ellipse cx=\"50\" cy=\"50\" ry=\"30\" style=\"rx:auto\" fill=\"#f00\"/></svg>",
            "75,50=#f00 50,25=#f00")]
        [InlineData("<svg width=\"100pt\" height=\"100pt\" viewBox=\"0 0 100 100\" style=\"display:block\"><ellipse cx=\"50\" cy=\"50\" ry=\"30\" rx=\"0\" fill=\"#f00\"/></svg>",
            "50,50=-")]
        public Task AnEllipseWithOneRadiusIsACircle(string body, string pixels) => PixelsOfAPage.AssertAsync(body, pixels);
    }
}

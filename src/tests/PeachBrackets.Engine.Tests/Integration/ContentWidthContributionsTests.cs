using System.Threading.Tasks;
using static PeachBrackets.Engine.Tests.TestSupport.LayoutHarness;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// What the children of a box that is as wide as its content add to that width (css-sizing-3 section 5): the edges of inline boxes, each on the line where the box begins or ends;
    /// margins that are <c>auto</c> or a percentage, which count as nothing (section 5.2.1); and pictures with a percentage <c>max-width</c>, which may become
    /// as narrow as the table cell, flex item or grid item needs (section 5.2.2). The widths are Chromium's, in pixels.
    /// </summary>
    public class ContentWidthContributionsTests
    {
        private const string Word = "<span style='display:inline-block;width:30px;height:5px'></span>";
        private const string Padded = "<b style='padding:0 6px'>" + Word + "</b>";
        private const string Spaced = "<b style='margin:0 7px'>" + Word + "</b>";
        private const string Picture = "<img style='width:80px;max-width:100%;height:10px' src='data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7'>";

        [Theory]
        [InlineData("min-content", Padded + " " + Padded, 42)]
        [InlineData("min-content", Spaced + " " + Spaced, 44)]
        [InlineData("min-content", "<b style='padding:0 6px'>" + Word + "<br>" + Word + "</b>", 36)]
        [InlineData("min-content", "<b style='padding:0 6px 0 9px'>" + Word + " " + Word + "</b>", 39)]
        [InlineData("min-content", "<b style='padding:0 6px'><i style='margin:0 3px'>" + Word + "</i></b>", 48)]
        [InlineData("max-content", Padded + Padded, 84)]
        [InlineData("max-content", "<b style='padding:0 6px'>" + Word + "<br>" + Word + "</b>", 36)]
        [InlineData("max-content", "<div style='width:30px;margin:0 auto'></div>" + Word + Word, 60)]
        [InlineData("max-content", "<div style='width:30px;margin:0 10%'></div>", 30)]
        [InlineData("max-content", "<div style='margin-left:calc(10px + 5%)'>" + Word + "</div>", 40)]
        [InlineData("max-content", "<hr style='width:40px;border:0'>", 40)]
        [InlineData("max-content", Word + "<b style='margin:0 10%'>" + Word + "</b>", 60)]
        [InlineData("max-content", "<span style='display:inline-flex'>" + Word + "</span>" + Word, 60)]
        [InlineData("min-content", Picture, 0)]
        [InlineData("max-content", Picture, 80)]
        public async Task WhatStandsInABoxMakesItsWidth(string width, string content, double pixels)
        {
            var (root, _) = await LayoutAsync(Wrap($"<div style='width:600px'><div id='f' style='width:{width}'>{content}</div></div>"));

            var box = FindById(root, "f")!;
            Assert.Equal(pixels * 0.75, box.ActualRight - box.Location.X, 1);
        }

        [Theory]
        [InlineData("<div style='display:flex'><div id='f'>" + Picture + "</div><div style='flex:none;width:60px'></div></div>")]
        [InlineData("<div style='display:grid;grid-template-columns:auto 60px'><div id='f'>" + Picture + "</div></div>")]
        [InlineData("<table style='border-spacing:0;width:100px'><tr><td id='f' style='padding:0'>" + Picture + "</td><td style='padding:0'><div style='width:60px'></div></td></tr></table>")]
        public async Task APictureNoWiderThanItsContainerBecomesAsNarrowAsTheRestAllows(string content)
        {
            var (root, _) = await LayoutAsync(Wrap($"<div style='width:100px'>{content}</div>"));

            var box = FindById(root, "f")!;
            Assert.Equal(40 * 0.75, box.ActualRight - box.Location.X, 1);
        }
    }
}

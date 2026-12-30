using PeachBrackets.Css;
using PeachBrackets.Svg;
using PeachDrawing.Core;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Svg
{
    /// <summary>
    /// The text of an inline <c>&lt;svg&gt;</c> inherits what text beside it does (CSS Cascade 4, section 7.2): its font, spacing, letter case and direction. A figure in a book set in a
    /// serif had its labels in the engine's default sans-serif. What is and is not handed down was compared with headless Chromium.
    /// </summary>
    public class SvgInheritedTextStyleTests
    {
        private static async Task<SvgTextElement> TextAsync(string css, string attributes = "", string text = "Ab cd") =>
            Texts((await SvgCssAnimationTests.BuildAsync(css, $"<text class=\"t\" x=\"5\" y=\"60\" {attributes}>{text}</text>", null)).Children).First();

        private static IEnumerable<SvgTextElement> Texts(IEnumerable<SvgElement> elements) =>
            elements.SelectMany(e => e is SvgTextElement text ? [text] : e is SvgGroupElement group ? Texts(group.Children) : []);

        [Fact]
        public async Task TheFamilyWeightAndStyle_AreThoseOfTheHtmlParent()
        {
            // The same font stated on the text itself.
            var stated = await FaceAsync("", "font-family=\"serif\" font-weight=\"bold\" font-style=\"italic\"");

            Assert.Equal(stated, await FaceAsync("body { font: italic bold 12px serif }"));
            Assert.NotEqual(stated, await FaceAsync("body { font: 12px serif }"));
            Assert.NotEqual(stated, await FaceAsync("body { font: italic bold 12px monospace }"));
        }

        [Theory]
        [InlineData("", "font-weight=\"normal\" font-style=\"normal\"")]
        [InlineData("svg { font-weight: 400; font-style: normal }", "")]
        [InlineData("", "style=\"font: normal 14px serif\"")]
        [InlineData("", "font=\"14px serif\"")]
        [InlineData(".t { font: 14px serif }", "")]
        public async Task WhatTheSvgSaysItself_Wins(string css, string attributes) =>
            Assert.Equal(await FaceAsync("", "font-family=\"serif\""), await FaceAsync("body { font: italic bold 12px serif } " + css, attributes));

        private static async Task<(string, string)> FaceAsync(string css, string attributes = "") =>
            (await TextAsync(css, attributes)).Font is { } font ? (font.FaceKey, font.SyntheticStyle.ToString()) : default;

        [Fact]
        public async Task SpacingAndLetterCase_AreInherited()
        {
            var spaced = await TextAsync("body { font-size: 20px; letter-spacing: .1em; word-spacing: 6px; text-transform: uppercase }", "font-size=\"40\"");

            // The em is of the element that says it, not of the text that inherits it.
            Assert.Equal(2, spaced.LetterSpacing, 2);
            Assert.Equal(6, spaced.WordSpacing, 2);
            Assert.Equal("AB CD", spaced.Text);
        }

        [Fact]
        public async Task TheDirectionAndTheWritingMode_AreInherited()
        {
            Assert.Equal("rtl", (await TextAsync("body { direction: rtl }")).Direction);
            Assert.Equal(WritingMode.VerticalRl, (await TextAsync("body { writing-mode: vertical-rl }")).WritingMode);
        }

        [Fact]
        public async Task WhiteSpaceAndTheShadow_AreNot()
        {
            var text = await TextAsync("body { white-space: pre; text-shadow: 1px 1px red; -webkit-text-stroke: 1px red }", text: "a   b");

            Assert.Equal("a b", text.Text);
            Assert.Empty(text.TextShadows);
        }
    }
}

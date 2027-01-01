using PeachBrackets.Engine.Tests.TestSupport;
using PeachPDF.Tests.TestSupport;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The underline of an element lies over the backgrounds of everything it underlines and under the text, and a <c>line-through</c> over the text (css-text-decor-4 section 2.8). The order
    /// is the one Chromium draws in. Protects <c>&lt;u&gt;a &lt;mark&gt;b&lt;/mark&gt; c&lt;/u&gt;</c>, whose line was hidden under the highlighted word.
    /// </summary>
    public class DecorationOverBackgroundsTests
    {
        private static async Task<List<object>> Paint(string body)
        {
            var (_, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap(body), pageWidth: 400, pageHeight: 600, margin: 30);
            var canvas = new TestRecordingGraphics();
            FragmentPaintHarness.PaintPage(container, canvas);
            return [.. canvas.Log];
        }

        private static int LastLine(List<object> log) => log.FindLastIndex(call => call is TestRecordingGraphics.DrawLineCall);
        private static int Text(List<object> log, string text) => log.FindIndex(call => call is TestRecordingGraphics.DrawStringCall { Text: var drawn } && drawn == text);
        private static int LastFill(List<object> log) => log.FindLastIndex(call => call is TestRecordingGraphics.DrawRectCall);

        [Theory]
        [InlineData("<u>aa <span style='background:#ff0'>bb</span> cc</u>")]
        [InlineData("<u>aa <b><span style='background:#ff0'>bb</span></b> cc</u>")]
        [InlineData("<div style='text-decoration:underline'><div style='background:#ff0'>bb</div></div>")]
        [InlineData("<div style='text-decoration:overline'>aa <span style='background:#ff0'>bb</span></div>")]
        public async Task ALineBelowTheTextIsDrawnOverTheBackground(string body)
        {
            var log = await Paint(body);

            Assert.InRange(LastLine(log), LastFill(log) + 1, Text(log, "bb") - 1);
        }

        [Fact]
        public async Task OnlyThePartUnderTheBackgroundIsDrawnAgain()
        {
            var log = await Paint("<u>aa <span style='background:#ff0'>bb</span> cc</u>");
            var fill = (TestRecordingGraphics.DrawRectCall)log[LastFill(log)];
            var clip = (TestRecordingGraphics.PushClipCall)log[log.FindLastIndex(LastLine(log), call => call is TestRecordingGraphics.PushClipCall)];

            Assert.Equal(fill.X, clip.Rect.X, 1);
            Assert.Equal(fill.Width, clip.Rect.Width, 1);
        }

        [Theory]
        [InlineData("<s>aa <span style='background:#ff0'>bb</span></s>")]
        [InlineData("<div style='text-decoration:line-through'><div style='background:#ff0'>bb</div></div>")]
        public async Task ALineThroughIsDrawnOverTheText(string body)
        {
            var log = await Paint(body);

            Assert.True(LastLine(log) > Text(log, "bb"));
        }

        // An atomic inline box and a float are not underlined by what is around them (css-text-decor-3 section 2.4).
        [Theory]
        [InlineData("display:inline-block")]
        [InlineData("float:left")]
        public async Task WhatTheLineDoesNotReachKeepsItsBackgroundClearOfIt(string style)
        {
            var log = await Paint($"<div style='text-decoration:underline'>aa <span style='{style};background:#ff0'>bb</span></div>");

            Assert.True(LastLine(log) < LastFill(log) || log.OfType<TestRecordingGraphics.DrawLineCall>().Count() == 1);
        }
    }
}

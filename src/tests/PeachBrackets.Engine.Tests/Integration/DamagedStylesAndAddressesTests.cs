using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PeachBrackets.Html.Dom;
using PeachPDF.Tests.TestSupport;
using PeachBrackets.Engine.Tests.TestSupport;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// Documents with one damaged or senseless value, which used to stop the print of the whole document or keep it busy without end. Found by printing documents with random damage. A value
    /// that cannot be read is dropped (CSS Syntax 3 section 2.2) and what cannot be loaded is missing; everything else is printed.
    /// </summary>
    public class DamagedStylesAndAddressesTests
    {
        private static async Task IsPrinted(string html)
        {
            var (visible, _) = await PaintedWords.LayOutAndCollectVisibleAsync(html.Replace("<!DOCTYPE html><html>", "<!DOCTYPE html><html><style>@page{size:300pt 400pt;margin:20pt}</style>"));
            Assert.Equal(["w1_1", "w1_2"], visible);
        }

        private static async Task<string> StyleOf(string css, Func<CssBox, string> read, string body = "<p id='a'>text</p>")
        {
            var (root, _) = await LayoutHarness.LayoutAsync($"<!DOCTYPE html><html><head><style>{css}</style></head><body>{body}</body></html>", pageWidth: 300, pageHeight: 400);
            return read(LayoutHarness.FindById(root, "a")!);
        }

        // A media type without a subtype threw from the reader of the address.
        [Theory]
        [InlineData("<img src='data:image/;base64,AAAA'>")]
        [InlineData("<img src='data:/;base64,AAAA'>")]
        [InlineData("<p style='background:url(\"data:image;;base64,AAAA\")'>x</p>")]
        [InlineData("<ul style='list-style-image:url(\"data:image/ png;base64,AAAA\")'><li>x</li></ul>")]
        [InlineData("<svg width='20' height='20'><image width='9' height='9' href='data:image/;base64,AAAA'/></svg>")]
        [InlineData("<link rel='stylesheet' href='data:text/;base64,AAAA'>")]
        public Task ADataAddressWithADamagedMediaType_IsNothing(string damaged) =>
            IsPrinted($"<!DOCTYPE html><html><body><p>w1_1</p>{damaged}<p>w1_2</p></body></html>");

        // The largest border below a row was asked of a row without cells.
        [Fact]
        public Task ARowWithoutCellsAtTheFootOfAPage_IsPassedOver()
        {
            var rows = string.Concat(Enumerable.Range(1, 40).Select(i => $"<tr><td>{(i == 1 ? "w1_1" : i == 40 ? "w1_2" : "x")}</td></tr><tr></tr>"));
            return IsPrinted($"<!DOCTYPE html><html><head><style>@page{{size:200pt 150pt;margin:10pt}}table{{border-collapse:collapse}}td{{border:1pt solid}}</style></head><body><table>{rows}</table></body></html>");
        }

        // An attr() of a missing attribute leaves these properties with no value at all, and the reader went on past the end of it.
        [Theory]
        [InlineData("place-self")]
        [InlineData("place-items")]
        [InlineData("align-self")]
        [InlineData("justify-content")]
        public Task AnAlignmentWithNoValue_IsDropped(string property) =>
            IsPrinted($"<!DOCTYPE html><html><body><div style='display:grid;{property}:attr(missing)'><p style='{property}:attr(missing)'>w1_1</p></div><p>w1_2</p></body></html>");

        // A brace that is missing makes a declaration go on over the rules and the text after it. Each of these took 20 seconds and more.
        [Theory]
        [InlineData("font: 10pt/20pt ")]
        [InlineData("font: ")]
        [InlineData("background: ")]
        [InlineData("border: ")]
        [InlineData("counter-reset: ")]
        [InlineData("animation: ")]
        public async Task ADeclarationThatSwallowsAStylesheet_IsReadAtOnce(string start)
        {
            var swallowed = string.Concat(Enumerable.Range(1, 250).Select(i => $"w{i}, \"x\" {i}px / "));
            var clock = Stopwatch.StartNew();
            var color = await StyleOf($"#a{{color:red;{start}{swallowed};background-color:lime}}", box => box.BackgroundColor.ToString()!);

            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());
            Assert.Contains("0, 255, 0", color);
        }

        // The bound on what is looked through does not reach a list that may be long.
        [Fact]
        public async Task ALongListOfFontFamilies_IsStillRead()
        {
            var families = string.Join(", ", Enumerable.Range(1, 60).Select(i => $"\"Family {i}\""));
            Assert.Equal("monospace", await StyleOf($"#a{{font: italic bold 12pt/14pt {families}, monospace}}", box => box.FontFamily));
        }

        // Thirty variables that each hold the next one twice: the value would have a billion words and ended in OutOfMemoryException (CSS Custom Properties 1 section 3.3).
        [Fact]
        public Task VariablesThatGrowWithoutEnd_AreInvalid()
        {
            var variables = string.Concat(Enumerable.Range(0, 30).Select(i => $"--a{i}:var(--a{i + 1}) var(--a{i + 1});"));
            return IsPrinted($"<!DOCTYPE html><html><head><style>:root{{{variables}--a30:x}}p{{font-family:var(--a0)}}</style></head><body><p>w1_1</p><p>w1_2</p></body></html>");
        }

        // Every level multiplied the search by the elements below it. :has() is not valid inside :has() (Selectors 4 section 4.5), also not inside an :is() in it.
        [Theory]
        [InlineData("p:has(b:has(i))", false)]
        [InlineData("p:has(:is(b:has(i)))", false)]
        [InlineData("p:has(b)", true)]
        [InlineData("p:is(:has(b)):has(i)", true)]
        public async Task HasInsideHas_IsNotASelector(string selector, bool applies) =>
            Assert.Equal(applies, (await StyleOf($"{selector}{{color:lime}}", box => box.Color.ToString()!, "<p id='a'><b><i>text</i></b></p>")).Contains("0, 255, 0"));

        // One rule in another a thousand times, as in a stylesheet without closing braces, took six seconds; a rule nested as deep as books nest them applies.
        [Fact]
        public async Task RulesNestedWithoutEnd_AreReadAtOnce()
        {
            var clock = Stopwatch.StartNew();
            var color = await StyleOf($"body{{&{{&{{#a{{color:lime}}}}}}}}{string.Concat(Enumerable.Repeat("p{", 3000))}color:red", box => box.Color.ToString()!);

            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), clock.Elapsed.ToString());
            Assert.Contains("0, 255, 0", color);
        }

        // An item in line 1000000 of both directions asked for a table of a million times a million places (css-grid-2 section 7.6, "Clamping Overly Large Grids").
        [Fact]
        public Task AnItemFarOutsideTheGrid_StandsInItsLastTrack() =>
            IsPrinted("<!DOCTYPE html><html><body><div style='display:grid'><p style='grid-column:1000000;grid-row:1000000'>w1_1</p></div><p>w1_2</p></body></html>");

        // A length no page can hold: browsers cut every length at 2^25 pixels. These did not end.
        [Theory]
        [InlineData("margin-bottom:-1e38pt")]
        [InlineData("position:relative;top:-1e38pt")]
        [InlineData("height:0;padding-left:1e38pt;margin-left:-1e38pt")]
        public async Task ALengthBeyondEveryPage_IsCut(string style)
        {
            var (root, container) = await LayoutHarness.LayoutAsync(LayoutHarness.Wrap($"<div id='a' style='{style}'>text</div>"), pageWidth: 300, pageHeight: 400);

            Assert.True(double.IsFinite(LayoutHarness.FindById(root, "a")!.ActualBottom));
            Assert.NotNull(container.FragmentTree);
        }

        // Reaching further than an integer can count, the window of the filter began outside the row it reads.
        [Fact]
        public Task AFilterWithAnEndlessReach_IsDrawn() =>
            IsPrinted("<!DOCTYPE html><html><body><p>w1_1</p><svg width='20' height='20'><filter id='f'><feMorphology operator='dilate' radius='1e9'/></filter><rect width='9' height='9' filter='url(#f)'/></svg><p>w1_2</p></body></html>");

        // A length so small that it cannot be read was asked for its value in points.
        [Fact]
        public Task AnIndentTooSmallToRead_IsDropped() =>
            IsPrinted("<!DOCTYPE html><html><body style='text-indent:1e-40em'><p>w1_1</p><p>w1_2</p></body></html>");

        // Valid HTML: a table may have columns and no row (HTML Standard, section 4.9.1). Its collapsed lines were asked for the place of the first one.
        [Fact]
        public Task ATableWithColumnsAndNoRow_HasNoLines() =>
            IsPrinted("<!DOCTYPE html><html><body><p>w1_1</p><table style='border:1px solid;border-collapse:collapse'><colgroup><col></colgroup></table><p>w1_2</p></body></html>");

        // A part of a PNG that says it is four gigabytes long was read past the end of the file.
        [Fact]
        public Task APictureWithADamagedLength_IsMissing()
        {
            var whole = RasterPngFixture.MakeRgbaPngBytes(4, 4, static (_, _) => (1, 2, 3, 255));
            byte[] damaged = [.. whole[..33], 0xff, 0xff, 0xff, 0xf0, .. "tEXt"u8, .. whole[33..]];

            return IsPrinted($"<!DOCTYPE html><html><body><p>w1_1</p><img src='data:image/png;base64,{Convert.ToBase64String(damaged)}'><p>w1_2</p></body></html>");
        }
    }
}

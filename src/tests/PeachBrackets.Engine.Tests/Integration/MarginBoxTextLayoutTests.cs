using PeachBrackets.Css;
using PeachBrackets.Engine.Tests.TestSupport;
using PeachBrackets.Html.Dom;
using PeachDrawing.Core;
using PeachDrawing.PDF;
using PeachPDF;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PeachBrackets.Engine.Tests.Integration
{
    /// <summary>
    /// The text of the page margin boxes (css-page-3 sections 4.1, 5 and 6; part of BookProof issue 450): running heads and page numbers that a book states in its own CSS. A margin box is a
    /// block whose lines break at its width, boxes without a stated width share their side of the page by what they hold, and what the root element and the <c>@page</c> rule say of text is
    /// inherited. Every box took a third of its side before, its text was one line that ran over the box beside it, and most properties of text did nothing.
    /// </summary>
    public class MarginBoxTextLayoutTests
    {
        /// <summary>What the sample shows, the declarations of its <c>@page</c> rule and of the document, and where Chromium prints the words: "baseline: left edges" of each line, in points.</summary>
        public static TheoryData<string, string, string, string> Samples =>
            new()
            {
                { "A long box beside a short one breaks its lines", "font:9pt Liberation Sans;@top-left{content:\"The history of the decline and fall of the Roman Empire\";border-bottom:1pt solid} @top-right{content:\"12\";border-bottom:1pt solid}", "", "17.2: 39.7 57.8 86.8 96.8 111.8 142.8 160.3 174.3 184.3 199.3; 22.5: 250.2; 27.7: 39.7" },
                { "A short box beside a long one keeps its line", "font:9pt Liberation Sans;@top-left{content:\"12\";border-bottom:1pt solid} @top-right{content:\"The history of the decline and fall of the Roman Empire\";border-bottom:1pt solid}", "", "17.2: 71.6 89.6 118.7 128.7 143.7 174.7 192.2 206.2 216.2 231.2; 22.5: 39.7; 27.7: 231.7" },
                { "Two long boxes share the row by what they need", "font:9pt Liberation Sans;@top-left{content:\"The history of the decline and fall of the Roman Empire\";border-bottom:1pt solid} @top-right{content:\"Chapter twelve: of the reign of Severus\";border-bottom:1pt solid}", "", "17.2: 39.7 57.8 86.8 96.8 111.8 142.8 172.7 207.2 237.7 247.7; 27.7: 39.7 53.8 63.8 78.8 110.3 194.7 217.2 227.2" },
                { "A long box in the middle leaves the same room on both sides", "font:9pt Liberation Sans;@top-left{content:\"a\";border-bottom:1pt solid} @top-center{content:\"The history of the decline and fall of the Roman Empire\";border-bottom:1pt solid} @top-right{content:\"ccc\";border-bottom:1pt solid}", "", "17.2: 55.7 73.7 102.7 112.7 127.7 158.7 176.3 190.3 200.3 215.3; 22.5: 39.7 246.7; 27.7: 135.7" },
                { "A box in the middle stays there beside a long one", "font:9pt Liberation Sans;@top-left{content:\"The history of the decline and fall of the Roman Empire\";border-bottom:1pt solid} @top-center{content:\"mid\";border-bottom:1pt solid} @top-right{content:\"ccc\";border-bottom:1pt solid}", "", "12.0: 39.7 57.8 86.8 96.8 111.8; 22.5: 39.7 57.3 71.3 81.3 96.3 142.7 246.7; 33.0: 39.7" },
                { "Two boxes at the left and in the middle", "font:9pt Liberation Sans;@top-left{content:\"left\";border-bottom:1pt solid} @top-center{content:\"mid\";border-bottom:1pt solid}", "", "22.5: 39.7 142.7" },
                { "A stated width in the middle", "font:9pt Liberation Sans;@top-center{content:\"a\";width:50pt;border-bottom:1pt solid} @top-right{content:\"b\";border-bottom:1pt solid}", "", "22.5: 147.5 255.2" },
                { "Widths in percent of the row", "font:9pt Liberation Sans;@top-left{content:\"a\";width:30%;border-bottom:1pt solid} @top-center{content:\"m\";width:40%;border-bottom:1pt solid} @top-right{content:\"b\";width:30%;border-bottom:1pt solid}", "", "22.5: 39.7 146.2 255.2" },
                { "A line break where white space is kept", "font:9pt Liberation Sans;@top-center{content:\"one\\A two\";white-space:pre;border-bottom:1pt solid}", "", "17.2: 142.5; 27.7: 143.0" },
                { "A line break as a space", "font:9pt Liberation Sans;@top-center{content:\"one\\A two\";border-bottom:1pt solid}", "", "22.5: 134.2 151.8" },
                { "Boxes at the sides break their lines too", "font:9pt Liberation Sans;@left-middle{content:\"side text here\";border-bottom:1pt solid} @right-top{content:\"r\";border-bottom:1pt solid}", "", "48.0: 278.6; 97.5: 3.1 22.1; 108.0: 10.9" },
                { "Boxes at the side stand at its top, middle and bottom", "font:9pt Liberation Sans;@left-top{content:\"a\";border-bottom:1pt solid} @left-middle{content:\"b\";border-bottom:1pt solid} @left-bottom{content:\"c\";border-bottom:1pt solid}", "", "48.0: 17.4; 102.7: 17.4; 157.5: 17.6" },
                { "A corner has its text toward the page", "font:9pt Liberation Sans;@top-left-corner{content:\"cc\";border-bottom:1pt solid} @top-right-corner{content:\"dd\";border-bottom:1pt solid} @bottom-left-corner{content:\"long corner\";border-bottom:1pt solid}", "", "22.5: 30.7 260.2; 177.7: 22.7; 188.2: 14.2" },
                { "Padding", "font:9pt Liberation Sans;@top-left{content:\"abc\";padding:0 0 5pt 10pt;margin:3pt;border-bottom:1pt solid} @top-right{content:\"d\";padding:4pt;border-bottom:1pt solid}", "", "20.2: 52.7; 22.5: 251.2" },
                { "content: none is no box", "font:9pt Liberation Sans;@top-left{content:none;border-bottom:1pt solid} @top-center{content:\"m\";border-bottom:1pt solid}", "", "22.5: 146.2" },
                { "An empty string is a box", "font:9pt Liberation Sans;@top-left{content:\"\";border-bottom:1pt solid} @top-center{content:\"m\";border-bottom:1pt solid}", "", "22.5: 146.2" },
                { "A box alone in its row has all of it", "font:9pt Liberation Sans;@top-center{content:\"The history of the decline and fall of the Roman Empire\" \" \" \"Chapter twelve: of the reign of Severus\" \" and more of it\";border-bottom:1pt solid}", "", "17.2: 40.2 58.2 87.2 97.2 112.2 143.2 160.8 174.8 184.8 199.8 231.3; 27.7: 43.4 78.0 108.5 118.5 133.5 156.0 166.0 201.5 219.0 242.0 252.1" },
                { "line-height", "@top-left{content:\"Title\\A here\";white-space:pre-line;font:10pt/20pt Liberation Sans}", "", "12.7: 39.7; 33.0: 39.7" },
                { "text-align: justify", "@top-left{content:\"The history of the decline and fall of the Roman Empire, volume one of six\";font:10pt Liberation Sans;text-align:justify;text-indent:20pt}", "", "18.0: 59.7 83.0 118.5 132.8 152.8 190.5 213.2 232.0 246.3; 29.2: 39.7 74.8 112.0 147.0 166.4 177.5" },
                { "min-width of a box sized by its content", "@top-left{content:\"T\";font:10pt Liberation Sans;min-width:100pt} @top-right{content:\"r\";font:10pt Liberation Sans}", "", "23.2: 39.7 256.9" },
                { "max-width of a box sized by its content", "@top-left{content:\"T\";font:10pt Liberation Sans;max-width:50pt} @top-right{content:\"r\";font:10pt Liberation Sans}", "", "23.2: 39.7 256.9" },
                { "A box in the middle beside a stated width", "@top-left{content:\"T\";font:10pt Liberation Sans;width:30pt} @top-center{content:\"mm\";font:10pt Liberation Sans} @top-right{content:\"rrrrrrr\";font:10pt Liberation Sans}", "", "23.2: 39.7 141.7 236.9" },
                { "Three boxes at a side share its height by their lines", "@left-top{content:\"The history of the decline\";font:8pt Liberation Sans} @left-bottom{content:\"b\";font:8pt Liberation Sans} @right-middle{content:\"m\";font:8pt Liberation Sans} @right-bottom{content:\"The history of\";font:8pt Liberation Sans}", "", "47.2: 0.1 16.1; 56.2: 9.9 18.8; 65.2: 7.2; 103.5: 276.8; 150.0: 260.4 276.3; 159.0: 17.6 276.8" },
                { "Text from the right to the left", "@top-left{content:\"אבג abc ד\";font:10pt Liberation Sans;direction:rtl} @top-right{content:\"abc\";font:10pt Liberation Sans;direction:rtl}", "", "23.2: 39.7 48.1 67.0 244.1" },
                { "Lines that have no room begin at the top", "@top-center{content:\"The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans}", "", "9.0: 45.3 65.3 97.5 108.6 125.3 159.7 179.2 194.7 205.8 222.5; 20.2: 45.6 79.9 99.9 132.1 143.2 159.9 194.3 213.8 229.4 240.5; 31.5: 42.0 77.0 111.3 131.3 163.5 174.6 191.3 225.7 245.2" },
                { "Lines that have no room begin at the top, whatever vertical-align says", "@top-center{content:\"The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans;vertical-align:bottom}", "", "9.0: 45.3 65.3 97.5 108.6 125.3 159.7 179.2 194.7 205.8 222.5; 20.2: 45.6 79.9 99.9 132.1 143.2 159.9 194.3 213.8 229.4 240.5; 31.5: 42.0 77.0 111.3 131.3 163.5 174.6 191.3 225.7 245.2" },
                { "Lines that have no room in the bottom margin", "@bottom-center{content:\"The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans}", "", "169.5: 45.3 65.3 97.5 108.6 125.3 159.7 179.2 194.7 205.8 222.5; 180.7: 45.6 79.9 99.9 132.1 143.2 159.9 194.3 213.8 229.4 240.5; 192.0: 42.0 77.0 111.3 131.3 163.5 174.6 191.3 225.7 245.2" },
                { "Lines that have no room in a corner", "@bottom-right-corner{content:\"The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans}", "", "169.5: 260.2; 180.7: 260.2; 192.0: 260.2 271.4" },
                { "Relative font sizes are of the page context", "font:bold 8pt Liberation Sans;@top-left{content:\"T \" counter(page)} @top-right{content:\"em\";font-size:2em}", "", "23.2: 39.7 46.9; 24.7: 237.1" },
                { "letter-spacing", "letter-spacing:2pt;color:red;font:9pt Liberation Sans;@top-left{content:\"Title here\"} @top-right{content:\"b c\";letter-spacing:0}", "", "23.2: 39.7 70.9 248.2 255.7" },
                { "margin: auto", "@top-left{content:\"abc\";font:10pt Liberation Sans;width:50pt;height:10pt;margin:auto} @top-right{content:\"def\";font:10pt Liberation Sans;width:50pt;height:10pt;margin:auto 10pt 5pt auto} @left-middle{content:\"s\";font:10pt Liberation Sans;width:20pt;margin:auto;height:30pt}", "", "24.0: 39.7; 33.7: 236.4; 103.5: 17.4" },
                { "Stated sizes across the margin stand at the page area", "@top-left{content:\"abc\";font:10pt Liberation Sans;height:10pt} @bottom-left{content:\"def\";font:10pt Liberation Sans;height:10pt} @left-middle{content:\"s\";font:10pt Liberation Sans;width:20pt} @right-middle{content:\"r\";font:10pt Liberation Sans;width:20pt} @top-left-corner{content:\"q\";font:10pt Liberation Sans;width:20pt;height:20pt} @bottom-right-corner{content:\"z\";font:10pt Liberation Sans;width:20pt;height:20pt}", "", "33.0: 34.2; 39.0: 39.7; 103.5: 27.2 268.6; 169.5: 39.7; 174.0: 260.2" },
                { "A stated width in the middle beside a long box", "@top-left{content:\"abc\";font:10pt Liberation Sans} @top-center{content:\"mid\";font:10pt Liberation Sans;width:60pt} @top-right{content:\"The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans}", "", "9.0: 183.0 203.0 235.2 246.3; 20.2: 182.4 216.9 236.3 251.9; 23.2: 39.7 141.9; 31.5: 211.3 228.0" },
                { "min-width and max-width", "@top-left{content:\"abc\";font:10pt Liberation Sans;min-width:90pt} @top-center{content:\"mid mid\";font:10pt Liberation Sans} @top-right{content:\"r\";font:10pt Liberation Sans;max-width:20pt}", "", "23.2: 39.7 132.5 151.4 256.9" },
                { "A long box at the side", "@left-top{content:\"The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans} @left-middle{content:\"m\";font:10pt Liberation Sans} @left-bottom{content:\"b\";font:10pt Liberation Sans}", "", "48.7: 11.3; 60.0: 5.1; 71.2: 7.4 18.5; 82.5: 4.0; 93.7: 3.8 23.2; 105.0: 7.4 18.5; 105.7: 15.7; 116.2: 3.8; 127.5: 4.0; 158.2: 17.1" },
                { "text-indent", "@top-left{content:\"The history of the decline and fall of the Roman Empire \";font:10pt Liberation Sans;text-indent:20pt;text-align:left;width:120pt}", "", "12.0: 59.7 79.7 112.0 123.1; 23.2: 39.7 74.2 93.7 109.2 120.3; 34.5: 39.7 74.8" },
                { "A word that is wider than its box", "@top-left{content:\"incomprehensibilities\";font:10pt Liberation Sans;width:60pt} @top-right{content:\"b\";font:10pt Liberation Sans}", "", "23.2: 39.7 254.7" },
                { "White space", "@top-left{content:\"a   b\\A c\";font:10pt Liberation Sans;white-space:pre} @top-center{content:\"a   b\\A c\";font:10pt Liberation Sans}", "", "18.0: 39.7 53.6; 23.2: 139.2 147.5 155.8; 29.2: 39.7" },
                { "What the root element says of text is inherited", "@top-left{content:\"Title here\"} @bottom-center{content:\"1 of 2\";font-weight:normal}", "html{font:bold 14pt Liberation Sans;letter-spacing:1pt;text-transform:uppercase}", "24.7: 39.7 88.5; 184.5: 125.6 139.3 165.6" },
                { "What the body says of text is not", "font:9pt Liberation Sans;@top-left{content:\"Title here\"} @bottom-center{content:\"1 of 2\"}", "body{font:bold 14pt Liberation Sans;letter-spacing:1pt;text-transform:uppercase}", "23.2: 39.7 58.9; 183.0: 138.7 146.2 156.3" },
            };

        [Theory]
        [MemberData(nameof(Samples))]
        public async Task Words_StandWhereABrowserPrintsThem(string sample, string page, string document, string expected)
        {
            var words = await WordsInTheMarginsAsync(page, document);
            var places = Expected(expected);

            Assert.True(places.Count == words.Count, $"{sample}: {places.Count} words expected, {words.Count} drawn");
            foreach (var place in places)
            {
                var nearest = words.MinBy(word => Math.Abs(place.X - word.X) + Math.Abs(place.Y - word.Y));
                Assert.True(Math.Abs(place.X - nearest.X) < Tolerance && Math.Abs(place.Y - nearest.Y) < Tolerance,
                    string.Create(CultureInfo.InvariantCulture, $"{sample}: no word is at {place.X:0.0}, {place.Y:0.0}; the nearest is at {nearest.X:0.0}, {nearest.Y:0.0}"));
                words.Remove(nearest);
            }
        }

        // A browser places a page box and its lines on whole pixels, 0.75pt.
        private const double Tolerance = 1.2;

        private static List<(double X, double Y)> Expected(string places) =>
            [.. places.Split("; ").SelectMany(static line =>
            {
                var parts = line.Split(": ");
                return parts[1].Split(' ').Select(x => (X: Number(x), Y: Number(parts[0])));
            })];

        private static async Task<List<(double X, double Y)>> WordsInTheMarginsAsync(string page, string document)
        {
            var html = $"<!doctype html><style>@page{{size:300pt 200pt;margin:40pt;{page}}}body{{margin:0;font:10pt/20pt Liberation Sans}}{document}</style><p>x";
            var words = await MarginBoxTextHarness.WordsInTheMarginsAsync(html, new MarginBoxPage(new Size(300, 200), 40, 40, 40, 40, 1, 1, 0), BundledFonts.PinSansSerifAsync);

            // What stands outside of the sheet is not printed, and the places given are those outside of the page area.
            return [.. words.Where(static word => word is { X: > 0, Y: > 0 and < 200 } and not { X: > 39 and < 259, Y: > 40 and < 160 }).Select(static word => (word.X, word.Y))];
        }

        private static double Number(string value) => double.Parse(value, CultureInfo.InvariantCulture);

        [Theory]
        [InlineData("vertical-rl", "top", 90, 100)]
        [InlineData("vertical-rl", "middle", 75, 85)]
        [InlineData("vertical-rl", "bottom", 60, 70)]
        [InlineData("vertical-lr", "top", 60, 70)]
        [InlineData("vertical-lr", "bottom", 90, 100)]
        public async Task VerticalText_IsAlignedAcrossItsLines(string writingMode, string verticalAlign, double left, double right)
        {
            // A chapter's title along the edge of the page. The lines of vertical text are beside each other, so vertical-align moves them from side to side: "top" is where the first line is
            // (css-page-3 section 6, css-writing-modes-4 section 7.5); Chromium does the same.
            var (box, words) = await PlaceAsync($"writing-mode:{writingMode};font:8pt/10pt Liberation Sans;text-align:center", "Chapter one", new Rect(60, 40, 40, 120), verticalAlign);

            Assert.All(words, word => Assert.InRange((word.Left + word.Right) / 2, left, right));
            Assert.Equal(100, (words.Min(word => word.Top) + words.Max(word => word.Bottom)) / 2, 1);
            Assert.Single(box.LineBoxes);
        }

        [Fact]
        public async Task VerticalText_BreaksItsLinesAtTheHeightOfTheBox()
        {
            var (box, words) = await PlaceAsync("writing-mode:vertical-rl;font:8pt/10pt Liberation Sans", "The history of the decline", new Rect(0, 0, 40, 50), "top");

            Assert.True(box.LineBoxes.Count > 1);
            Assert.All(words, word => Assert.InRange(word.Bottom, 0, 50));
        }

        [Fact]
        public async Task ABackgroundDoesNotCoverTheTextOfTheBoxBeforeIt()
        {
            // A box at the side with more lines than room goes on over the box below it, whose background hid them; Chromium paints the backgrounds first.
            var pdf = await PrintAsync("@page{size:300pt 200pt;margin:40pt;@left-top{content:\"The history of the decline and fall of the Roman Empire\"}@left-middle{content:\"m\";background:#abc}}", false);

            Assert.True(pdf.IndexOf(" Tj", StringComparison.Ordinal) > pdf.IndexOf("0.667 0.733 0.8 rg", StringComparison.Ordinal));
            Assert.Contains("0.667 0.733 0.8 rg", pdf);
        }

        [Fact]
        public async Task ATextIsAnArtifactOfATaggedDocument()
        {
            // ISO 14289-1 section 7.8: running heads and page numbers are no part of the document's structure. The text stood in the page as content without any mark.
            var pdf = await PrintAsync("@page{@top-center{content:\"Title\"}}", true);

            Assert.Matches(@"/Artifact BMC(?:(?!EMC)[\s\S])* Tj", pdf);
            Assert.DoesNotMatch(@"EMC(?:(?!BDC|BMC)[\s\S])* Tj", pdf);
        }

        private static async Task<string> PrintAsync(string style, bool isTagged)
        {
            var config = new PdfGenerateConfig { CompressContentStreams = false, EnableTaggedPdf = isTagged };
            using var output = new MemoryStream();
            (await new PdfGenerator().GeneratePdf($"<!doctype html><style>{style}</style><body>", config)).Save(output);
            return Encoding.Latin1.GetString(output.ToArray());
        }

        private static async Task<(CssBox Box, List<CssRect> Words)> PlaceAsync(string declarations, string text, Rect content, string verticalAlign)
        {
            var (_, container) = await PdfGeneratorLayoutHarness.LayoutAsync("<!doctype html><p>x", new PdfGenerateConfig(), BundledFonts.PinSansSerifAsync);
            var style = new StylesheetParser().Parse($"@page {{ @left-middle {{ {declarations} }} }}").Rules.OfType<PageRule>().Single().Margins.Single().Style;
            var box = MarginBoxContents.TextBox("left-middle", style, null, container, container.RenderContext!, text, []);

            using var graphics = PdfCanvas.CreateMeasuring((PdfRenderContext)container.RenderContext!, content.Size);
            await MarginBoxContents.Place(graphics, box, content, verticalAlign);
            return (box, [.. LayoutHarness.Descendants(box).SelectMany(static part => part.Words).Where(static word => !string.IsNullOrWhiteSpace(word.Text))]);
        }
    }
}

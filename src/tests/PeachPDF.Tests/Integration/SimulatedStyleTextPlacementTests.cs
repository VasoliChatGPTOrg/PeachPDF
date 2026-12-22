using PeachDrawing.PDF.Engine;
using PeachPDF.Tests.TestSupport;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace PeachPDF.Tests.Integration
{
    /// <summary>
    /// Where the glyphs of a family without an italic or a bold face land when the style is simulated: at the places layout
    /// gave them, kerned and marked like the glyphs of the face itself, and each run with its own slant and no other. Letter
    /// spacing is written the way the widening of a simulated bold is, so it is looked at here too.
    /// </summary>
    public class SimulatedStyleTextPlacementTests
    {
        /// <summary>The font size of the pages, in points.</summary>
        private const double Size = 12;

        [Fact]
        public async Task KernedWord_InASimulatedItalic_IsKernedLikeTheUprightWord()
        {
            var upright = GlyphPlaces(await RenderAsync("<p>AVATAR</p>"));
            var italic = GlyphPlaces(await RenderAsync("<p><em>AVATAR</em></p>"));

            Assert.All(upright, glyph => Assert.Equal(0, glyph.Skew));
            Assert.All(italic, glyph => Assert.Equal(0.342, glyph.Skew));
            AssertSamePlaces(upright, italic);
        }

        [Fact]
        public async Task KernedWord_AfterASimulatedItalic_IsKernedToo()
        {
            // The word that takes the slant off the text matrix, which it sets with a Tm of its own.
            var plain = GlyphPlaces(await RenderAsync("<p>b AVATAR</p>"));
            var afterItalic = GlyphPlaces(await RenderAsync("<p><em>b</em> AVATAR</p>"));

            Assert.Equal(new[] { 0.342, 0, 0, 0, 0, 0, 0 }, afterItalic.Select(glyph => glyph.Skew));
            AssertSamePlaces(plain, afterItalic);
        }

        [Fact]
        public async Task KernedWord_OnALaterLineOfASimulatedItalic_StartsWhereTheLineDoes()
        {
            // A Td is measured along the slanted matrix, so a move to the next line has a sideways part of its own.
            var upright = GlyphPlaces(await RenderAsync("<p>AVATAR<br>AVATAR</p>"));
            var italic = GlyphPlaces(await RenderAsync("<p><em>AVATAR<br>AVATAR</em></p>"));

            Assert.Equal(upright[0].X, upright[6].X, 2);
            AssertSamePlaces(upright, italic);
        }

        [Fact]
        public async Task KernedWord_InASimulatedBold_FillsTheWidthItWasLaidOutWith()
        {
            // Layout adds a fiftieth of an em for each letter of a simulated bold, which a Tc writes for a word shown whole.
            var regular = GlyphPlaces(await RenderAsync("<p>AVATAR x</p>"));
            var bold = GlyphPlaces(await RenderAsync("<p><b>AVATAR</b> x</p>"));

            Assert.Equal(regular.Count, bold.Count);
            for (var i = 0; i < 6; i++)
                Assert.Equal(regular[i].X + i * Size * 0.02, bold[i].X, 2);

            // The word after it starts where it did against the last letter of the word: the gap is the font's own space.
            Assert.Equal(regular[^1].X + 6 * Size * 0.02, bold[^1].X, 2);
        }

        [Fact]
        public async Task LetterWithAnAccentOfItsOwn_InASimulatedBold_IsWidenedAsOneCharacter()
        {
            // No font has a "q" with a caron, so the caron is a glyph of its own. A Tc would push it off its letter.
            const double Emphasis = Size * 0.02;
            var regular = GlyphPlaces(await RenderAsync("<p>aq&#x30C;b</p>"));
            var bold = GlyphPlaces(await RenderAsync("<p><b>aq&#x30C;b</b></p>"));

            Assert.Equal(new[] { 0, Emphasis, Emphasis, 2 * Emphasis }, bold.Zip(regular, (after, before) => Math.Round(after.X - before.X, 2)));
        }

        [Theory]
        [InlineData("<p style='letter-spacing:5pt'>aq&#x30C;b</p>", 0)]
        [InlineData("<p style='letter-spacing:5pt'><b>aq&#x30C;b</b></p>", 0.24)]
        [InlineData("<p style='letter-spacing:5pt'><em>aq&#x30C;b</em></p>", 0)]
        public async Task LetterSpacing_GoesAfterALetterAndItsAccent_NotBetweenThem(string spaced, double emphasis)
        {
            var plain = GlyphPlaces(await RenderAsync("<p>aq&#x30C;b</p>"));
            var places = GlyphPlaces(await RenderAsync(spaced));

            Assert.Equal(new[] { 0, 5 + emphasis, 5 + emphasis, 10 + 2 * emphasis }, places.Zip(plain, (after, before) => Math.Round(after.X - before.X, 2)));
            Assert.Equal(plain.Select(glyph => glyph.Y), places.Select(glyph => glyph.Y));
        }

        [Fact]
        public async Task ObliquesOfDifferentAngles_EachTakeTheirOwnSlant()
        {
            var places = GlyphPlaces(await RenderAsync(
                """<p><span style="font-style:oblique 10deg">a</span><span style="font-style:oblique 30deg">b</span>c</p>"""));

            Assert.Equal(new[] { Math.Round(Math.Sin(Math.PI / 18), 4), 0.5, 0 }, places.Select(glyph => glyph.Skew));
        }

        [Fact]
        public async Task StretchedMathOperator_AfterASimulatedItalic_StandsUpright()
        {
            // The parts of a stretched operator are placed one by one, not through the text run path.
            const string Formula = "<math><mrow><mo>{</mo><mspace height='30pt' depth='30pt'/></mrow></math>";
            var plain = GlyphPlaces(await RenderAsync($"<p>x{Formula}</p>", BundledFonts.Math));
            var afterItalic = GlyphPlaces(await RenderAsync($"<p><em>x</em>{Formula}</p>", BundledFonts.Math));

            Assert.True(plain.Count > 2, "the brace is assembled from several glyphs");
            Assert.All(afterItalic.Skip(1), glyph => Assert.Equal(0, glyph.Skew));
            AssertSamePlaces(plain, afterItalic);
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────

        private static void AssertSamePlaces(IReadOnlyList<GlyphPlace> expected, IReadOnlyList<GlyphPlace> actual)
        {
            Assert.Equal(expected.Select(glyph => glyph.Code), actual.Select(glyph => glyph.Code));
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].X, actual[i].X, 2);
                Assert.Equal(expected[i].Y, actual[i].Y, 2);
            }
        }

        /// <summary>
        /// The origin of every glyph whose operator sets its own place (the first of a word shown whole), with the slant of the text
        /// matrix it is shown under: what a reader computes from the Tm and Td operators. Word separators, which continue the pen, are left out.
        /// </summary>
        private static List<GlyphPlace> GlyphPlaces(string content)
        {
            const string Number = @"(-?[\d.]+)";
            var places = new List<GlyphPlace>();
            double x = 0, y = 0, skew = 0;
            foreach (Match move in Regex.Matches(content, $@"^BT$|(?:1 0 {Number} 1 )?{Number} {Number} T[dm]\s<([0-9A-F]{{4}})", RegexOptions.Multiline))
            {
                if (move.Value == "BT")
                {
                    (x, y, skew) = (0, 0, 0);
                    continue;
                }

                double first = Parse(move.Groups[2]), second = Parse(move.Groups[3]);
                if (move.Groups[1].Success)
                    (x, y, skew) = (first, second, Parse(move.Groups[1]));
                else
                    (x, y) = (x + first + skew * second, y + second);

                places.Add(new GlyphPlace(move.Groups[4].Value, x, y, skew));
            }

            return places;

            static double Parse(Group number) => double.Parse(number.Value, CultureInfo.InvariantCulture);
        }

        private static async Task<string> RenderAsync(string body, string? fontPath = null)
        {
            // Source Sans 3 comes with its regular face alone, and kerns "AVATAR".
            fontPath ??= BundledFonts.Ttf;
            var generator = new PdfGenerator();
            await using (var stream = File.OpenRead(fontPath))
                await generator.AddFontFromStream(stream);
            var family = TypefaceFixtures.FamilyNameOf(fontPath);

            var style = string.Create(CultureInfo.InvariantCulture, $"body, math {{ font-family: '{family}'; font-size: {Size}pt }}");
            var html = $"<!DOCTYPE html><html><head><style>{style}</style></head><body>{body}</body></html>";
            using var output = new MemoryStream();
            (await generator.GeneratePdf(html, new PdfGenerateConfig { PageSize = PageSize.A4, CompressContentStreams = false })).Save(output);
            return string.Join("\n", Regex.Matches(Encoding.Latin1.GetString(output.ToArray()), @"stream\r?\n(.*?)endstream", RegexOptions.Singleline)
                .Select(stream => stream.Groups[1].Value)
                .Where(stream => stream.Contains("BT\n")));
        }

        /// <summary>One placed glyph: its code, its origin in points and the slant of the text matrix.</summary>
        private readonly record struct GlyphPlace(string Code, double X, double Y, double Skew);
    }
}

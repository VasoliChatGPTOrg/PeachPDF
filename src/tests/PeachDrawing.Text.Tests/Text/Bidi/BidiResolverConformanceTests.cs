using PeachDrawing.Text.Unicode;
using PeachDrawing.Text.Internal.Text.Bidi;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace PeachDrawing.Text.Tests.Text.Bidi
{
    /// <summary>
    /// Runs <see cref="BidiResolver"/> against Unicode's own official conformance suite,
    /// <c>BidiCharacterTest.txt</c> (Unicode 18.0.0, linked from <c>assets/unicode/</c> - see
    /// <c>assets/unicode/generate_bidi_tables.py</c>), rather than a hand-picked subset: the real file is
    /// only ~92k test cases and runs in one pass well within a normal test timeout, so there is no reason
    /// to trust a smaller curated slice when the authoritative one is available. Per the file's own header,
    /// each line is one paragraph/one line of text, so this exercises the algorithm through rule L2
    /// inclusively (L3/L4 are explicitly out of scope of this file, and covered by
    /// <see cref="BidiMirrorResolverTests"/> instead).
    /// </summary>
    public class BidiResolverConformanceTests
    {
        private sealed record TestCase(int[] Codepoints, int ParagraphDirectionField, int ExpectedParagraphLevel, int?[] ExpectedLevels, int[] ExpectedVisualOrder);

        private static IEnumerable<TestCase> ReadTestCases()
        {
            var path = Path.Combine(AppContext.BaseDirectory, "BidiCharacterTest.txt");
            foreach (var line in File.ReadLines(path))
            {
                if (line.Length == 0 || line[0] == '#') continue;

                var fields = line.Split(';');
                if (fields.Length != 5) continue;

                var codepoints = fields[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(h => int.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture))
                    .ToArray();
                var direction = int.Parse(fields[1], CultureInfo.InvariantCulture);
                var paragraphLevel = int.Parse(fields[2], CultureInfo.InvariantCulture);
                var levels = fields[3].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t == "x" ? (int?)null : int.Parse(t, CultureInfo.InvariantCulture))
                    .ToArray();
                var visualOrder = fields[4].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => int.Parse(t, CultureInfo.InvariantCulture))
                    .ToArray();

                yield return new TestCase(codepoints, direction, paragraphLevel, levels, visualOrder);
            }
        }

        private static string ToText(int[] codepoints)
        {
            var sb = new StringBuilder(codepoints.Length);
            foreach (var cp in codepoints) sb.Append((System.Text.Rune)cp);
            return sb.ToString();
        }

        [Fact]
        public void Resolve_AgainstOfficialConformanceSuite_MatchesLevelsAndVisualOrder()
        {
            var total = 0;
            var levelFailures = new List<string>();
            var orderFailures = new List<string>();

            foreach (var testCase in ReadTestCases())
            {
                total++;
                var text = ToText(testCase.Codepoints);

                var direction = testCase.ParagraphDirectionField switch
                {
                    0 => BaseDirection.Ltr,
                    1 => BaseDirection.Rtl,
                    _ => BaseDirection.Auto
                };

                var result = BidiResolver.Resolve(text, direction);

                if (result.ParagraphLevel != testCase.ExpectedParagraphLevel)
                {
                    if (levelFailures.Count < 20)
                        levelFailures.Add($"[{string.Join(' ', testCase.Codepoints.Select(c => c.ToString("X")))}] paragraph level {result.ParagraphLevel} != expected {testCase.ExpectedParagraphLevel}");
                    continue;
                }

                // Codepoints are BMP-only in this file's actual data (verified: no surrogate pairs appear
                // in BidiCharacterTest.txt), so codepoint index == UTF-16 char index here.
                var levelMismatch = false;
                for (var i = 0; i < testCase.ExpectedLevels.Length; i++)
                {
                    var expected = testCase.ExpectedLevels[i];
                    if (expected is null) continue; // 'x' - X9-removed character, level not checked
                    if (result.Levels[i] != expected.Value) { levelMismatch = true; break; }
                }
                if (levelMismatch)
                {
                    if (levelFailures.Count < 20)
                        levelFailures.Add($"[{string.Join(' ', testCase.Codepoints.Select(c => c.ToString("X")))}] levels {string.Join(' ', result.Levels)} != expected {string.Join(' ', testCase.ExpectedLevels.Select(l => l?.ToString() ?? "x"))}");
                    continue;
                }

                var runs = BidiResolver.ReorderLine(result.Levels, 0, text.Length);
                var visualOrder = new List<int>();
                foreach (var run in runs)
                {
                    if (run.IsRtl)
                    {
                        for (var i = run.Start + run.Length - 1; i >= run.Start; i--)
                            if (testCase.ExpectedLevels[i] is not null) visualOrder.Add(i);
                    }
                    else
                    {
                        for (var i = run.Start; i < run.Start + run.Length; i++)
                            if (testCase.ExpectedLevels[i] is not null) visualOrder.Add(i);
                    }
                }

                if (!visualOrder.SequenceEqual(testCase.ExpectedVisualOrder))
                {
                    if (orderFailures.Count < 20)
                        orderFailures.Add($"[{string.Join(' ', testCase.Codepoints.Select(c => c.ToString("X")))}] visual order {string.Join(' ', visualOrder)} != expected {string.Join(' ', testCase.ExpectedVisualOrder)}");
                }
            }

            var failureCount = levelFailures.Count + orderFailures.Count;
            var message = $"{failureCount} mismatches out of {total} conformance cases.\n" +
                          $"Level failures (first 20): {string.Join("\n", levelFailures)}\n" +
                          $"Order failures (first 20): {string.Join("\n", orderFailures)}";

            Assert.True(levelFailures.Count == 0 && orderFailures.Count == 0, message);
        }

        /// <summary>
        /// The other half of the suite, <c>BidiTest.txt</c>: every sequence of up to four <c>Bidi_Class</c> values, in each paragraph direction. It is the half that has the explicit embedding
        /// characters in all places, so it covers what rule X9 removes and the rules after it still have to look past (section 5.2).
        /// </summary>
        [Fact]
        public void Resolve_AgainstTheClassBasedConformanceSuite_MatchesLevelsAndVisualOrder()
        {
            var total = 0;
            var failures = new List<string>();
            string[] levels = [], order = [];

            foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "BidiTest.txt")))
            {
                if (line.Length == 0 || line[0] == '#') continue;

                if (line.StartsWith("@Levels:", StringComparison.Ordinal)) levels = Tokens(line["@Levels:".Length..]);
                else if (line.StartsWith("@Reorder:", StringComparison.Ordinal)) order = Tokens(line["@Reorder:".Length..]);
                if (line[0] == '@') continue;

                var fields = line.Split(';');
                var text = string.Concat(Tokens(fields[0]).Select(static name => CharacterOfClass[name]));
                var directions = int.Parse(fields[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

                foreach (var (bit, direction) in new[] { (1, BaseDirection.Auto), (2, BaseDirection.Ltr), (4, BaseDirection.Rtl) })
                {
                    if ((directions & bit) == 0) continue;

                    total++;
                    var result = BidiResolver.Resolve(text, direction);
                    ApplyL1ToTheEndOfTheLine(text, result);

                    // The characters rule X9 removes, those with an 'x' in the file, have no level and no place in the line.
                    var kept = Enumerable.Range(0, text.Length).Where(i => levels[i] != "x").ToArray();
                    var actualLevels = kept.Select(i => result.Levels[i]).ToArray();
                    var actualOrder = BidiResolver.ReorderLine(actualLevels, 0, kept.Length)
                        .SelectMany(static run => run.IsRtl ? Enumerable.Range(run.Start, run.Length).Reverse() : Enumerable.Range(run.Start, run.Length))
                        .Select(i => kept[i]);

                    var expected = $"{string.Join(' ', levels.Where(static level => level != "x"))} / {string.Join(' ', order)}";
                    var actual = $"{string.Join(' ', actualLevels)} / {string.Join(' ', actualOrder)}";
                    if (actual != expected && failures.Count < 20) failures.Add($"{fields[0]} {direction}: {actual} != expected {expected}");
                }
            }

            Assert.True(total > 770_000, $"only {total} cases were read");
            Assert.True(failures.Count == 0, string.Join('\n', failures));
        }

        private static string[] Tokens(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>Rule L1, clause 4, which the resolver leaves to whoever knows where the line ends.</summary>
        private static void ApplyL1ToTheEndOfTheLine(string text, BidiAnalysis analysis)
        {
            for (var i = text.Length - 1; i >= 0; i--)
            {
                var type = Unicode.Bidi.ClassOf(new Rune(text[i]));
                if (type is BidiClass.WS or BidiClass.LRI or BidiClass.RLI or BidiClass.FSI or BidiClass.PDI) analysis.Levels[i] = analysis.ParagraphLevel;
                else if (type is not (BidiClass.BN or BidiClass.LRE or BidiClass.RLE or BidiClass.LRO or BidiClass.RLO or BidiClass.PDF)) return;
            }
        }

        private static readonly Dictionary<string, char> CharacterOfClass = new()
        {
            ["L"] = 'a',
            ["R"] = '\u05D0',
            ["AL"] = '\u0628',
            ["EN"] = '1',
            ["ES"] = '+',
            ["ET"] = '$',
            ["AN"] = '\u0661',
            ["CS"] = ',',
            ["NSM"] = '\u0300',
            ["BN"] = '\u00AD',
            ["B"] = '\u2029',
            ["S"] = '\t',
            ["WS"] = ' ',
            ["ON"] = '!',
            ["LRE"] = '\u202A',
            ["RLE"] = '\u202B',
            ["PDF"] = '\u202C',
            ["LRO"] = '\u202D',
            ["RLO"] = '\u202E',
            ["LRI"] = '\u2066',
            ["RLI"] = '\u2067',
            ["FSI"] = '\u2068',
            ["PDI"] = '\u2069'
        };
    }
}

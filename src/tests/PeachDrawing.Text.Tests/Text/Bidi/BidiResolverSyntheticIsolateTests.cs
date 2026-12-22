using PeachDrawing.Text.Unicode;
using PeachDrawing.Text.Internal.Text.Bidi;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PeachDrawing.Text.Tests.Text.Bidi
{
    /// <summary>
    /// What <see cref="BidiResolver"/> makes of an <see cref="EmbeddingSpan"/>, the host's way to name an embedding,
    /// an override or an isolate (a CSS <c>unicode-bidi</c> box) that has no control character in the text. The
    /// answer has to be the one the control characters would get (<see cref="ASpan_IsTheSameAsItsControlCharacters"/>),
    /// also where spans meet or nest with nothing between them and where the text begins or ends with one.
    /// </summary>
    public class BidiResolverSyntheticIsolateTests
    {
        [Fact]
        public void NestedIsolate_FlushAgainstEnclosingIsolateClose_DoesNotDoubleResolveTrailingContent()
        {
            // An isolate that ends where the one around it ends. What follows them both is text of the paragraph alone, and is resolved once, from what stands beside it there.
            const string text = "A שלום ש"; // "A " + "שלום" + " " + "ש"

            var outer = new EmbeddingSpan(Start: 2, Length: 4, Push: ExplicitPush.Rli); // "שלום"
            var inner = new EmbeddingSpan(Start: 4, Length: 2, Push: ExplicitPush.Rli); // "ום" (flush against outer's End)

            var result = BidiResolver.Resolve(text, BaseDirection.Ltr, [outer, inner]);

            // The space after them stands between "A" (L) with the isolate, which is neutral, and the last letter (R): it takes the direction of the paragraph (N2). Resolved as if it
            // went on from the inner isolate it would stand between two R.
            Assert.Equal(0, result.Levels[6]);

            Assert.Equal(1, result.Levels[7]);
        }

        [Fact]
        public void AdjacentIsolates_WithNoGapBetweenThem_StillResolveTrailingContent()
        {
            // Two sibling dir="rtl" boxes with no text between them: both isolates have the same level, and the letter after them has to be resolved all the same.
            const string text = "Aשתבגש"; // "A" + "שת" + "בג" + "ש"

            var span1 = new EmbeddingSpan(Start: 1, Length: 2, Push: ExplicitPush.Rli); // "שת"
            var span2 = new EmbeddingSpan(Start: 3, Length: 2, Push: ExplicitPush.Rli); // "בג"

            var result = BidiResolver.Resolve(text, BaseDirection.Ltr, [span1, span2]);

            Assert.Equal(1, result.Levels[5]);
        }

        [Fact]
        public void SyntheticFsiPush_OverContentStartingWithStrongRtlCharacter_ResolvesIsolateAsRtl()
        {
            // A synthetic Fsi push (CSS unicode-bidi: plaintext - see CssUnicodeBidiMapping.MapToPushes)
            // must apply real UAX#9 P2/P3 first-strong-character detection over its own [Start, End) text
            // range, exactly as a real U+2068 FIRST STRONG ISOLATE character would over its own
            // "matching PDI" range - not fall back to always behaving like Lri (issue #552).
            const string text = "A שלום B"; // "A " + "שלום" (leading strong-R) + " B"

            var fsi = new EmbeddingSpan(Start: 2, Length: 4, Push: ExplicitPush.Fsi); // "שלום"

            var result = BidiResolver.Resolve(text, BaseDirection.Ltr, [fsi]);

            // The isolate's own content is detected RTL, so I1/I2 keeps its strong-R characters at an odd
            // (level 1) embedding level - a wrongly-Lri-treated isolate would instead resolve this at the
            // even paragraph level (0) since Lri's own new level is the *next even* level up from the
            // paragraph's, not RTL.
            Assert.Equal(1, result.Levels[2]);
            Assert.Equal(1, result.Levels[5]);
        }

        [Fact]
        public void SyntheticFsiPush_WithLeadingNestedIsolateOverride_SkipsItRatherThanReadingItsFirstCharacter()
        {
            // UAX#9 P2 skips characters between an isolate initiator and its matching PDI when hunting for
            // the first strong character - and that applies to a CSS-synthetic nested isolate override
            // (e.g. a dir="rtl" span, mapped to its own Rli push) exactly as it would a real Unicode
            // LRI/RLI/FSI...PDI run, even though the nested override never occupies a character position
            // of its own in the flattened text for a naive per-character scan to notice. A synthetic
            // Fsi's own detection has to consult the override list, not just originalTypes, or this nested
            // span's leading strong-R character ('ש') would be read directly instead of skipped.
            const string text = "שלום Hello"; // nested-isolate "שלום" (strong-R) + " " + "Hello" (strong-L)

            // Outer plaintext box wraps the whole thing; inner is a plain dir="rtl" span (unicode-bidi:
            // isolate, not plaintext) over just "שלום" - added outer-before-inner, matching how
            // CssBidiParagraphResolver.Flatten always appends a box's own override before recursing into
            // any nested box's.
            var outerFsi = new EmbeddingSpan(Start: 0, Length: 10, Push: ExplicitPush.Fsi);
            var innerRli = new EmbeddingSpan(Start: 0, Length: 4, Push: ExplicitPush.Rli); // "שלום"

            var result = BidiResolver.Resolve(text, BaseDirection.Ltr, [outerFsi, innerRli]);

            // A strong character's own final level self-corrects to match its own type via I1/I2
            // regardless of which (right or wrong) explicit level the enclosing isolate picked, so 'H'..'o'
            // land at the same final level either way and can't tell a fixed detection apart from a buggy
            // one on their own. The space right after the nested isolate closes (index 4) is the
            // discriminating character: as a neutral, N0-N2 resolves it from its *sos* (start-of-sequence)
            // type, which - unlike a strong character's own final level - is read directly from the
            // outer isolate's actual (uncorrected) explicit level. Correctly detected LTR (even explicit
            // level) gives this space an L-matching sos, resolving it (via N1) to the same level as the
            // 'H' that follows it. A version that (wrongly) read 'ש' directly instead of skipping the
            // nested isolate would detect RTL (odd explicit level) instead, giving the space a
            // mismatched, one-level-lower R sos/N2 resolution as a result - even though 'H' itself still
            // self-corrects back to the "right" level regardless.
            Assert.Equal(result.Levels[5], result.Levels[4]);

            // The inner dir="rtl" span keeps its own explicit (not detected) RTL direction regardless -
            // one level above the outer isolate's own (correctly LTR/even) level.
            Assert.Equal(3, result.Levels[0]); // 'ש'
            Assert.Equal(3, result.Levels[3]); // 'ם'
        }

        [Fact]
        public void AnIsolateAtTheEdgeOfAParagraph_IsNeutralToTheTextBesideIt()
        {
            // "ab cd ef" from right to left, with "ab" and "ef" isolated. The isolate is one neutral character between the start of the paragraph, R, and "cd", L: so it has the level of
            // the paragraph, and the space after it too. An isolate that is taken for the letters in it leaves the space between two L.
            const string text = "ab cd ef";

            var result = BidiResolver.Resolve(text, BaseDirection.Rtl, [new EmbeddingSpan(0, 2, ExplicitPush.Lri), new EmbeddingSpan(6, 2, ExplicitPush.Lri)]);

            Assert.Equal([2, 2, 1, 2, 2, 1, 2, 2], result.Levels);
        }

        [Fact]
        public void TwoIsolatesNextToEachOther_AreResolvedApart()
        {
            // "a!" and "b", each in a right-to-left isolate of its own. The mark stands at the end of the first one, between L and the end of the isolate, R, and never between two L.
            var result = BidiResolver.Resolve("a!b", BaseDirection.Ltr, [new EmbeddingSpan(0, 2, ExplicitPush.Rli), new EmbeddingSpan(2, 1, ExplicitPush.Rli)]);

            Assert.Equal([2, 1, 2], result.Levels);
        }

        [Fact]
        public void SpansThatShareTheirStart_AreNestedByTheirLength()
        {
            var outer = new EmbeddingSpan(0, 3, ExplicitPush.Rli);
            var inner = new EmbeddingSpan(0, 1, ExplicitPush.Lri);

            Assert.Equal([2, 1, 2], BidiResolver.Resolve("a!b", BaseDirection.Ltr, [outer, inner]).Levels);
            Assert.Equal([2, 1, 2], BidiResolver.Resolve("a!b", BaseDirection.Ltr, [inner, outer]).Levels);
        }

        [Theory]
        [InlineData("c", " \u05D2")]
        [InlineData("\u05D2", " c")]
        [InlineData("2", "!")]
        public void SpansThatEndTogether_AreClosedFromTheInnermostOne(string before, string after)
        {
            // Three isolates in each other that all end at the same place. The text after them goes on from what stands before them, not from anything in them.
            foreach (var direction in new[] { BaseDirection.Ltr, BaseDirection.Rtl })
            {
                var marked = BidiResolver.Resolve($"{before}\u2067a\u2066\u05D0\u2067b\u2069\u2069\u2069{after}", direction);

                var spans = new[] { new EmbeddingSpan(1, 3, ExplicitPush.Rli), new EmbeddingSpan(2, 2, ExplicitPush.Lri), new EmbeddingSpan(3, 1, ExplicitPush.Rli) };
                var result = BidiResolver.Resolve($"{before}a\u05D0b{after}", direction, spans);

                Assert.Equal([marked.Levels[0], marked.Levels[2], marked.Levels[4], marked.Levels[6], .. marked.Levels[10..]], result.Levels);
            }
        }

        [Theory]
        [InlineData(ExplicitPush.Lre, '\u202A', '\u202C')]
        [InlineData(ExplicitPush.Rle, '\u202B', '\u202C')]
        [InlineData(ExplicitPush.Lro, '\u202D', '\u202C')]
        [InlineData(ExplicitPush.Rlo, '\u202E', '\u202C')]
        [InlineData(ExplicitPush.Lri, '\u2066', '\u2069')]
        [InlineData(ExplicitPush.Rli, '\u2067', '\u2069')]
        [InlineData(ExplicitPush.Fsi, '\u2068', '\u2069')]
        public void ASpan_IsTheSameAsItsControlCharacters(ExplicitPush push, char opening, char closing)
        {
            string[] inside = ["ab", "\u05D0\u05D1", "17", "!", "a \u05D0", "\u05D0 1"];
            string[] beside = ["", "c", "\u05D2", "2", " ", "c ", " c", "\u05D2 ", " \u05D2", "(", ")"];

            foreach (var direction in new[] { BaseDirection.Ltr, BaseDirection.Rtl, BaseDirection.Auto })
            {
                foreach (var (before, content, after) in from b in beside from i in inside from a in beside select (b, i, a))
                {
                    var marked = BidiResolver.Resolve(before + opening + content + closing + after, direction);
                    var expected = marked.Levels.Where((_, i) => i != before.Length && i != before.Length + 1 + content.Length);

                    var actual = BidiResolver.Resolve(before + content + after, direction, [new EmbeddingSpan(before.Length, content.Length, push)]);

                    Assert.Equal((marked.ParagraphLevel, string.Join(' ', expected)), (actual.ParagraphLevel, string.Join(' ', actual.Levels)));
                }
            }
        }

        [Fact]
        public void AnOverrideThatBeginsAnIsolate_EndsWithIt()
        {
            // RLI RLO "ab" PDF PDI " cd", what CSS makes of <bdo>. Rule X9 removes the RLO, so the RLI is the last character of its level run and the run after the isolate goes on from it.
            var result = BidiResolver.Resolve("\u2067\u202Eab\u202C\u2069 cd", BaseDirection.Rtl);

            Assert.Equal([2, 2], result.Levels[7..]);
        }

        [Fact]
        public void AnIsolateInAnOverride_TakesItsDirection()
        {
            // RLO (LRE "a" PDF) (LRI "b" PDI) (LRE "c" PDF) PDF. Rules X5b and X6a make the characters of the isolate R, and only a neutral one would take the direction of "a" and "c".
            var result = BidiResolver.Resolve("\u202E\u202Aa\u202C\u2066b\u2069\u202Ac\u202C\u202C", BaseDirection.Ltr);

            Assert.Equal((2, 1, 2, 1, 2), (result.Levels[2], result.Levels[4], result.Levels[5], result.Levels[6], result.Levels[8]));
        }

        [Fact]
        public void TheEdgeOfASequence_IsMeasuredByTheLevelsBesideItBeforeTheyAreResolved()
        {
            // RLE "a" PDF "1". The embedding has level 1, so the number after it begins with R and stays a number, although the letter before it ends up at level 2.
            var result = BidiResolver.Resolve("\u202Ba\u202C1", BaseDirection.Ltr);

            Assert.Equal((2, 2), (result.Levels[1], result.Levels[3]));
        }

        [Fact]
        public void AutoParagraphDirection_WithLeadingRealIsolateCharacter_SkipsItRatherThanReadingItsFirstCharacter()
        {
            // The real-Unicode-character counterpart of
            // SyntheticFsiPush_WithLeadingNestedIsolateOverride_..._: P2's "skip between an isolate
            // initiator and its matching PDI" applies just the same when the isolate initiator is an
            // actual U+2067 RIGHT-TO-LEFT ISOLATE character in the text (not a CSS-synthetic override) -
            // this is the pre-existing isolateDepth-tracking loop in ComputeAutoParagraphLevel that the
            // CSS-override-skip feature (added alongside this test) had to compose with, not replace.
            const string text = "⁧שלום⁩ Hello"; // RLI "שלום" PDI + " Hello"

            var result = BidiResolver.Resolve(text, BaseDirection.Auto);

            // First strong character outside any isolate is 'H' (L) - paragraph resolves LTR (level 0) -
            // reading the isolated 'ש' directly instead would have resolved RTL (level 1).
            Assert.Equal(0, result.ParagraphLevel);
        }
    }
}

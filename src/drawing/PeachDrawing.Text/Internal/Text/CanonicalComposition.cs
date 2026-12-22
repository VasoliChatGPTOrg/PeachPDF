using System;
using System.Globalization;
using System.Text;

namespace PeachDrawing.Text.Internal.Text
{
    /// <summary>
    /// Unicode's canonical composition (UAX #15) of a letter and the characters that belong to it: which single character they are equivalent to, such as š for an s and a caron.
    /// </summary>
    internal static class CanonicalComposition
    {
        /// <summary>
        /// How much of a sequence is looked at. No character stands for more than a letter and three marks, but a mark that composes may follow others that do not; a letter with more marks than this is no word of any language,
        /// and those past it are left as they are.
        /// </summary>
        internal const int LongestSequence = 32;

        /// <summary>The first character that can be a combining mark: no text of characters before it has one.</summary>
        internal const int FirstMark = 0x0300;

        // The arithmetic of the Hangul syllables (The Unicode Standard, section 3.12): each is a leading consonant, a vowel and perhaps a trailing consonant.
        private const int Syllables = 0xAC00, LeadingConsonants = 0x1100, Vowels = 0x1161, BeforeTrailingConsonants = 0x11A7;
        private const int LeadingConsonantCount = 19, VowelCount = 21, TrailingConsonantCount = 28;

        /// <summary>Whether a character belongs to the one before it: a combining mark of any kind, or the vowel or the trailing consonant of a Hangul syllable that is written in its parts.</summary>
        internal static bool Extends(Rune rune) =>
            rune.Value >= FirstMark && (rune.Value is >= Vowels and < Vowels + VowelCount or > BeforeTrailingConsonants and < BeforeTrailingConsonants + TrailingConsonantCount
                || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark);

        /// <summary>The canonical combining class of a character. Marks of different classes may stand in any order; nothing moves past a character of class 0.</summary>
        internal static int CombiningClassOf(int codePoint)
        {
            var ranges = CaseMappingData.CombiningClasses;
            var low = 0;
            var high = ranges.Length - 1;
            while (low <= high)
            {
                var mid = (low + high) / 2;
                if (codePoint < ranges[mid].First) high = mid - 1;
                else if (codePoint > ranges[mid].Last) low = mid + 1;
                else return ranges[mid].Class;
            }

            return 0;
        }

        /// <summary>
        /// Composes a letter with those of its marks that a font has one glyph for together with it. The marks are tried in the canonical order, so a circumflex and then a dot below compose with an e as a dot
        /// below and then a circumflex do, and a mark is passed over when one that acts on the same side of the letter stands before it and is left: the rules of UAX #15, in the way HarfBuzz's normalization follows them.
        /// </summary>
        /// <param name="sequence">The letter and its marks, at most <see cref="LongestSequence"/> characters. A sequence that starts with a mark composes with nothing: two vowel signs of an Indic script have a character of
        /// their own, but shaping sets each on its own side of the letter.</param>
        /// <param name="hasGlyph">Whether the font has a glyph for a character.</param>
        /// <param name="taken">Receives, for each character of the sequence, whether the composed character stands for it; it always does for the letter.</param>
        /// <returns>The composed character, or the letter itself when the font has no glyph for it with a mark.</returns>
        internal static Rune Compose(ReadOnlySpan<Rune> sequence, Func<Rune, bool> hasGlyph, Span<bool> taken)
        {
            taken[..sequence.Length].Clear();
            taken[0] = true;
            var composed = sequence[0];
            if (sequence.Length == 1 || Extends(composed))
                return composed;

            Span<int> order = stackalloc int[sequence.Length - 1];
            Span<int> classes = stackalloc int[sequence.Length - 1];
            Order(sequence, order, classes);

            var before = 0;
            for (var i = 0; i < order.Length; i++)
            {
                if ((before == 0 || before != classes[i]) && TryComposePair(composed.Value, sequence[order[i]].Value, out var composite) && hasGlyph(new Rune(composite)))
                {
                    composed = new Rune(composite);
                    taken[order[i]] = true;
                    continue;
                }

                before = classes[i];
                if (before == 0)
                    break;
            }

            return composed;
        }

        /// <summary>The canonical order of the marks of a sequence: by class, those of one class as they came. A mark of class 0 stays where it is, with what is before it before it and what is after it after it.</summary>
        private static void Order(ReadOnlySpan<Rune> sequence, Span<int> order, Span<int> classes)
        {
            for (var i = 0; i < order.Length; i++)
            {
                var combiningClass = CombiningClassOf(sequence[i + 1].Value);
                var at = i;
                for (; combiningClass != 0 && at > 0 && classes[at - 1] > combiningClass; at--)
                    (order[at], classes[at]) = (order[at - 1], classes[at - 1]);
                (order[at], classes[at]) = (i + 1, combiningClass);
            }
        }

        /// <summary>Finds the composite of a character and the one after it: a Hangul syllable by its arithmetic, every other one in the sorted triples of <see cref="CanonicalCompositionData.Compositions"/>.</summary>
        private static bool TryComposePair(int first, int second, out int composite)
        {
            composite = 0;
            var vowel = second - Vowels;
            if (first - LeadingConsonants is >= 0 and < LeadingConsonantCount and var leading && vowel is >= 0 and < VowelCount)
            {
                composite = Syllables + (leading * VowelCount + vowel) * TrailingConsonantCount;
                return true;
            }

            var trailing = second - BeforeTrailingConsonants;
            if (trailing is > 0 and < TrailingConsonantCount
                && first - Syllables is >= 0 and < LeadingConsonantCount * VowelCount * TrailingConsonantCount and var open && open % TrailingConsonantCount == 0)
            {
                composite = first + trailing;
                return true;
            }

            var triples = CanonicalCompositionData.Compositions;
            var low = 0;
            var high = triples.Length / 3 - 1;
            while (low <= high)
            {
                var mid = (low + high) / 2;
                var order = (first, second).CompareTo((triples[mid * 3], triples[mid * 3 + 1]));
                if (order < 0) high = mid - 1;
                else if (order > 0) low = mid + 1;
                else
                {
                    composite = triples[mid * 3 + 2];
                    return true;
                }
            }

            return false;
        }
    }
}

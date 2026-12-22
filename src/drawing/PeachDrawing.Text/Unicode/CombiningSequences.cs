using PeachDrawing.Text.Internal.Text;
using System;
using System.Text;

namespace PeachDrawing.Text.Unicode
{
    /// <summary>
    /// A character together with the combining marks after it, such as a letter with its accents: the "combining character sequence" of the Unicode Standard.
    /// A Hangul syllable that is written in its parts is one too.
    /// </summary>
    /// <remarks>
    /// Such a sequence is set in one font, or its marks would not stand on their letter (CSS Fonts 4, section 5.3, "cluster matching"). The font need not have the marks: many have only the
    /// accented letters, and shaping draws a letter and its accent with the glyph of the accented letter wherever the font has one. <see cref="IsSupported"/> answers whether a font can draw a
    /// sequence, in either way.
    /// </remarks>
    public static class CombiningSequences
    {
        /// <summary>
        /// The length of the character at a place of the text with the combining marks that follow it, and with the zero width joiners and non-joiners between and after them.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="index">Where the character begins, as a UTF-16 index.</param>
        /// <returns>The length in UTF-16 code units: that of the character alone when no mark follows it.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not the index of a character of the text.</exception>
        public static int LengthAt(string text, int index)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, text.Length);

            Rune.DecodeFromUtf16(text.AsSpan(index), out _, out var length);
            var end = index + length;
            while (end < text.Length)
            {
                Rune.DecodeFromUtf16(text.AsSpan(end), out var rune, out length);
                if (!CanonicalComposition.Extends(rune) && rune.Value is not (0x200C or 0x200D))
                    break;
                end += length;
            }

            return end - index;
        }

        /// <summary>
        /// The one character that a letter and as many of its marks as Unicode has a single character for are canonically equivalent to, in whatever order the marks are: š for an s and a caron.
        /// </summary>
        /// <param name="sequence">The letter and its marks.</param>
        /// <returns>The composed character, or the first one of the sequence when none of its marks composes with it.</returns>
        /// <exception cref="ArgumentException"><paramref name="sequence"/> is empty.</exception>
        public static Rune Compose(ReadOnlySpan<char> sequence)
        {
            if (sequence.IsEmpty)
                throw new ArgumentException("A combining character sequence has at least one character.", nameof(sequence));

            Span<Rune> runes = stackalloc Rune[CanonicalComposition.LongestSequence];
            Span<bool> taken = stackalloc bool[CanonicalComposition.LongestSequence];
            return CanonicalComposition.Compose(runes[..Read(sequence, runes)], static _ => true, taken);
        }

        /// <summary>
        /// Whether a font can draw a character with its marks: it has a glyph for each of them, or for the one character that the letter and some of its marks are canonically equivalent to and for the marks that are left.
        /// </summary>
        /// <param name="sequence">The character and its marks. A mark or a joiner that is never drawn, such as a variation selector, needs no glyph.</param>
        /// <param name="hasGlyph">Whether the font has a glyph for a character.</param>
        public static bool IsSupported(ReadOnlySpan<char> sequence, Func<Rune, bool> hasGlyph)
        {
            ArgumentNullException.ThrowIfNull(hasGlyph);
            if (sequence.IsEmpty)
                return true;

            Span<Rune> runes = stackalloc Rune[CanonicalComposition.LongestSequence];
            Span<bool> taken = stackalloc bool[CanonicalComposition.LongestSequence];
            var count = Read(sequence, runes);
            if (CanonicalComposition.Compose(runes[..count], hasGlyph, taken) == runes[0])
                taken[0] = false; // the letter is drawn by its own glyph, if there is one

            var place = 0;
            foreach (var rune in sequence.EnumerateRunes())
            {
                var isComposed = place < count && taken[place];
                var isNeverDrawn = place > 0 && UnicodeDefaultIgnorables.IsDefaultIgnorable(rune.Value);
                if (!isComposed && !isNeverDrawn && !hasGlyph(rune))
                    return false;
                place++;
            }

            return true;
        }

        /// <summary>Reads as many characters of a sequence as are looked at, and returns how many.</summary>
        private static int Read(ReadOnlySpan<char> sequence, Span<Rune> runes)
        {
            var count = 0;
            foreach (var rune in sequence.EnumerateRunes())
            {
                if (count == runes.Length)
                    break;
                runes[count++] = rune;
            }

            return count;
        }
    }
}

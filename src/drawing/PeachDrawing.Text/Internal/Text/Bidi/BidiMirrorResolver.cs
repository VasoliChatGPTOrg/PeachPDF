using PeachDrawing.Text.Unicode;
using System;
using System.Collections.Generic;
using System.Text;

namespace PeachDrawing.Text.Internal.Text.Bidi
{
    /// <summary>
    /// Prepares one <see cref="BidiRun"/>'s own text for left-to-right painting. <see cref="BidiResolver.ReorderLine"/>
    /// only reorders which run comes before which on the line - within a single run, UAX #9 rule L2 ("reverse
    /// any contiguous sequence of characters that are at that level or higher") still applies to the run's
    /// own characters whenever its level is odd (RTL): e.g. resolving Hebrew "alef bet" (stored/logical
    /// order) to display as "bet alef" (visual left-to-right order) is exactly one run being reversed this
    /// way, not two runs being reordered relative to each other. Rule L4 (mirrored characters - parentheses,
    /// brackets, angle brackets, etc., see <see cref="BidiMirroring"/>) is folded into the same pass since
    /// both only ever apply to an odd-level run and a caller always wants both done together before painting.
    /// A character is a grapheme cluster here: a letter keeps its combining marks after it (rule L3), where shaping
    /// puts them on it, and an emoji of several characters or a flag stays the one it is.
    /// This is a text-substitution "used value" concern applied once, at layout time, baked into the run's
    /// own text - paint never needs to know a run came from an RTL context at all.
    /// </summary>
    internal static class BidiMirrorResolver
    {
        /// <summary>
        /// Returns <paramref name="runText"/> unchanged if <paramref name="level"/> is even (LTR); otherwise
        /// returns the text reversed by character with every mirrorable character
        /// substituted for its mirror-image codepoint - ready to paint left-to-right as-is.
        /// </summary>
        public static string ApplyMirroring(string runText, byte level) =>
            (level & 1) == 0 ? runText : ReverseCharacters(runText, mirrors: true);

        /// <summary>
        /// The position-only half of <see cref="ApplyMirroring"/>'s reverse-then-mirror pass: reverses
        /// <paramref name="text"/> by the same characters, performing no
        /// mirror substitution. Used to build a ToUnicode text-extraction "logical source" string that
        /// is positionally aligned with an already-mirrored, already-reversed visual string - each
        /// position holds the true, original (unmirrored) character whose mirrored image was painted at
        /// that same visual position (see <c>PeachDrawing.Text.Internal.Fonts.CMapInfo.AddShapedText</c>'s own remarks).
        /// Unlike <see cref="ApplyMirroring"/>, always reverses regardless of <c>level</c> - the caller
        /// already knows whether reversal actually happened (that's exactly what decides whether it has
        /// a distinct logical source worth passing at all).
        /// </summary>
        public static string Reverse(string text) => ReverseCharacters(text, mirrors: false);

        private static string ReverseCharacters(string text, bool mirrors)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            var reversed = new StringBuilder(text.Length);
            IReadOnlyList<int> boundaries = Segmenter.FindGraphemeBoundaries(text);
            for (var i = boundaries.Count - 1; i > 0; i--)
            {
                foreach (var rune in text.AsSpan(boundaries[i - 1]..boundaries[i]).EnumerateRunes())
                    reversed.Append(mirrors && BidiMirroring.TryGetMirror(rune.Value, out var mirror) ? (Rune)mirror : rune);
            }

            return reversed.ToString();
        }
    }
}

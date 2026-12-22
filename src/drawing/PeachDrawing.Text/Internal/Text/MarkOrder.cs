using PeachDrawing.Text.Shaping;
using System;
using System.Collections.Generic;
using System.Text;

namespace PeachDrawing.Text.Internal.Text
{
    /// <summary>
    /// Puts the marks of a letter into the order that the rules of fonts are written for. A text may have them in several orders that are canonically equivalent (UAX #15) and have to look the same, but a rule of a font names
    /// one: a shin, its dot and then its vowel. That is the canonical order, except in the scripts whose combining classes say nothing about how their marks are set. Unicode puts a Hebrew vowel before the dot that belongs to the
    /// letter itself, and an Arabic vowel before the shadda it is written on. The order here is the one HarfBuzz's normalization makes, which is what fonts are tested with; for Arabic it is that of Unicode Technical Report #53.
    /// </summary>
    internal static class MarkOrder
    {
        // Places in the order, for the marks that a rule below names.
        private const int Patah = 20, Qamats = 21, Sheva = 22, Hiriq = 23, Meteg = 25, Below = 220, Above = 230;

        /// <summary>Orders a sequence of marks. Marks of the same place keep the order they have in the text, and nothing moves past a character that is not ordered at all.</summary>
        /// <param name="glyphs">The glyphs of the run, one for each character that is not part of another one's glyph yet.</param>
        /// <param name="start">The first of the marks.</param>
        /// <param name="count">How many marks there are, at most <see cref="CanonicalComposition.LongestSequence"/>.</param>
        /// <param name="text">The text of the run.</param>
        internal static void Apply(List<PlacedGlyph> glyphs, int start, int count, string text)
        {
            if (count < 2)
                return;

            Span<int> places = stackalloc int[count];
            for (var i = 0; i < count; i++)
                places[i] = PlaceOf(CharacterOf(glyphs[start + i], text));

            for (var first = 0; first < count; first++)
            {
                var end = first;
                while (end < count && places[end] != 0)
                    end++;

                if (end - first > 1)
                {
                    Sort(glyphs, start + first, places[first..end]);
                    PutLetterSignsFirst(glyphs, start + first, places[first..end], text);
                    PutMetegBeforeSecondVowel(glyphs, start + first, places[first..end]);
                }

                first = end;
            }
        }

        private static int CharacterOf(in PlacedGlyph glyph, string text) => Rune.TryGetRuneAt(text, glyph.ClusterStart, out var rune) ? rune.Value : 0;

        /// <summary>The place of a mark among those of its letter, and 0 for a character that nothing moves past: its canonical combining class, but for the classes and the characters that fonts expect elsewhere.</summary>
        private static int PlaceOf(int mark) => mark switch
        {
            0x0F39 => 127, // the Tibetan sign that changes the consonant, before the vowels
            0x0FC6 or 0x1A60 => 254, // a Tibetan ornament and the Tai Tham sign of a stacked consonant, after everything else
            _ => CanonicalComposition.CombiningClassOf(mark) switch
            {
                // Hebrew: the dot of a shin or a sin, dagesh, rafe, holam, the vowels, and meteg at the end.
                24 => 10,
                25 => 11,
                21 => 12,
                23 => 13,
                19 => 14,
                11 => 15,
                12 => 16,
                13 => 17,
                15 => 18,
                16 => 19,
                17 => Patah,
                18 => Qamats,
                10 => Sheva,
                14 => Hiriq,
                20 => 24,
                22 => Meteg,

                // Arabic: shadda, then the vowels.
                33 => 27,
                >= 27 and <= 32 and var vowel => vowel + 1,

                // Telugu's length marks and Thai's vowels below come before the marks of other scripts, Tibetan's u before its vowels above.
                84 => 4,
                91 => 5,
                103 => 3,
                130 => 132,
                132 => 131,
                var combiningClass => combiningClass,
            },
        };

        private static void Sort(List<PlacedGlyph> glyphs, int start, Span<int> places)
        {
            for (var i = 1; i < places.Length; i++)
            {
                for (var at = i; at > 0 && places[at - 1] > places[at]; at--)
                    Swap(glyphs, start, places, at - 1, at);
            }
        }

        /// <summary>
        /// Puts the Arabic signs that make another letter of theirs, such as a hamza, before the vowels: the ones below the letter first, then the ones above it. Only those at the head of their class move, because marks of one class
        /// keep their order.
        /// </summary>
        private static void PutLetterSignsFirst(List<PlacedGlyph> glyphs, int start, Span<int> places, string text)
        {
            var signs = 0;
            foreach (var place in (ReadOnlySpan<int>)[Below, Above])
            {
                var at = places.IndexOf(place);
                for (; at >= 0 && at < places.Length && places[at] == place && IsLetterSign(CharacterOf(glyphs[start + at], text)); at++, signs++)
                {
                    for (var from = at; from > signs; from--)
                        Swap(glyphs, start, places, from - 1, from);
                }
            }
        }

        /// <summary>Whether a character is one of the modifier combining marks of Unicode Technical Report #53.</summary>
        private static bool IsLetterSign(int mark) =>
            mark is 0x0654 or 0x0655 or 0x0658 or 0x06DC or 0x06E3 or 0x06E7 or 0x06E8 or 0x08CA or 0x08CB or 0x08CD or 0x08CE or 0x08CF or 0x08D3 or 0x08F3;

        /// <summary>
        /// Puts a meteg, or another mark below, between the two vowels of a Hebrew letter that has the vowel of a letter that is not written as well, as the lamed of Jerusalem does in the Bible: a patah or a qamats, the meteg, and then
        /// the sheva or the hiriq.
        /// </summary>
        private static void PutMetegBeforeSecondVowel(List<PlacedGlyph> glyphs, int start, Span<int> places)
        {
            for (var i = 2; i < places.Length; i++)
            {
                if (places[i - 2] is Patah or Qamats && places[i - 1] is Sheva or Hiriq && places[i] is Meteg or Below)
                {
                    Swap(glyphs, start, places, i - 1, i);
                    return;
                }
            }
        }

        private static void Swap(List<PlacedGlyph> glyphs, int start, Span<int> places, int first, int second)
        {
            (glyphs[start + first], glyphs[start + second]) = (glyphs[start + second], glyphs[start + first]);
            (places[first], places[second]) = (places[second], places[first]);
        }
    }
}

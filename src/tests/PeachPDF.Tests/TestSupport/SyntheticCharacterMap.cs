using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PeachPDF.Tests.TestSupport
{
    /// <summary>
    /// Derives a test font from a real one by changing the characters it has glyphs for. The glyphs themselves and every other table stay those of the source font, so
    /// what a test sees is what the same font would do if its maker had left the characters out, as many makers leave out the combining marks.
    /// </summary>
    internal static class SyntheticCharacterMap
    {
        private const int LastCharacter = 0x2FFFF, FirstSurrogate = 0xD800, LastSurrogate = 0xDFFF;

        /// <summary>The font without a glyph for the characters that <paramref name="isLeftOut"/> names.</summary>
        internal static byte[] Without(byte[] font, Func<Rune, bool> isLeftOut) => With(font, isLeftOut);

        /// <summary>The font with glyphs of its own for some more characters, and without one for those that <paramref name="isLeftOut"/> names.</summary>
        internal static byte[] With(byte[] font, Func<Rune, bool>? isLeftOut, params (int Character, int Glyph)[] added)
        {
            var face = TypefaceFixtures.FromBytes(font);
            var map = new SortedDictionary<int, int>();
            for (var character = 1; character <= LastCharacter; character++)
            {
                if (character is >= FirstSurrogate and <= LastSurrogate)
                    continue;

                var rune = new Rune(character);
                if (face.TryMapRune(rune, out var glyph) && isLeftOut?.Invoke(rune) != true)
                    map[character] = glyph;
            }

            foreach (var (character, glyph) in added)
                map[character] = glyph;

            var tables = SyntheticUvsFont.ReadTables(font, out var version);
            tables["cmap"] = Table(map);
            return SyntheticUvsFont.WriteTables(tables, version);
        }

        /// <summary>A character map with one subtable, of format 12 ("segmented coverage"), that has a segment for each character.</summary>
        private static byte[] Table(SortedDictionary<int, int> map)
        {
            const int header = 12, subtableHeader = 16, segment = 12;
            var bytes = new SfntByteBuilder();
            bytes.U16(0);
            bytes.U16(1);
            bytes.U16(3);  // Windows
            bytes.U16(10); // all of Unicode
            bytes.U32(header);
            bytes.U16(12);
            bytes.U16(0);
            bytes.U32((uint)(subtableHeader + segment * map.Count));
            bytes.U32(0);
            bytes.U32((uint)map.Count);
            foreach (var (character, glyph) in map.Select(entry => (entry.Key, entry.Value)))
            {
                bytes.U32((uint)character);
                bytes.U32((uint)character);
                bytes.U32((uint)glyph);
            }

            return bytes.ToArray();
        }
    }
}

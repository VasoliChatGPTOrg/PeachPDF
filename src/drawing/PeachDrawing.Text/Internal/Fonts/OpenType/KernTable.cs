using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace PeachDrawing.Text.Internal.Fonts.OpenType
{
    /// <summary>
    /// The old kerning table (<c>kern</c>): how much closer together, or further apart, two glyphs stand that follow each other on a line, in design units. It is
    /// the only kerning of a font whose <c>GPOS</c> table has no <c>kern</c> feature or that has no such table, as in many older and converted fonts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both forms of the table are read, OpenType's (version 0) and Apple's (version 1.0), with the two kinds of subtable that OpenType defines: a sorted list of
    /// pairs (format 0) and a table of pairs of classes (format 2). Apple's state machine and its compact class table (formats 1 and 3) are not.
    /// </para>
    /// <para>
    /// The subtables for horizontal text add up, as they do in HarfBuzz and so in browsers, which do not look at the bits by which a subtable says that it holds
    /// minimum values or replaces what came before. A subtable that moves glyphs across the line, or that is for a variation of the font, is left out.
    /// </para>
    /// </remarks>
    internal sealed class KernTable
    {
        private const int PairsFormat = 0, ClassesFormat = 2;

        // The coverage bits of OpenType's form, and those of Apple's, where horizontal text is what has no bit.
        private const int Horizontal = 0x01, CrossStream = 0x04;
        private const int AppleVertical = 0x80, AppleCrossStream = 0x40, AppleVariation = 0x20;

        private readonly Subtable[] _subtables;

        private KernTable(Subtable[] subtables) => _subtables = subtables;

        /// <summary>Reads the table, or gives <see langword="null"/> when it is damaged or has no kerning for horizontal text.</summary>
        /// <param name="data">the bytes of the font file</param>
        /// <param name="offset">where the table starts in <paramref name="data"/></param>
        /// <param name="length">the table's length</param>
        internal static KernTable? TryRead(byte[] data, int offset, int length)
        {
            try
            {
                var subtables = ReadSubtables(data.AsMemory(offset, length));
                return subtables.Count > 0 ? new KernTable([.. subtables]) : null;
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        /// <summary>How much the room between two glyphs changes when <paramref name="right"/> stands to the right of <paramref name="left"/>, in design units.</summary>
        internal int GetKerning(int left, int right)
        {
            int kerning = 0;
            foreach (Subtable subtable in _subtables)
                kerning += subtable.GetKerning(left, right);
            return kerning;
        }

        private static List<Subtable> ReadSubtables(ReadOnlyMemory<byte> table)
        {
            var subtables = new List<Subtable>();

            // OpenType's version is a 16-bit 0 and Apple's a 32-bit 1.0, so the first two bytes tell them apart.
            int version = UInt16(table, 0);
            if (version > 1)
                return subtables;

            bool apple = version == 1;
            int headerLength = apple ? 8 : 6;
            long count = apple ? UInt32(table, 4) : UInt16(table, 2);
            var rest = table[(apple ? 8 : 4)..];
            for (long i = 0; i < count; i++)
            {
                int length = (int)Math.Min(apple ? UInt32(rest, 0) : UInt16(rest, 2), int.MaxValue);
                ArgumentOutOfRangeException.ThrowIfLessThan(length, headerLength);

                // Two bytes cannot hold the length of a large subtable, and there are fonts whose only subtable is larger than it says. Nothing follows
                // the last one, so its length is not needed.
                var subtable = i < count - 1 ? rest[..length] : rest;
                int kind = UInt16(subtable, 4);
                int coverage = apple ? kind >> 8 : kind & 0xFF, format = apple ? kind & 0xFF : kind >> 8;
                bool isKerning = apple
                    ? (coverage & (AppleVertical | AppleCrossStream | AppleVariation)) == 0
                    : (coverage & (Horizontal | CrossStream)) == Horizontal;

                if (isKerning && format == PairsFormat)
                    subtables.Add(new PairList(subtable, headerLength));
                else if (isKerning && format == ClassesFormat)
                    subtables.Add(new ClassPairs(subtable, headerLength));

                rest = rest[Math.Min(length, rest.Length)..];
            }

            return subtables;
        }

        private static int UInt16(ReadOnlyMemory<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data.Span[at..]);

        private static uint UInt32(ReadOnlyMemory<byte> data, int at) => BinaryPrimitives.ReadUInt32BigEndian(data.Span[at..]);

        private static int Int16(ReadOnlyMemory<byte> data, int at) => BinaryPrimitives.ReadInt16BigEndian(data.Span[at..]);

        private abstract class Subtable
        {
            internal abstract int GetKerning(int left, int right);
        }

        /// <summary>Format 0: a list of pairs, each with its value, in the order of the left glyph and then the right one.</summary>
        private sealed class PairList : Subtable
        {
            // The number of pairs and the three numbers for a binary search that this reader works out itself.
            private const int HeaderLength = 8;
            private const int PairLength = 6;

            private readonly ReadOnlyMemory<byte> _pairs;

            internal PairList(ReadOnlyMemory<byte> subtable, int start) =>
                _pairs = subtable.Slice(start + HeaderLength, UInt16(subtable, start) * PairLength);

            internal override int GetKerning(int left, int right)
            {
                uint wanted = (uint)left << 16 | (uint)right;
                int low = 0, high = _pairs.Length / PairLength - 1;
                while (low <= high)
                {
                    int middle = (low + high) / 2;
                    uint pair = UInt32(_pairs, middle * PairLength);
                    if (pair == wanted)
                        return Int16(_pairs, middle * PairLength + 4);

                    if (pair < wanted)
                        low = middle + 1;
                    else
                        high = middle - 1;
                }

                return 0;
            }
        }

        /// <summary>
        /// Format 2: a table of values with a row for every class of left glyphs and a column for every class of right ones. A class is stated as a distance in bytes: that
        /// of a left glyph from the start of the subtable to its row, and that of a right one from the start of the row to the value.
        /// </summary>
        private sealed class ClassPairs : Subtable
        {
            private readonly ReadOnlyMemory<byte> _subtable;
            private readonly int _left, _right, _values;

            internal ClassPairs(ReadOnlyMemory<byte> subtable, int start)
            {
                _subtable = subtable;
                _left = UInt16(subtable, start + 2);
                _right = UInt16(subtable, start + 4);
                _values = UInt16(subtable, start + 6);

                // Reading the last class of both tables, and the start of the values, finds a damaged subtable here rather than in the middle of a text.
                _ = subtable.Slice(_left + 4, UInt16(subtable, _left + 2) * 2);
                _ = subtable.Slice(_right + 4, UInt16(subtable, _right + 2) * 2);
                _ = subtable[_values..];
            }

            internal override int GetKerning(int left, int right)
            {
                if (ClassOf(_left, left) is not { } row || ClassOf(_right, right) is not { } column)
                    return 0;

                int at = row + column;
                return at >= _values && at + 2 <= _subtable.Length ? Int16(_subtable, at) : 0;
            }

            /// <summary>The class of a glyph in one of the two class tables, which list a range of glyphs: null for a glyph outside it.</summary>
            private int? ClassOf(int table, int glyph)
            {
                int index = glyph - UInt16(_subtable, table);
                return index >= 0 && index < UInt16(_subtable, table + 2) ? UInt16(_subtable, table + 4 + index * 2) : null;
            }
        }
    }
}

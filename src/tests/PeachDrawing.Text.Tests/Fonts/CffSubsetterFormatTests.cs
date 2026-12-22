using System;
using System.IO;
using System.Linq;
using System.Text;
using PeachDrawing.Text.Internal.Fonts.OpenType;
using PeachDrawing.Text.Outlines;

namespace PeachDrawing.Text.Tests.Fonts
{
    /// <summary>Small byte-level cases for CFF structures that a large CID font does not contain.</summary>
    public class CffSubsetterFormatTests
    {
        [Fact]
        public void Subset_GivesEveryGlyphItsIndexForACid_WhateverTheCharsetWas()
        {
            byte[][] fonts =
            [
                BuildOrdinaryCff(charset: [0, 0, 1]),
                BuildOrdinaryCff(charset: [1, 0, 1, 0]),
                BuildOrdinaryCff(charset: [2, 0, 1, 0, 0]),
                BuildOrdinaryCff(charset: [0, 0, 1], fixedOffsets: true),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.ForPredefined(0)),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.ForPredefined(1)),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.ForPredefined(2)),
                BuildOrdinaryCff(),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.NoOperands),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.ZeroReal),

                // The names of the glyphs are not copied, so a charset that cannot be read does not stand in the way.
                BuildOrdinaryCff(charset: [99]),
                BuildOrdinaryCff(charsetOperand: CharsetOperand.NegativeOffset),

                SyntheticCff.CidKeyedFontWithFdArrayAndFdSelect(0),
            ];

            foreach (var font in fonts)
            {
                var subset = Read(CffSubsetter.Subset(font, [1]));

                Assert.True(subset.Table.IsSupported);
                Assert.True(subset.Table.IsCidKeyed);
                Assert.Equal([2, 0, 1, 0, 0], subset.Data.AsSpan(subset.Offset(OpCharset), 5).ToArray()); // one range from CID 1, one glyph long
            }
        }

        [Fact]
        public void Subset_ReadsAnOffsetInEveryFormADictionaryWritesIt()
        {
            // The padded Name INDEX pushes the CharStrings offset into DICT's two-byte positive form.
            var padded = BuildOrdinaryCff(namePadding: 300);
            Assert.NotNull(CffSubsetter.Subset(padded, [1]));
        }

        [Fact]
        public void Subset_OfAFontThatNamesItsGlyphs_StatesACidKeyedFontAndKeepsItsNotice()
        {
            byte[][] strings = [.. new[] { "1.002", "The notice", "glyphname", "An owner" }.Select(Encoding.ASCII.GetBytes)];
            var font = BuildOrdinaryCff(
                includeEncoding: true,
                strings: strings,
                entries: Dict(dict =>
                {
                    WriteDictEntry(dict, OpVersion, 391);
                    WriteDictEntry(dict, OpNotice, 392);
                    WriteDictEntry(dict, OpCopyright, 394);
                    WriteDictEntry(dict, OpWeight, 388);      // one of the strings every reader has
                    WriteDictEntry(dict, OpUniqueId, 5000);
                    WriteDictEntry(dict, OpXuid, 1, 2);
                    WriteDictEntry(dict, OpUnderlinePosition, -100);
                }));

            var subset = Read(CffSubsetter.Subset(font, [1]));

            // ROS has to be the first operator: it says that the font is CID-keyed. Its three operands take five bytes each here.
            Assert.Equal([12, 30], subset.TopDictBytes[15..17]);
            Assert.Equal(["Adobe", "Identity"], [subset.String(OpRos, 0), subset.String(OpRos, 1)]);
            Assert.Equal(0, subset.Number(OpRos, 2));
            Assert.Equal(2, subset.Number(OpCidCount));

            Assert.Equal("1.002", subset.String(OpVersion));
            Assert.Equal("The notice", subset.String(OpNotice));
            Assert.Equal("An owner", subset.String(OpCopyright));
            Assert.Equal(388, subset.Number(OpWeight));
            Assert.Equal(-100, subset.Number(OpUnderlinePosition));

            // What only a font with named glyphs has, and the ids under which a printer may keep the glyphs of the original.
            Assert.DoesNotContain("glyphname", subset.Strings);
            foreach (var op in new[] { OpEncoding, OpPrivate, OpUniqueId, OpXuid })
                Assert.False(subset.TopDict.Has(op), $"operator {op}");
        }

        [Fact]
        public void Subset_OfAFontThatNamesItsGlyphs_KeepsItsWidthsAndSubroutines()
        {
            const int defaultWidth = 500, nominalWidth = 600;
            byte[] privateDict = Dict(dict =>
            {
                WriteDictEntry(dict, OpDefaultWidth, defaultWidth);
                WriteDictEntry(dict, OpNominalWidth, nominalWidth);
                WriteDictEntry(dict, OpSubrs, 8); // right after the dictionary: two entries of three bytes, and this one of two
            });
            Assert.Equal(8, privateDict.Length);
            byte[][] charStrings =
            [
                [14],
                [32, 10, 14],                             // calls subroutine 0
                [33, 10, 14],                             // calls subroutine 1
            ];
            byte[][] localSubrs =
            [
                [149, 149, 21, 149, 139, 5, 139, 149, 5, 11], // a triangle from 10, 10
                [159, 159, 21, 159, 139, 5, 139, 159, 5, 11], // a larger one from 20, 20
            ];
            var font = BuildOrdinaryCff(charStrings, privateDict: privateDict, localSubrs: localSubrs);

            var subset = Read(CffSubsetter.Subset(font, [1]));

            Assert.True(Type2CharstringInterpreter.TryGetGlyphOutline(new CffTable(font, 0), 1, out var expected));
            Assert.True(Type2CharstringInterpreter.TryGetGlyphOutline(subset.Table, 1, out var actual));
            Assert.Equal(Points(expected), Points(actual));

            // The subroutine that only an unused glyph calls is emptied.
            Assert.Equal(2, subset.Table.LocalSubrsFor(1).Count);
            Assert.Equal([11], subset.Table.LocalSubrsFor(1)[1].ToArray());
            Assert.Equal([14], subset.Table.CharStrings[2].ToArray());

            // The one font dictionary all glyphs share has the widths of the original.
            int fdArrayAt = subset.Offset(OpFdArray);
            var fontDicts = CffIndex.Read(subset.Data, ref fdArrayAt);
            Assert.Equal(1, fontDicts.Count);
            Assert.True(CffDict.Parse(subset.Data, fontDicts.StartOffset(0), fontDicts.EndOffset(0)).TryGet(OpPrivate, out var where));
            var rewritten = CffDict.Parse(subset.Data, (int)where[1], (int)where[1] + (int)where[0]);
            Assert.True(rewritten.TryGet(OpDefaultWidth, out var defaults));
            Assert.True(rewritten.TryGet(OpNominalWidth, out var nominals));
            Assert.Equal([defaultWidth, nominalWidth], [defaults[0], nominals[0]]);
        }

        [Fact]
        public void Subset_IsRefusedWhereAGlyphIsDrawnFromTwoOthersByTheirCharacters()
        {
            // Glyph 1 is the deprecated form of endchar: the offset of the accent, and the codes of the letter and of the accent in
            // the standard encoding. Those say which glyphs through the names the subset leaves behind.
            byte[] composed = [139, 139, 139 + 65, 247, 86, 14];
            byte[] endsWithItsWidth = [149, 14];
            var font = BuildOrdinaryCff([[14], composed, endsWithItsWidth]);

            Assert.Null(CffSubsetter.Subset(font, [1]));
            Assert.NotNull(CffSubsetter.Subset(font, [2]));
        }

        [Fact]
        public void Subset_OfAFontThatNamesItsGlyphs_IsRefusedWhereACharstringCannotBeFollowed()
        {
            // The glyph calls a subroutine the font does not have, so what it draws, and from what, is unknown.
            Assert.Null(CffSubsetter.Subset(BuildOrdinaryCff([[14], [32, 10, 14]]), [1]));
        }

        [Fact]
        public void Subset_StatesTheEmOfTheFontFile()
        {
            // The table of a font that is drawn on 2048 units and does not say so was read with the head table beside it.
            var stated = Read(CffSubsetter.Subset(BuildOrdinaryCff(), [1], unitsPerEm: 2048));
            Assert.Equal([1.0 / 2048, 0, 0, 1.0 / 2048, 0, 0], stated.Numbers(OpFontMatrix));

            var cidKeyed = Read(CffSubsetter.Subset(SyntheticCff.CidKeyedFontWithFdArrayAndFdSelect(3), [1], unitsPerEm: 2048));
            Assert.Equal([1.0 / 2048, 0, 0, 1.0 / 2048, 0, 0], cidKeyed.Numbers(OpFontMatrix));

            // 1000 units are what every reader assumes.
            Assert.False(Read(CffSubsetter.Subset(BuildOrdinaryCff(), [1])).TopDict.Has(OpFontMatrix));
        }

        [Fact]
        public void Subset_KeepsTheMatrixOfTheFont_AndIsRefusedWhereThatIsNotTheEmOfItsFile()
        {
            // 0.001 0 0.0002 0.001 0 0, a slanted font on 1000 units.
            byte[] thousandth = [30, 0x0A, 0x00, 0x1F], slant = [30, 0x0A, 0x00, 0x02, 0xFF];
            byte[] matrix = [.. thousandth, 139, .. slant, .. thousandth, 139, 139, 12, 7];
            var font = BuildOrdinaryCff(entries: matrix);

            Assert.Equal([0.001, 0, 0.0002, 0.001, 0, 0], Read(CffSubsetter.Subset(font, [1])).Numbers(OpFontMatrix));
            Assert.Null(CffSubsetter.Subset(font, [1], unitsPerEm: 2048));
        }

        [Fact]
        public void Subset_FailsSoftForMissingAndEmptyTopDictEntries()
        {
            Assert.Null(CffSubsetter.Subset(BuildCffWithoutTopDict(), [0]));
            Assert.Null(CffSubsetter.Subset(BuildOrdinaryCff(emptyTopDict: true), [0]));
            Assert.Null(CffSubsetter.Subset(BuildOrdinaryCff(includeCharStrings: false), [0]));
            Assert.Null(CffSubsetter.Subset(BuildOrdinaryCff(emptyCharStringsOperand: true), [0]));
            Assert.Null(CffSubsetter.Subset(BuildOrdinaryCff(charStrings: []), [0]));

            // Past the quick length check, malformed INDEX bytes go through the fail-soft catch.
            Assert.Null(CffSubsetter.Subset([1, 0, 4, 4, 0, 1], [0]));
        }

        [Fact]
        public void Subset_RewritesCidFdSelectAndFallsBackForUnsupportedFormats()
        {
            foreach (var format in new[] { 0, 3 })
            {
                var cff = SyntheticCff.CidKeyedFontWithFdArrayAndFdSelect(format);
                var subset = CffSubsetter.Subset(cff, [0]);

                Assert.NotNull(subset);
                var rewritten = new CffTable(subset!, 0);
                Assert.True(rewritten.IsSupported);
                Assert.Equal([0x0E], rewritten.CharStrings[1].ToArray());
            }

            Assert.Null(CffSubsetter.Subset(
                SyntheticCff.CidKeyedFontWithUnsupportedFdSelectFormat(), [0]));
        }

        [Fact]
        public void Subset_RebuildsTopLevelPrivateDictionaryOffsets()
        {
            Assert.NotNull(CffSubsetter.Subset(
                BuildOrdinaryCff(privateDict: [139]), [1])); // Private DICT without local Subrs
            Assert.NotNull(CffSubsetter.Subset(
                BuildOrdinaryCff(privateDict: [19]), [1])); // Subrs operator with no operand
            Assert.NotNull(CffSubsetter.Subset(
                BuildOrdinaryCff(privateDict: [139], privateOperandCount: 1), [1]));
        }

        private const int OpVersion = 0, OpNotice = 1, OpWeight = 4, OpUniqueId = 13, OpXuid = 14, OpCharset = 15, OpEncoding = 16;
        private const int OpPrivate = 18, OpSubrs = 19, OpDefaultWidth = 20, OpNominalWidth = 21;
        private const int OpCopyright = 1200, OpUnderlinePosition = 1203, OpFontMatrix = 1207, OpRos = 1230, OpCidCount = 1234, OpFdArray = 1236;

        /// <summary>A CFF table taken apart far enough to see what its top dictionary states.</summary>
        private sealed record ReadCff(byte[] Data, CffTable Table, byte[] TopDictBytes, CffDict TopDict, string[] Strings)
        {
            private const int StandardStrings = 391;

            public double[] Numbers(int op)
            {
                Assert.True(TopDict.TryGet(op, out var operands), $"no operator {op}");
                return operands;
            }

            public double Number(int op, int operand = 0) => Numbers(op)[operand];

            public string String(int op, int operand = 0) => Strings[(int)Number(op, operand) - StandardStrings];

            public int Offset(int op) => (int)Number(op);
        }

        private static ReadCff Read(byte[]? cff)
        {
            Assert.NotNull(cff);

            int at = cff[2];
            CffIndex.Read(cff, ref at); // the name
            var topDicts = CffIndex.Read(cff, ref at);
            var strings = CffIndex.Read(cff, ref at);

            return new ReadCff(
                cff, new CffTable(cff, 0), topDicts[0].ToArray(), CffDict.Parse(cff, topDicts.StartOffset(0), topDicts.EndOffset(0)),
                [.. Enumerable.Range(0, strings.Count).Select(i => Encoding.ASCII.GetString(strings[i]))]);
        }

        private static (double X, double Y)[] Points(GlyphOutline outline) =>
        [
            .. outline.Contours
                .SelectMany(contour => contour.Segments.Select(segment => segment.End).Prepend(contour.Start))
                .Select(point => ((double)point.X, (double)point.Y)),
        ];

        private static byte[] Dict(Action<Stream> write)
        {
            using var dict = new MemoryStream();
            write(dict);
            return dict.ToArray();
        }

        private static void WriteDictEntry(Stream dict, int op, params int[] operands)
        {
            foreach (int operand in operands)
                WriteDictInt(dict, operand);

            if (op >= 1200)
            {
                dict.WriteByte(12);
                op -= 1200;
            }

            dict.WriteByte((byte)op);
        }

        private readonly record struct CharsetOperand(int? Predefined, bool Empty, bool RealZero, bool Negative)
        {
            public static CharsetOperand ForPredefined(int value) => new(value, false, false, false);
            public static CharsetOperand NoOperands => new(null, true, false, false);
            public static CharsetOperand ZeroReal => new(null, false, true, false);
            public static CharsetOperand NegativeOffset => new(null, false, false, true);
        }

        private static byte[] BuildOrdinaryCff(
            byte[][]? charStrings = null,
            byte[]? charset = null,
            CharsetOperand? charsetOperand = null,
            bool includeEncoding = false,
            bool includeCharStrings = true,
            bool emptyCharStringsOperand = false,
            bool emptyTopDict = false,
            int namePadding = 0,
            byte[]? privateDict = null,
            int privateOperandCount = 2,
            bool fixedOffsets = false,
            byte[][]? localSubrs = null,
            byte[][]? strings = null,
            byte[]? entries = null)
        {
            byte[] header = [1, 0, 4, 4];
            byte[] name = new byte[8 + namePadding];
            Encoding.ASCII.GetBytes("Subset").CopyTo(name, 0);
            byte[] nameIndex = BuildIndex([name]);
            byte[] stringIndex = BuildIndex(strings ?? []);
            byte[] globalSubrIndex = BuildIndex([]);
            byte[] charStringsIndex = BuildIndex(charStrings ?? [[14], [14]]);
            byte[] privateBytes = privateDict ?? [];

            byte[] TopDict(int charsetOffset, int charStringsOffset, int privateOffset)
            {
                if (emptyTopDict)
                    return [];

                using var dict = new MemoryStream();
                dict.Write(entries ?? []);

                if (includeEncoding)
                {
                    WriteDictInt(dict, 0);
                    dict.WriteByte(16);
                }

                if (charset is not null || charsetOperand is not null)
                {
                    if (charsetOperand is { } special)
                    {
                        if (special.Predefined is int predefined)
                            WriteDictInt(dict, predefined);
                        else if (special.Empty)
                        {
                            // No operands before the charset operator.
                        }
                        else if (special.RealZero)
                            dict.Write([30, 0x0F]);
                        else if (special.Negative)
                            WriteDictInt(dict, -109);
                        else
                            WriteDictInt(dict, charsetOffset);
                    }
                    else if (fixedOffsets)
                        WriteDictInt16(dict, charsetOffset);
                    else
                        WriteDictInt(dict, charsetOffset);

                    dict.WriteByte(15);
                }

                if (privateDict is not null)
                {
                    WriteDictInt(dict, privateDict.Length);
                    if (privateOperandCount > 1)
                        WriteDictInt(dict, privateOffset);
                    dict.WriteByte(18);
                }

                if (includeCharStrings)
                {
                    if (!emptyCharStringsOperand)
                    {
                        if (fixedOffsets)
                            WriteDictInt16(dict, charStringsOffset);
                        else
                            WriteDictInt(dict, charStringsOffset);
                    }

                    dict.WriteByte(17);
                }

                return dict.ToArray();
            }

            byte[] topDict = TopDict(0, 0, 0);
            byte[] topDictIndex = [];
            for (var attempt = 0; attempt < 8; attempt++)
            {
                topDictIndex = BuildIndex([topDict]);
                int dataStart = header.Length + nameIndex.Length + topDictIndex.Length
                                + stringIndex.Length + globalSubrIndex.Length;
                int charsetOffset = dataStart;
                int charStringsOffset = dataStart + (charset?.Length ?? 0);
                int privateOffset = charStringsOffset + charStringsIndex.Length;
                byte[] next = TopDict(charsetOffset, charStringsOffset, privateOffset);

                if (next.SequenceEqual(topDict))
                    break;

                topDict = next;
            }

            topDictIndex = BuildIndex([topDict]);
            int finalDataStart = header.Length + nameIndex.Length + topDictIndex.Length
                                 + stringIndex.Length + globalSubrIndex.Length;
            int finalCharsetOffset = finalDataStart;
            int finalCharStringsOffset = finalDataStart + (charset?.Length ?? 0);
            int finalPrivateOffset = finalCharStringsOffset + charStringsIndex.Length;
            if (!TopDict(finalCharsetOffset, finalCharStringsOffset, finalPrivateOffset).SequenceEqual(topDict))
                throw new InvalidOperationException("The synthetic CFF DICT offsets did not settle.");

            using var font = new MemoryStream();
            font.Write(header);
            font.Write(nameIndex);
            font.Write(topDictIndex);
            font.Write(stringIndex);
            font.Write(globalSubrIndex);
            if (charset is not null)
                font.Write(charset);
            font.Write(charStringsIndex);
            if (privateDict is not null)
                font.Write(privateBytes);
            if (localSubrs is not null)
                font.Write(BuildIndex(localSubrs));
            return font.ToArray();
        }

        private static byte[] BuildCffWithoutTopDict()
        {
            using var font = new MemoryStream();
            font.Write([1, 0, 4, 4]);
            font.Write(BuildIndex([Encoding.ASCII.GetBytes("EmptyTopDict")]));
            font.Write(BuildIndex([]));
            font.Write(BuildIndex([]));
            font.Write(BuildIndex([]));
            return font.ToArray();
        }

        private static byte[] BuildIndex(byte[][] entries)
        {
            if (entries.Length == 0)
                return [0, 0];

            var total = 1;
            foreach (var entry in entries)
                total += entry.Length;
            var offSize = total <= 0xFF ? 1 : 2;

            using var index = new MemoryStream();
            index.WriteByte((byte)(entries.Length >> 8));
            index.WriteByte((byte)entries.Length);
            index.WriteByte((byte)offSize);

            var offset = 1;
            WriteOffset(index, offset, offSize);
            foreach (var entry in entries)
            {
                offset += entry.Length;
                WriteOffset(index, offset, offSize);
            }

            foreach (var entry in entries)
                index.Write(entry);
            return index.ToArray();
        }

        private static void WriteOffset(Stream stream, int value, int size)
        {
            for (var shift = (size - 1) * 8; shift >= 0; shift -= 8)
                stream.WriteByte((byte)(value >> shift));
        }

        private static void WriteDictInt(Stream stream, int value)
        {
            if (value is >= -107 and <= 107)
            {
                stream.WriteByte((byte)(value + 139));
            }
            else if (value is >= 108 and <= 1131)
            {
                var adjusted = value - 108;
                stream.WriteByte((byte)(247 + (adjusted >> 8)));
                stream.WriteByte((byte)adjusted);
            }
            else if (value is >= -1131 and <= -108)
            {
                var adjusted = -value - 108;
                stream.WriteByte((byte)(251 + (adjusted >> 8)));
                stream.WriteByte((byte)adjusted);
            }
            else if (value is >= short.MinValue and <= short.MaxValue)
            {
                WriteDictInt16(stream, value);
            }
            else
            {
                stream.WriteByte(29);
                Span<byte> bytes = stackalloc byte[4];
                System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes, value);
                stream.Write(bytes);
            }
        }

        private static void WriteDictInt16(Stream stream, int value)
        {
            stream.WriteByte(28);
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
        }
    }
}

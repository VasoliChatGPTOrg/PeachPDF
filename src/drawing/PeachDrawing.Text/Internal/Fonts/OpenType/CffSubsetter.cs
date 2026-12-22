using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace PeachDrawing.Text.Internal.Fonts.OpenType
{
    /// <summary>
    /// Rewrites a CFF table keeping only the outlines a document actually
    /// draws.
    /// </summary>
    /// <remarks>
    /// A CJK font carries tens of thousands of glyphs, and a document that
    /// prints a name uses a handful. Without this the whole face is embedded:
    /// Noto Sans CJK put 13MB into a one page PDF.
    ///
    /// Glyph ids are left exactly as they are. Every other approach to
    /// subsetting a CFF renumbers the glyphs, and then has to renumber the
    /// charset, the FDSelect and the CID mapping the PDF was built against to
    /// match. Instead the CharStrings index keeps its original length and the
    /// glyphs the document does not use are replaced by an empty charstring,
    /// which is one byte. The subroutines are treated the same way: they are
    /// called by number, so the ones nothing reaches are emptied rather than
    /// removed. Nothing outside those two indexes has to be understood, only
    /// moved -- the FDSelect and private dictionaries are copied across
    /// untouched.
    ///
    /// The result is always CID-keyed, because that is the font program a PDF
    /// may put under a composite font (ISO 32000-1, Table 126). A font that
    /// names its glyphs instead -- nearly every OpenType font for a Latin or
    /// Cyrillic text does -- has its dictionaries rearranged for that: its
    /// Private dictionary goes to the one font dictionary all its glyphs
    /// share, and the glyph names, which nothing then refers to, stay behind.
    ///
    /// The font's own charset stays behind as well, whichever font it is. In a
    /// CID-keyed font that is a map from glyphs to CIDs, and in a real one it
    /// is not the identity: Noto Sans SC gives glyph 0 the CID 1 and goes on
    /// from there. The PDF addresses the font by glyph id, so every glyph gets
    /// its own id for a CID; with the original charset a viewer would resolve
    /// each of them through the wrong table and draw nothing.
    ///
    /// What does have to be understood is where those blocks are pointed at
    /// from, because moving them invalidates every offset in the top
    /// dictionary and in each font dictionary. Those dictionaries are
    /// therefore rebuilt with their offsets written at a fixed width, so a
    /// single layout pass settles: the sizes cannot change when the values do.
    /// </remarks>
    internal static class CffSubsetter
    {
        private const int OpVersion = 0;
        private const int OpNotice = 1;
        private const int OpFullName = 2;
        private const int OpFamilyName = 3;
        private const int OpWeight = 4;
        private const int OpUniqueId = 13;
        private const int OpXuid = 14;
        private const int OpCharset = 15;
        private const int OpEncoding = 16;
        private const int OpCharStrings = 17;
        private const int OpPrivate = 18;
        private const int OpSubrs = 19;
        private const int OpCopyright = 1200;
        private const int OpFontMatrix = 1207;
        private const int OpPostScript = 1221;
        private const int OpBaseFontName = 1222;
        private const int OpRos = 1230;
        private const int OpCidCount = 1234;
        private const int OpFdArray = 1236;
        private const int OpFdSelect = 1237;

        /// <summary>The strings every reader has; a string of the font's own follows them.</summary>
        private const int StandardStringCount = 391;

        /// <summary>The em a font is drawn on when no matrix says otherwise.</summary>
        internal const int DefaultUnitsPerEm = 1000;

        /// <summary>Type 2 endchar: draws nothing.</summary>
        private static readonly byte[] EmptyCharstring = [0x0E];

        /// <summary>Type 2 return: does nothing and comes straight back.</summary>
        private static readonly byte[] EmptySubr = [0x0B];

        /// <summary>
        /// Returns a CFF holding only <paramref name="usedGlyphs"/>, or null
        /// when the font is not one this can rewrite safely.
        /// </summary>
        /// <param name="cff">The CFF table of a font file.</param>
        /// <param name="usedGlyphs">The glyphs to keep.</param>
        /// <param name="unitsPerEm">The em the font file states in its head table.</param>
        public static byte[]? Subset(byte[] cff, IReadOnlyCollection<int> usedGlyphs, int unitsPerEm = DefaultUnitsPerEm)
        {
            ArgumentNullException.ThrowIfNull(cff);
            ArgumentNullException.ThrowIfNull(usedGlyphs);

            try
            {
                return SubsetCore(cff, usedGlyphs, unitsPerEm);
            }
            catch (Exception)
            {
                // A font this cannot take apart is embedded whole, as it was
                // before: a larger PDF is a far better outcome than a broken
                // one.
                return null;
            }
        }

        private static byte[]? SubsetCore(byte[] cff, IReadOnlyCollection<int> usedGlyphs, int unitsPerEm)
        {
            if (cff.Length < 4)
                return null;

            // Header: major, minor, hdrSize, offSize.
            int pos = cff[2];

            var nameIndex = ReadIndexBytes(cff, ref pos);
            var topDictIndex = CffIndex.Read(cff, ref pos);
            var strings = ReadIndexItems(cff, ref pos);
            var globalSubrs = ReadIndexItems(cff, ref pos);

            if (topDictIndex.Count < 1)
                return null;

            var topDict = topDictIndex[0].ToArray();
            var entries = ReadDictEntries(topDict);

            if (!TryGetOffset(entries, topDict, OpCharStrings, out var charStringsOffset))
                return null;

            var charStringsPos = charStringsOffset;
            var charStrings = CffIndex.Read(cff, ref charStringsPos);
            var glyphCount = charStrings.Count;

            if (glyphCount == 0)
                return null;

            var isCid = HasEntry(entries, OpFdArray) && HasEntry(entries, OpFdSelect);

            byte[] fdSelect;
            List<byte[]> fontDicts;

            if (isCid)
            {
                fdSelect = ReadFdSelect(cff, entries, topDict, glyphCount);
                var fdArrayPos = GetOffset(entries, topDict, OpFdArray);
                fontDicts = ReadIndexItems(cff, ref fdArrayPos);
            }
            else
            {
                fdSelect = StaticCffFontBuilder.OneFontDictionary(glyphCount);
                fontDicts = [PrivateEntry(topDict, entries)];
                (topDict, strings) = KeyByCid(topDict, entries, strings, glyphCount);
                entries = ReadDictEntries(topDict);
            }

            // A reader of the font file takes the em from its head table, and one of the bare table from its matrix. A font that
            // states none, or another em than its file, would change its size.
            if (!HasEntry(entries, OpFontMatrix) && !fontDicts.Exists(fontDict => HasEntry(ReadDictEntries(fontDict), OpFontMatrix)))
            {
                topDict = [.. topDict, .. FontMatrixEntry(unitsPerEm)];
                entries = ReadDictEntries(topDict);
            }
            else if (!isCid && !StatesEm(topDict, unitsPerEm))
            {
                return null;
            }

            var fdForGlyph = ParseFdSelect(fdSelect, glyphCount);
            var privates = new List<PrivateBlock>();

            foreach (var fontDict in fontDicts)
                privates.Add(ReadPrivate(cff, ReadDictEntries(fontDict), fontDict));

            var keep = new bool[glyphCount];

            // Glyph 0 is .notdef and always stays.
            keep[0] = true;

            foreach (var glyph in usedGlyphs)
            {
                if (glyph >= 0 && glyph < glyphCount)
                    keep[glyph] = true;
            }

            // Which subroutines the surviving glyphs can still reach. When any
            // charstring cannot be followed, every subroutine is kept: one
            // wrongly dropped would silently mis-draw a glyph.
            var usage = new CffSubrUsage(globalSubrs, fd => privates[fd].LocalSubrs);

            for (var gid = 0; gid < glyphCount && usage.Complete; gid++)
            {
                if (keep[gid])
                    usage.Add(charStrings[gid], fdForGlyph[gid]);
            }

            // An accented glyph can name the two glyphs it is drawn from by
            // their characters, which only the glyph names left behind resolve.
            if (!isCid && (usage.ComposesGlyphs || !usage.Complete))
                return null;

            var newCharStrings = new List<byte[]>(glyphCount);

            for (var gid = 0; gid < glyphCount; gid++)
                newCharStrings.Add(keep[gid] ? charStrings[gid].ToArray() : EmptyCharstring);

            var newGlobalSubrs = usage.Complete ? Blank(globalSubrs, usage.GlobalSubrs) : globalSubrs;

            if (usage.Complete)
            {
                for (var fd = 0; fd < privates.Count; fd++)
                {
                    privates[fd] = privates[fd] with
                    {
                        LocalSubrs = Blank(privates[fd].LocalSubrs, usage.LocalSubrsForFd(fd)),
                    };
                }
            }

            return Write(
                nameIndex, WriteIndex(strings), newGlobalSubrs, topDict, entries,
                StaticCffFontBuilder.IdentityCharset(glyphCount), fdSelect, newCharStrings, fontDicts, privates);
        }

        /// <summary>The FontMatrix entry of a dictionary for glyphs drawn on an em of the given units; nothing for the em every reader assumes.</summary>
        internal static byte[] FontMatrixEntry(int unitsPerEm)
        {
            if (unitsPerEm == DefaultUnitsPerEm)
                return [];

            // A real number is written as its characters, two to a byte, and ends in 0xF.
            const byte zero = 139;
            var digits = (1.0 / unitsPerEm).ToString("0.############", CultureInfo.InvariantCulture)
                .Select(c => c == '.' ? 0xA : c - '0')
                .Append(0xF)
                .ToArray();
            byte[] scale = [30, .. digits.Chunk(2).Select(pair => (byte)((pair[0] << 4) | (pair.Length > 1 ? pair[1] : 0xF)))];

            return [.. scale, zero, zero, .. scale, zero, zero, 12, OpFontMatrix - 1200];
        }

        /// <summary>Whether the matrix of a dictionary draws its glyphs on an em of the given units.</summary>
        private static bool StatesEm(byte[] topDict, int unitsPerEm) =>
            CffDict.Parse(topDict, 0, topDict.Length).TryGet(OpFontMatrix, out var matrix)
            && matrix is [_, _, _, var vertical, ..]
            && Math.Abs((vertical * unitsPerEm) - 1) < 0.001;

        /// <summary>The font dictionary of a font that has none: the entry for the Private dictionary, taken from its top dictionary.</summary>
        private static byte[] PrivateEntry(byte[] topDict, List<DictEntry> entries) =>
            TryGetEntry(entries, OpPrivate, out var entry) ? [.. topDict.AsSpan(entry.Start, entry.End - entry.Start), OpPrivate] : [];

        /// <summary>
        /// The top dictionary of a font that names its glyphs as that of a CID-keyed font, and the strings it still names, the
        /// copyright notice among them. The offsets are left out, because <see cref="BuildTopDict"/> states them.
        /// </summary>
        /// <remarks>
        /// The unique ids go because a printer may keep the glyphs of a font under them, and this font is no longer the one they stand for.
        /// </remarks>
        private static (byte[] TopDict, List<byte[]> Strings) KeyByCid(
            byte[] topDict, List<DictEntry> entries, List<byte[]> strings, int glyphCount)
        {
            var kept = new List<byte[]>();
            using var dict = new MemoryStream();

            WriteFixedInt(dict, Keep("Adobe"u8.ToArray()));
            WriteFixedInt(dict, Keep("Identity"u8.ToArray()));
            WriteFixedInt(dict, 0);
            WriteOperator(dict, OpRos);

            foreach (var (op, start, end) in entries)
            {
                if (op is OpUniqueId or OpXuid or OpPrivate)
                    continue;

                if (op is OpVersion or OpNotice or OpFullName or OpFamilyName or OpWeight or OpCopyright or OpPostScript or OpBaseFontName
                    && ReadOperands(topDict, start, end) is [>= StandardStringCount and var sid])
                    WriteFixedInt(dict, Keep(strings[(int)sid - StandardStringCount]));
                else
                    dict.Write(topDict.AsSpan(start, end - start));

                WriteOperator(dict, op);
            }

            WriteFixedInt(dict, glyphCount);
            WriteOperator(dict, OpCidCount);

            return (dict.ToArray(), kept);

            int Keep(byte[] text)
            {
                kept.Add(text);
                return StandardStringCount + kept.Count - 1;
            }
        }

        private static List<byte[]> Blank(IReadOnlyList<byte[]> subrs, IReadOnlySet<int> used)
        {
            var result = new List<byte[]>(subrs.Count);

            for (var i = 0; i < subrs.Count; i++)
                result.Add(used.Contains(i) ? subrs[i] : EmptySubr);

            return result;
        }

        /// <summary>A private dictionary and the local subroutines it points at.</summary>
        /// <remarks>
        /// The dictionary is rebuilt rather than copied, because its Subrs
        /// operand is an offset from the dictionary to the subroutines and in
        /// a real font they are nowhere near each other -- Noto CJK keeps all
        /// eighteen dictionaries together and the subroutines elsewhere.
        /// Writing the subroutines straight after their dictionary is what
        /// makes the rest of this file's layout free to change, and it is only
        /// possible if that one operand can be corrected.
        /// </remarks>
        private readonly record struct PrivateBlock(byte[] Dict)
        {
            public int DictLength => Dict.Length;

            public List<byte[]> LocalSubrs { get; init; } = [];

            public bool HasSubrs { get; init; }
        }

        private static PrivateBlock ReadPrivate(
            byte[] cff, List<DictEntry> entries, byte[] dict)
        {
            if (!TryGetEntry(entries, OpPrivate, out var entry))
                return new PrivateBlock([]);

            var operands = ReadOperands(dict, entry.Start, entry.End);

            if (operands.Count < 2)
                return new PrivateBlock([]);

            var size = (int)operands[0];
            var offset = (int)operands[1];

            var privateDict = cff.AsSpan(offset, size).ToArray();
            var privateEntries = ReadDictEntries(privateDict);

            if (!TryGetEntry(privateEntries, OpSubrs, out var subrsEntry))
                return new PrivateBlock(privateDict);

            var subrsOperands = ReadOperands(privateDict, subrsEntry.Start, subrsEntry.End);

            if (subrsOperands.Count == 0)
                return new PrivateBlock(privateDict);

            var subrsPos = offset + (int)subrsOperands[0];
            var subrs = ReadIndexItems(cff, ref subrsPos);

            // Built once to learn its length, then again to state it: the
            // subroutines follow the dictionary, so the offset to them is the
            // dictionary's own length. The operand is a fixed width, so the
            // second build is the same size as the first.
            var length = BuildPrivateDict(privateDict, privateEntries, 0).Length;

            return new PrivateBlock(BuildPrivateDict(privateDict, privateEntries, length))
            {
                LocalSubrs = subrs,
                HasSubrs = true,
            };
        }

        private static byte[] BuildPrivateDict(
            byte[] privateDict, List<DictEntry> entries, int subrsAt)
        {
            using var dict = new MemoryStream();

            foreach (var (op, start, end) in entries)
            {
                if (op == OpSubrs)
                    WriteFixedInt(dict, subrsAt);
                else
                    dict.Write(privateDict.AsSpan(start, end - start));

                WriteOperator(dict, op);
            }

            return dict.ToArray();
        }

        private static int[] ParseFdSelect(byte[] fdSelect, int glyphCount)
        {
            var result = new int[glyphCount];

            switch (fdSelect[0])
            {
                case 0:
                    for (var gid = 0; gid < glyphCount; gid++)
                        result[gid] = fdSelect[1 + gid];

                    return result;

                case 3:
                    {
                        var rangeCount = BinaryPrimitives.ReadUInt16BigEndian(fdSelect.AsSpan(1));
                        var at = 3;

                        for (var i = 0; i < rangeCount; i++)
                        {
                            var first = BinaryPrimitives.ReadUInt16BigEndian(fdSelect.AsSpan(at));
                            var fd = fdSelect[at + 2];
                            var next = BinaryPrimitives.ReadUInt16BigEndian(fdSelect.AsSpan(at + 3));

                            for (var gid = first; gid < next && gid < glyphCount; gid++)
                                result[gid] = fd;

                            at += 3;
                        }

                        return result;
                    }

                default:
                    throw new InvalidOperationException($"Unknown FDSelect format {fdSelect[0]}.");
            }
        }

        private static byte[] ReadFdSelect(
            byte[] cff, List<DictEntry> entries, byte[] dict, int glyphCount)
        {
            var offset = GetOffset(entries, dict, OpFdSelect);
            var format = cff[offset];

            var length = format switch
            {
                0 => 1 + glyphCount,
                // Format 3: the range count, that many three byte ranges, then
                // the sentinel glyph id.
                3 => 3 + (BinaryPrimitives.ReadUInt16BigEndian(cff.AsSpan(offset + 1)) * 3) + 2,
                _ => throw new InvalidOperationException($"Unknown FDSelect format {format}."),
            };

            return cff.AsSpan(offset, length).ToArray();
        }

        private static byte[] Write(
            byte[] nameIndex,
            byte[] stringIndex,
            List<byte[]> globalSubrs,
            byte[] topDict,
            List<DictEntry> topEntries,
            byte[] charset,
            byte[] fdSelect,
            List<byte[]> charStrings,
            List<byte[]> fontDicts,
            List<PrivateBlock> privates)
        {
            var globalSubrsIndex = WriteIndex(globalSubrs);
            var charStringsIndex = WriteIndex(charStrings);

            var privateBytes = new byte[privates.Count][];

            for (var i = 0; i < privates.Count; i++)
            {
                if (!privates[i].HasSubrs)
                {
                    privateBytes[i] = privates[i].Dict;
                    continue;
                }

                var subrs = WriteIndex(privates[i].LocalSubrs);
                var block = new byte[privates[i].Dict.Length + subrs.Length];

                privates[i].Dict.CopyTo(block, 0);
                subrs.CopyTo(block, privates[i].Dict.Length);

                privateBytes[i] = block;
            }

            // Every offset below is written at a fixed five bytes, so the
            // dictionaries are the same size whatever the offsets turn out to
            // be and one pass settles the layout.
            const int headerLength = 4;

            // Built with placeholder offsets purely to measure: the operands
            // are a fixed width, so the real one is the same size, and the
            // index around it is measured rather than predicted because its
            // own offsets shrink to fit what they point at.
            var placeholderTopDict = BuildTopDict(topDict, topEntries, 0, 0, 0, 0);

            var topDictIndexLength = WriteIndex([placeholderTopDict]).Length;

            var fdArrayPlaceholder = WriteIndex(BuildFontDicts(fontDicts, privates, null)).Length;

            var at = headerLength + nameIndex.Length + topDictIndexLength
                     + stringIndex.Length + globalSubrsIndex.Length;

            var charsetAt = at;
            at += charset.Length;

            var fdSelectAt = at;
            at += fdSelect.Length;

            var charStringsAt = at;
            at += charStringsIndex.Length;

            var fdArrayAt = at;
            at += fdArrayPlaceholder;

            var privateAt = new int[privates.Count];

            for (var i = 0; i < privates.Count; i++)
            {
                privateAt[i] = at;
                at += privateBytes[i].Length;
            }

            var fdArrayIndex = WriteIndex(BuildFontDicts(fontDicts, privates, privateAt));

            if (fdArrayIndex.Length != fdArrayPlaceholder)
                throw new InvalidOperationException("The font dictionaries did not settle to a fixed size.");

            var newTopDict = BuildTopDict(topDict, topEntries, charsetAt, fdSelectAt, charStringsAt, fdArrayAt);

            if (newTopDict.Length != placeholderTopDict.Length)
                throw new InvalidOperationException("The top dictionary did not settle to a fixed size.");

            using var stream = new MemoryStream(at);

            stream.WriteByte(1);            // major
            stream.WriteByte(0);            // minor
            stream.WriteByte(headerLength); // hdrSize
            stream.WriteByte(4);            // offSize

            stream.Write(nameIndex);
            stream.Write(WriteIndex([newTopDict]));
            stream.Write(stringIndex);
            stream.Write(globalSubrsIndex);
            stream.Write(charset);
            stream.Write(fdSelect);
            stream.Write(charStringsIndex);
            stream.Write(fdArrayIndex);

            foreach (var block in privateBytes)
                stream.Write(block);

            return stream.ToArray();
        }

        private static List<byte[]> BuildFontDicts(
            List<byte[]> fontDicts, List<PrivateBlock> privates, int[]? privateAt)
        {
            var result = new List<byte[]>(fontDicts.Count);

            for (var i = 0; i < fontDicts.Count; i++)
            {
                var entries = ReadDictEntries(fontDicts[i]);
                using var dict = new MemoryStream();

                foreach (var (op, start, end) in entries)
                {
                    if (op == OpPrivate)
                    {
                        WriteFixedInt(dict, privates[i].DictLength);
                        WriteFixedInt(dict, privateAt is null ? 0 : privateAt[i]);
                    }
                    else
                    {
                        dict.Write(fontDicts[i].AsSpan(start, end - start));
                    }

                    WriteOperator(dict, op);
                }

                result.Add(dict.ToArray());
            }

            return result;
        }

        /// <summary>The top dictionary with the entries of <paramref name="topDict"/> that are no offsets, then the offsets of what this file wrote.</summary>
        private static byte[] BuildTopDict(
            byte[] topDict, List<DictEntry> entries, int charsetAt, int fdSelectAt, int charStringsAt, int fdArrayAt)
        {
            using var dict = new MemoryStream();

            foreach (var (op, start, end) in entries)
            {
                // A CID-keyed font has no Encoding.
                if (op is OpCharset or OpEncoding or OpCharStrings or OpFdArray or OpFdSelect)
                    continue;

                dict.Write(topDict.AsSpan(start, end - start));
                WriteOperator(dict, op);
            }

            WriteOffsetEntry(charsetAt, OpCharset);
            WriteOffsetEntry(charStringsAt, OpCharStrings);
            WriteOffsetEntry(fdArrayAt, OpFdArray);
            WriteOffsetEntry(fdSelectAt, OpFdSelect);

            return dict.ToArray();

            void WriteOffsetEntry(int offset, int op)
            {
                WriteFixedInt(dict, offset);
                WriteOperator(dict, op);
            }
        }

        /// <summary>
        /// Writes an integer as the five byte form whatever its value, so a
        /// dictionary's size does not depend on offsets not yet known.
        /// </summary>
        private static void WriteFixedInt(Stream stream, int value)
        {
            Span<byte> buffer = stackalloc byte[5];
            buffer[0] = 29;
            BinaryPrimitives.WriteInt32BigEndian(buffer[1..], value);
            stream.Write(buffer);
        }

        private static void WriteOperator(Stream stream, int op)
        {
            if (op >= 1200)
            {
                stream.WriteByte(12);
                stream.WriteByte((byte)(op - 1200));
                return;
            }

            stream.WriteByte((byte)op);
        }

        private static byte[] WriteIndex(List<byte[]> items)
        {
            using var stream = new MemoryStream();

            if (items.Count == 0)
            {
                stream.WriteByte(0);
                stream.WriteByte(0);
                return stream.ToArray();
            }

            var total = 1;

            foreach (var item in items)
                total += item.Length;

            // Offsets are one based and the last points past the data, so the
            // largest value written is the total length.
            var offSize = total switch
            {
                <= 0xFF => 1,
                <= 0xFFFF => 2,
                <= 0xFFFFFF => 3,
                _ => 4,
            };

            Span<byte> buffer = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(buffer, (ushort)items.Count);
            stream.Write(buffer);
            stream.WriteByte((byte)offSize);

            var offset = 1;
            WriteOffset(stream, offset, offSize);

            foreach (var item in items)
            {
                offset += item.Length;
                WriteOffset(stream, offset, offSize);
            }

            foreach (var item in items)
                stream.Write(item);

            return stream.ToArray();
        }

        private static void WriteOffset(Stream stream, int value, int offSize)
        {
            for (var shift = (offSize - 1) * 8; shift >= 0; shift -= 8)
                stream.WriteByte((byte)(value >> shift));
        }

        private static byte[] ReadIndexBytes(byte[] data, ref int pos)
        {
            var start = pos;
            CffIndex.Read(data, ref pos);
            return data.AsSpan(start, pos - start).ToArray();
        }

        private static List<byte[]> ReadIndexItems(byte[] data, ref int pos)
        {
            var index = CffIndex.Read(data, ref pos);
            var items = new List<byte[]>(index.Count);

            for (var i = 0; i < index.Count; i++)
                items.Add(index[i].ToArray());

            return items;
        }

        private static bool TryGetOffset(
            List<DictEntry> entries, byte[] dict, int op, out int offset)
        {
            offset = 0;

            if (!TryGetEntry(entries, op, out var entry))
                return false;

            var operands = ReadOperands(dict, entry.Start, entry.End);

            if (operands.Count == 0)
                return false;

            offset = (int)operands[^1];
            return true;
        }

        private static int GetOffset(List<DictEntry> entries, byte[] dict, int op) =>
            TryGetOffset(entries, dict, op, out var offset)
                ? offset
                : throw new InvalidOperationException($"The dictionary has no operator {op}.");

        /// <summary>
        /// Every operator in a dictionary, with the bytes of its operands.
        /// </summary>
        /// <remarks>
        /// The operands are kept as bytes rather than values so an entry this
        /// code has no interest in can be copied across exactly as it was,
        /// reals included.
        /// </remarks>
        /// <summary>One operator of a dictionary, and the bytes of its operands.</summary>
        private readonly record struct DictEntry(int Op, int Start, int End);

        private static bool TryGetEntry(List<DictEntry> entries, int op, out DictEntry found)
        {
            foreach (var entry in entries)
            {
                if (entry.Op == op)
                {
                    found = entry;
                    return true;
                }
            }

            found = default;
            return false;
        }

        private static bool HasEntry(List<DictEntry> entries, int op) => TryGetEntry(entries, op, out _);

        /// <remarks>
        /// In order, because a CID keyed font must state ROS first and a
        /// reader is entitled to insist on it.
        /// </remarks>
        private static List<DictEntry> ReadDictEntries(byte[] dict)
        {
            var entries = new List<DictEntry>();
            var operandStart = 0;
            var pos = 0;

            while (pos < dict.Length)
            {
                int b0 = dict[pos];

                if (b0 <= 21)
                {
                    var operandEnd = pos;
                    var op = b0;
                    pos++;

                    if (b0 == 12)
                    {
                        op = 1200 + dict[pos];
                        pos++;
                    }

                    entries.Add(new DictEntry(op, operandStart, operandEnd));
                    operandStart = pos;
                    continue;
                }

                pos += b0 switch
                {
                    28 => 3,
                    29 => 5,
                    30 => RealLength(dict, pos),
                    >= 32 and <= 246 => 1,
                    >= 247 and <= 254 => 2,
                    _ => throw new InvalidOperationException($"Unexpected dictionary byte {b0}."),
                };
            }

            return entries;
        }

        private static List<double> ReadOperands(byte[] dict, int start, int end)
        {
            var operands = new List<double>();
            var pos = start;

            while (pos < end)
            {
                int b0 = dict[pos];

                switch (b0)
                {
                    case 28:
                        operands.Add(BinaryPrimitives.ReadInt16BigEndian(dict.AsSpan(pos + 1)));
                        pos += 3;
                        break;

                    case 29:
                        operands.Add(BinaryPrimitives.ReadInt32BigEndian(dict.AsSpan(pos + 1)));
                        pos += 5;
                        break;

                    case 30:
                        // A real: never an offset, so its value is not needed.
                        operands.Add(0);
                        pos += RealLength(dict, pos);
                        break;

                    case >= 32 and <= 246:
                        operands.Add(b0 - 139);
                        pos++;
                        break;

                    case >= 247 and <= 250:
                        operands.Add(((b0 - 247) * 256) + dict[pos + 1] + 108);
                        pos += 2;
                        break;

                    case >= 251 and <= 254:
                        operands.Add((-(b0 - 251) * 256) - dict[pos + 1] - 108);
                        pos += 2;
                        break;

                    default:
                        throw new InvalidOperationException($"Unexpected operand byte {b0}.");
                }
            }

            return operands;
        }

        private static int RealLength(byte[] dict, int pos)
        {
            var length = 1;

            while (true)
            {
                var b = dict[pos + length];
                length++;

                if ((b & 0x0F) == 0x0F || (b >> 4) == 0x0F)
                    break;
            }

            return length;
        }
    }
}

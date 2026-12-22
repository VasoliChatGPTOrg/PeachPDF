using System;

namespace PeachDrawing.Text.Export
{
    /// <summary>
    /// A font made ready to be embedded in a document: the bytes of a font file, and what kind of outlines they hold.
    /// </summary>
    public sealed class ExportedFont
    {
        private readonly byte[] _data;

        internal ExportedFont(byte[] data, bool hasCffOutlines, bool isSubset, ExportedFontFormat format, bool isCidKeyed)
        {
            _data = data;
            HasCffOutlines = hasCffOutlines;
            IsSubset = isSubset;
            Format = format;
            IsCidKeyed = isCidKeyed;
        }

        /// <summary>The bytes of the font, in the form <see cref="Format"/> says.</summary>
        public ReadOnlyMemory<byte> Data => _data;

        /// <summary>
        /// Whether the glyphs are drawn from CFF outlines (a <c>CFF </c> table, in an OpenType font or on its own), and not from
        /// TrueType outlines.
        /// </summary>
        public bool HasCffOutlines { get; }

        /// <summary>
        /// Whether the font holds only the glyphs that were asked for. A font with CFF outlines is handed over whole where they cannot be
        /// cut down, and where it is not CID-keyed and is to keep its character map.
        /// </summary>
        public bool IsSubset { get; }

        /// <summary>
        /// What <see cref="Data"/> is: an OpenType font file, or the bare Compact Font Format table of a CID-keyed CFF font.
        /// </summary>
        public ExportedFontFormat Format { get; }

        /// <summary>
        /// Whether the CFF outlines are those of a CID-keyed font, which a reader finds by CID and not by glyph index. In a font that was
        /// cut down the two are the same number; a font handed over whole (<see cref="IsSubset"/>) has the CIDs it came with.
        /// </summary>
        public bool IsCidKeyed { get; }
    }
}

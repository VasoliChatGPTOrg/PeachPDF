// Derived from PDFsharp (MIT) - see LICENSE.md

using PeachDrawing.Core;
using PeachDrawing.PDF.Engine.Drawing;
using PeachDrawing.PDF.Engine.Filters;
using PeachDrawing.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PeachDrawing.PDF.Engine.Advanced;

/// <summary>
/// Represents a composite font. Used for Unicode encoding.
/// </summary>
internal sealed class PdfType0Font : PdfFont
{
    public PdfType0Font(PdfDocument document)
        : base(document)
    { }

    public PdfType0Font(PdfDocument document, TypefaceFont font)
        : base(document)
    {
        Elements.SetName(Keys.Type, "/Font");
        Elements.SetName(Keys.Subtype, "/Type0");
        Elements.SetName(Keys.Encoding, "/Identity-H");

        FontDescriptor = new PdfFontDescriptor(document, font.Typeface);
        _characterMapInfo = new CharacterMapInfo(font.Typeface);
        _descendantFont = new PdfCidFont(document, FontDescriptor);
        _descendantFont.CharacterMapInfo = _characterMapInfo;

        // Create ToUnicode map
        _toUnicode = new PdfToUnicodeMap(document, _characterMapInfo);
        document.Internals.AddObject(_toUnicode);
        Elements.Add(Keys.ToUnicode, _toUnicode);

        _fontName = PdfTypefaceMetrics.GetBaseName(font.Typeface);
        // CID fonts are always embedded
        BaseFont = PdfFont.CreateEmbeddedFontSubsetName(_fontName);

        FontDescriptor.FontName = BaseFont;
        _descendantFont.BaseFont = BaseFont;

        PdfArray descendantFonts = new(document);
        Owner._irefTable.Add(_descendantFont);
        descendantFonts.Elements.Add(_descendantFont.RequiredReference);
        Elements[Keys.DescendantFonts] = descendantFonts;
    }

    public string BaseFont
    {
        get => Elements.GetName(Keys.BaseFont);
        set { Elements.SetName(Keys.BaseFont, value); }
    }

    readonly PdfCidFont _descendantFont = null!;

    /// <summary>The font's name without the subset tag.</summary>
    readonly string _fontName = null!;

    internal override void PrepareForSave()
    {
        base.PrepareForSave();

        // First, because the font program says which kind of descendant it needs, and that says where the variant codes are mapped.
        _descendantFont.PrepareForSave();
        bool hasVariantCodes = _characterMapInfo is { VariantCidToGlyph.Count: > 0 };
        bool mapsCodes = hasVariantCodes && _descendantFont.IsCidFontType0;

        // Use GetGlyphIndices to create the widths array.
        Typeface typeface = FontDescriptor._typeface;
        StringBuilder w = new("[");
        if (_characterMapInfo is not null)
        {
            int[] glyphIndices = _characterMapInfo.GetGlyphIndices();
            int count = glyphIndices.Length;
            int[] glyphWidths = new int[count];

            for (int idx = 0; idx < count; idx++)
                glyphWidths[idx] = PdfTypefaceMetrics.GlyphWidth(typeface, glyphIndices[idx]);


            for (int idx = 0; idx < count; idx++)
                w.Append(System.Globalization.CultureInfo.InvariantCulture, $"{glyphIndices[idx]}[{glyphWidths[idx]}]");
            if (hasVariantCodes && !mapsCodes)
            {
                foreach (var variant in _characterMapInfo.VariantCidToGlyph)
                    w.Append(System.Globalization.CultureInfo.InvariantCulture, $"{variant.Key}[{PdfTypefaceMetrics.GlyphWidth(typeface, variant.Value)}]");
            }
            w.Append("]");
            _descendantFont.Elements.SetValue(PdfCidFont.Keys.W, new PdfLiteral(w.ToString()));

            // A deterministic file tags the subset with a hash of the font and of the glyphs it keeps, which the widths list names.
            if (Owner.Options.Deterministic)
            {
                byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(_fontName + "/" + typeface.ContentHash + "/" + w));
                BaseFont = CreateEmbeddedFontSubsetName(_fontName, hash);
                FontDescriptor.FontName = BaseFont;
                _descendantFont.BaseFont = BaseFont;
            }
        }
        if (mapsCodes)
            WriteEncoding();
        _toUnicode.PrepareForSave();
    }

    /// <summary>
    /// Writes a CMap in place of Identity-H for a font with a CIDFontType0 descendant, once some glyph is drawn with a code of its own (see
    /// <see cref="CharacterMapInfo.VariantCidToGlyph"/>). Such a descendant has no <c>/CIDToGIDMap</c>, so the codes are told apart here:
    /// each glyph's own index is the code of its CID, as before, and each variant code stands for the CID of the glyph it draws.
    /// </summary>
    private void WriteEncoding()
    {
        const int entriesPerBlock = 100; // the most entries one operator of a CMap may list
        string name = BaseFont[1..7] + "-H"; // the tag of the subset, which no other font of the document has

        var cmap = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n");
        cmap.Append("/CIDSystemInfo <</Registry(Adobe)/Ordering(Identity)/Supplement 0>> def\n");
        cmap.Append("/CMapName /").Append(name).Append(" def\n/CMapType 1 def\n/WMode 0 def\n");
        cmap.Append("1 begincodespacerange\n<0000><FFFF>\nendcodespacerange\n");

        var codes = _characterMapInfo.GetGlyphIndices().Select(glyph => KeyValuePair.Create(glyph, glyph)).Concat(_characterMapInfo.VariantCidToGlyph.OrderBy(variant => variant.Key));
        foreach (var block in codes.Chunk(entriesPerBlock))
        {
            cmap.Append(CultureInfo.InvariantCulture, $"{block.Length} begincidchar\n");
            foreach (var (code, cid) in block)
                cmap.Append(CultureInfo.InvariantCulture, $"<{code:X4}> {cid}\n");
            cmap.Append("endcidchar\n");
        }
        cmap.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend");

        PdfDictionary stream = new(Owner);
        Owner.Internals.AddObject(stream);
        stream.Elements.SetName("/Type", "/CMap");
        stream.Elements.SetName("/CMapName", "/" + name);
        stream.Elements.SetValue("/CIDSystemInfo", PdfCidFont.CreateCidSystemInfo());
        stream.Elements.SetInteger("/WMode", 0);
        byte[] bytes = Encoding.ASCII.GetBytes(cmap.ToString());
        if (!Owner.Options.NoCompression)
        {
            bytes = StreamCompression.Encode(_document.Options, bytes, out var filter);
            stream.Elements["/Filter"] = new PdfName(filter);
        }
        stream.Elements["/Length"] = new PdfInteger(bytes.Length);
        stream.CreateStream(bytes);
        Elements[Keys.Encoding] = stream.RequiredReference;
    }

    /// <summary>
    /// Predefined keys of this dictionary.
    /// </summary>
    internal new sealed class Keys : PdfFont.Keys
    {
        /// <summary>
        /// (Required) The type of PDF object that this dictionary describes;
        /// must be Font for a font dictionary.
        /// </summary>
        public new const string Type = "/Type";

        /// <summary>
        /// (Required) The type of font; must be Type0 for a Type 0 font.
        /// </summary>
        public new const string Subtype = "/Subtype";

        /// <summary>
        /// (Required) The PostScript name of the font. In principle, this is an arbitrary
        /// name, since there is no font program associated directly with a Type 0 font
        /// dictionary. The conventions described here ensure maximum compatibility
        /// with existing Acrobat products.
        /// If the descendant is a Type 0 CIDFont, this name should be the concatenation
        /// of the CIDFont's BaseFont name, a hyphen, and the CMap name given in the
        /// Encoding entry (or the CMapName entry in the CMap). If the descendant is a
        /// Type 2 CIDFont, this name should be the same as the CIDFont's BaseFont name.
        /// </summary>
        public new const string BaseFont = "/BaseFont";

        /// <summary>
        /// (Required) The name of a predefined CMap, or a stream containing a CMap
        /// that maps character codes to font numbers and CIDs. If the descendant is a
        /// Type 2 CIDFont whose associated TrueType font program is not embedded
        /// in the PDF file, the Encoding entry must be a predefined CMap name.
        /// </summary>
        public const string Encoding = "/Encoding";

        /// <summary>
        /// (Required) A one-element array specifying the CIDFont dictionary that is the
        /// descendant of this Type 0 font.
        /// </summary>
        public const string DescendantFonts = "/DescendantFonts";

        /// <summary>
        /// ((Optional) A stream containing a CMap file that maps character codes to
        /// Unicode values.
        /// </summary>
        public const string ToUnicode = "/ToUnicode";

    }
}

using System.Buffers.Binary;
using System.Text;
using PeachDrawing;
using PeachDrawing.Core;
using PeachDrawing.PDF;
using PeachDrawing.PDF.Engine;
using PeachDrawing.PDF.Import;
using PeachDrawing.Text.Shaping;
using PeachPDF.Tests.TestSupport;

namespace PeachPDF.Tests.PdfEngineTests.Fonts;

/// <summary>
/// How a font with outlines in a CFF table goes into a PDF: as the font program of a CIDFontType0 descendant (ISO 32000-1, Table 126).
/// Such a descendant has no <c>/CIDToGIDMap</c>, so a glyph that stands for two texts gets the code of each from a CMap instead.
/// </summary>
public class CffFontEmbeddingTests
{
    private static readonly ShapeSettings Superscript = ShapeSettings.Default with { Position = SubSuperMode.Super };

    private static byte[] Asset(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name));

    /// <summary>Writes a page that shows each text on a line of its own, and gives it back with the one font it uses.</summary>
    private static async Task<WrittenFont> WriteAsync(byte[] font, PdfComposerOptions? options, params (string Text, ShapeSettings Features)[] lines)
    {
        var context = new PdfRenderContext();
        var name = "Cff-" + Guid.NewGuid().ToString("N");
        await using (var stream = new MemoryStream(font))
        {
            await context.AddFont(stream, name);
        }

        var drawn = context.GetFont(name, 20, PaintFontStyle.Regular)!;
        using var composer = new PdfComposer(context, options ?? new PdfComposerOptions());
        var canvas = composer.AddPage(600, 50 * lines.Length).Canvas;
        for (int line = 0; line < lines.Length; line++)
        {
            canvas.DrawString(lines[line].Text, drawn, PaintColor.Black, new PaintPoint(10, 10 + (50 * line)), new Size(580, 30), features: lines[line].Features);
        }

        using var written = new MemoryStream();
        composer.Save(written);

        var file = PdfSourceDocument.Open(written.ToArray());
        var fonts = file.DictOf((PdfDictionary)file.InheritedAttribute(file.Pages[0], "Resources")!, "Font")!;

        return new WrittenFont(written.ToArray(), file, (PdfDictionary)file.Resolve(Assert.Single(fonts).Value)!);
    }

    private sealed record WrittenFont(byte[] Pdf, PdfSourceDocument File, PdfDictionary Composite)
    {
        public PdfDictionary Descendant => (PdfDictionary)File.Resolve(File.ArrayOf(Composite, "DescendantFonts")!.Elements[0])!;

        public PdfDictionary Descriptor => File.DictOf(Descendant, "FontDescriptor")!;

        public PdfDictionary Program => File.DictOf(Descriptor, "FontFile3")!;

        public string? DescendantKind => File.NameOf(Descendant.GetRaw("Subtype"));

        public string? ProgramKind => File.NameOf(Program.GetRaw("Subtype"));

        public string Text => PdfPageSource.Open(Pdf).GetText(0).Text;

        /// <summary>The glyphs a line of the page shows, as the reader of the engine resolves them.</summary>
        public int[] Cids(int line)
        {
            var cmap = File.Resolve(Composite.GetRaw("Encoding")) is PdfDictionary { Stream: not null } stream
                ? PdfCMap.Parse(File.DecodeStream(stream).Data, "Embedded", _ => null)
                : PdfCMap.Identity(false);
            string shown = Encoding.Latin1.GetString(File.GetPageContent(File.Pages[0])).Split("Tj")[line];

            return [.. cmap.Decode(Encoding.Latin1.GetString(Convert.FromHexString(shown[(shown.LastIndexOf('<') + 1)..shown.LastIndexOf('>')]))).Select(code => code.Cid)];
        }
    }

    [Theory]
    [InlineData("SourceCodePro-Regular.otf", "Hamburgefonstiv \u0416\u0161")] // names its glyphs, as most fonts with CFF outlines do
    [InlineData("HintingCffCid.otf", "HELLO")]                               // CID-keyed
    [InlineData("VariableCff2Test.otf", "ABCDEF")]                           // CFF2 outlines, which a PDF has no use for as they are
    public async Task AFontWithCffOutlines_IsWrittenAsACidKeyedTableOfTheGlyphsItDraws(string asset, string text)
    {
        var original = Asset(asset);

        var font = await WriteAsync(original, null, (text, ShapeSettings.Default));

        Assert.Equal("/CIDFontType0", font.DescendantKind);
        Assert.False(font.Descendant.ContainsKeyRaw("CIDToGIDMap"));
        Assert.Equal("/CIDFontType0C", font.ProgramKind);
        Assert.False(font.Program.ContainsKeyRaw("Length1")); // a TrueType program has it
        Assert.Equal("/Identity-H", font.File.NameOf(font.Composite.GetRaw("Encoding")));
        Assert.Equal(text, font.Text);

        // The codes of the page are glyph indices and the CIDs of the table are the same numbers, so a reader finds every glyph.
        var table = CffFont.Parse(font.File.DecodeStream(font.Program).Data);
        Assert.NotNull(table);
        Assert.True(table.IsCid);
        Assert.Equal(Enumerable.Range(0, table.GlyphCount), table.CidOfGlyph);
    }

    [Fact]
    public async Task AFontWithCffOutlines_TakesTheRoomOfTheGlyphsItDraws()
    {
        var original = Asset("SourceCodePro-Regular.otf");

        var font = await WriteAsync(original, null, ("Hamburgefonstiv", ShapeSettings.Default));

        Assert.True(font.Pdf.Length < original.Length / 8, $"the PDF has {font.Pdf.Length} bytes, the font {original.Length}");
    }

    [Fact]
    public async Task AFontThatNamesItsGlyphs_AndCannotBeCutDown_IsWrittenWholeAsAnOpenTypeFile()
    {
        // The matrix of its outlines says 1000 units to the em; a font file that says otherwise is one the exporter does not take apart.
        var damaged = Asset("HintingCffMatrix.otf");
        BinaryPrimitives.WriteUInt16BigEndian(damaged.AsSpan(TableAt(damaged, "head") + 18), 2000);

        var font = await WriteAsync(damaged, null, ("Hello", ShapeSettings.Default));

        // The CIDs of a font that is not CID-keyed are glyph indices (ISO 32000-1, 9.7.4.2), which is what the page shows.
        Assert.Equal("/OpenType", font.ProgramKind);
        Assert.Equal(damaged, font.File.DecodeStream(font.Program).Data);
        Assert.Equal("/CIDFontType0", font.DescendantKind);
        Assert.False(font.Descendant.ContainsKeyRaw("CIDToGIDMap"));
        Assert.Equal("Hello", font.Text);
    }

    [Fact]
    public async Task ACidKeyedFont_ThatCannotBeCutDown_StaysACidFontType2WithTheIdentityMap()
    {
        // The entry that says where the font dictionary of each glyph is found (FDSelect, 12 37) becomes one for something else.
        var damaged = Asset("HintingCffCid.otf");
        int cff = TableAt(damaged, "CFF ");
        int fdSelect = cff + damaged.AsSpan(cff).IndexOf((ReadOnlySpan<byte>)[12, 37]);
        damaged[fdSelect + 1] = 38;

        var font = await WriteAsync(damaged, null, ("HELLO", ShapeSettings.Default));

        // Its own CIDs are not the glyph indices the page shows, so only a map from one to the other finds the glyphs.
        Assert.Equal("/OpenType", font.ProgramKind);
        Assert.Equal("/CIDFontType2", font.DescendantKind);
        Assert.Equal("/Identity", font.File.NameOf(font.Descendant.GetRaw("CIDToGIDMap")));
    }

    [Fact]
    public async Task AGlyphOfATrueTypeFont_ThatStandsForTwoTexts_IsFoundThroughTheMapOfTheDescendant()
    {
        // Source Sans 3 draws the Greek letter omega and the sign for ohm with one glyph.
        var font = await WriteAsync(Asset("SourceSans3-Regular.ttf"), null, ("\u03A9", ShapeSettings.Default), ("\u2126", ShapeSettings.Default));

        Assert.Equal("/CIDFontType2", font.DescendantKind);
        Assert.Equal("\u03A9\n\u2126", font.Text);
        Assert.Equal("/Identity-H", font.File.NameOf(font.Composite.GetRaw("Encoding")));

        int glyph = Assert.Single(font.Cids(0));
        int code = Assert.Single(font.Cids(1));
        Assert.NotEqual(glyph, code);
        var map = font.File.DecodeStream((PdfDictionary)font.File.Resolve(font.Descendant.GetRaw("CIDToGIDMap"))!).Data;
        Assert.Equal(glyph, BinaryPrimitives.ReadUInt16BigEndian(map.AsSpan(code * 2)));
    }

    [Fact]
    public async Task AGlyphOfAFontWithCffOutlines_ThatStandsForTwoTexts_IsFoundThroughACMap()
    {
        // Source Code Pro draws the superscript form of a 2 with the glyph of the character U+00B2. The first line needs more than the
        // hundred entries that one operator of a CMap may list.
        string many = string.Concat(Enumerable.Range(0x21, 94).Concat(Enumerable.Range(0x410, 64)).Select(char.ConvertFromUtf32));

        var font = await WriteAsync(
            Asset("SourceCodePro-Regular.otf"), null, (many, ShapeSettings.Default), ("\u00B2", ShapeSettings.Default), ("2", Superscript));

        Assert.Equal("/CIDFontType0", font.DescendantKind);
        Assert.Equal(many + "\n\u00B2\n2", font.Text);

        // The CMap takes both codes to the one glyph, and states the collection of the descendant (ISO 19005-2, 6.2.11.3.1).
        Assert.Equal(Assert.Single(font.Cids(1)), Assert.Single(font.Cids(2)));
        var encoding = font.File.DictOf(font.Composite, "Encoding")!;
        Assert.Equal("/CMap", font.File.NameOf(encoding.GetRaw("Type")));
        Assert.Equal(0, font.File.IntOf(encoding.GetRaw("WMode")));
        Assert.Equal(font.File.DictOf(font.Descendant, "CIDSystemInfo")!.ToString(), font.File.DictOf(encoding, "CIDSystemInfo")!.ToString());

        string cmap = Encoding.Latin1.GetString(font.File.DecodeStream(encoding).Data);
        Assert.StartsWith("/CIDInit /ProcSet findresource begin", cmap);
        Assert.Contains($"/CMapName {font.File.NameOf(encoding.GetRaw("CMapName"))} def", cmap);
        Assert.Contains("/WMode 0 def", cmap);
        var blocks = cmap.Split(" begincidchar")[..^1].Select(before => int.Parse(before[(before.LastIndexOf('\n') + 1)..])).ToArray();
        Assert.Equal(100, blocks[0]);
        Assert.All(blocks, count => Assert.InRange(count, 1, 100));
        Assert.True(blocks.Length > 1);
    }

    [Fact]
    public async Task TheCidSetOfPdfA1_HasTheCidsOfTheTable_AndNotTheCodesOfTheCMap()
    {
        var options = new PdfComposerOptions { Conformance = PdfAConformance.PdfA1B, CreationDate = DateTimeOffset.UnixEpoch };

        var font = await WriteAsync(Asset("SourceCodePro-Regular.otf"), options, ("\u00B2", ShapeSettings.Default), ("2", Superscript));

        int glyph = Assert.Single(font.Cids(1));
        var cidSet = font.File.DecodeStream(font.File.DictOf(font.Descriptor, "CIDSet")!).Data;
        Assert.Equal((glyph / 8) + 1, cidSet.Length);
        Assert.Equal(0x80, cidSet[0]);                                 // .notdef, which every subset has
        Assert.Equal(0x80 >> (glyph % 8), cidSet[glyph / 8]);
    }

    [Theory]
    [InlineData("SourceCodePro-Regular.otf", "HAMBURG")]
    [InlineData("VariableCff2Test.otf", "ABCDEF")]
    public async Task TheGlyphsOfTheWrittenFont_AreDrawnWhereTheFontDrawsThem(string asset, string text)
    {
        var font = await WriteAsync(Asset(asset), null, (text, ShapeSettings.Default));
        using var page = new RasterRenderContext().CreateCanvas(600, 50);
        Assert.Empty(PdfPagePainter.Paint(font.File, font.File.Pages[0], page));

        var context = new RasterRenderContext();
        await context.AddFontFromBytes("Original", Asset(asset));
        using var direct = context.CreateCanvas(600, 50);
        direct.DrawString(text, context.GetFont("Original", 20, PaintFontStyle.Regular)!, PaintColor.Black, new PaintPoint(10, 10), new Size(580, 30));

        var written = page.ToPixelBuffer().PremultipliedRgba.Span;
        var expected = direct.ToPixelBuffer().PremultipliedRgba.Span;
        long ink = 0, difference = 0;
        for (int i = 3; i < expected.Length; i += 4)
        {
            ink += expected[i];
            difference += Math.Abs(expected[i] - written[i]);
        }

        Assert.True(ink > 10_000, $"{ink}");
        Assert.True(difference < ink / 50, $"{difference} of {ink}");
    }

    /// <summary>Where a table of a font file starts.</summary>
    private static int TableAt(byte[] font, string tag)
    {
        int count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        int record = Enumerable.Range(0, count).Select(i => 12 + (i * 16)).First(at => Encoding.ASCII.GetString(font, at, 4) == tag);

        return BinaryPrimitives.ReadInt32BigEndian(font.AsSpan(record + 8));
    }
}

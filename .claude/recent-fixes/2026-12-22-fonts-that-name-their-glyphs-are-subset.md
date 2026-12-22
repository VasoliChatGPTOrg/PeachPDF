# A font with CFF outlines that names its glyphs goes into the PDF as a subset

Only a CID-keyed CFF font was cut down. Every other `.otf` went into the file whole, inside its OpenType wrapper: a page set in Source
Sans 3 took 208 KB, and one in Inter 234 KB, for a few dozen letters. The descendant was wrong too. ISO 32000-1, Table 126, gives a
font program with a `CFF ` table a `CIDFontType0`, and the file said `CIDFontType2`; poppler warned about "Mismatch between font type
and embedded font file". And a PDF/A-1 file with any such font was not PDF/A-1, because PDF 1.4 has no `/OpenType` font stream.

`CffSubsetter` now turns a font that names its glyphs into a CID-keyed one while it cuts it down: ROS (Adobe-Identity-0) first in the
Top DICT, the identity charset, one Font DICT that takes over the Private DICT, and an FDSelect that gives it to every glyph. The
strings the Top DICT still names stay, such as the notice; the glyph names, the Encoding, `UniqueID` and `XUID` go. The page's codes are
glyph indices and were before, so nothing in the content stream changes. The CFF table built from CFF2 outlines goes out bare as well.

**Two texts, one glyph.** Source Code Pro draws "²" and a "2" in the superscript form with one glyph. A CIDFontType2 tells the two apart
with a `/CIDToGIDMap`, which a CIDFontType0 does not have. The composite font now carries a CMap for this: every glyph index is the
code of itself, and each extra code stands for the CID of its glyph. `/Identity-H` stays wherever no glyph needs a second code. This
removed the trial export with which `CharacterMapInfo` asked in advance what the subset would be.

**What is still embedded whole**, as `/OpenType` under a CIDFontType0 without a map (a reader takes the CIDs of a font that is not
CID-keyed for glyph indices, 9.7.4.2): a font whose charstrings cannot be followed, one that composes an accented letter with
`endchar` (its parts are found by name, which a CID-keyed font does not have), and one whose `FontMatrix` and `head` table state
different ems. A CID-keyed font that cannot be cut down stays a CIDFontType2 with Identity, because its own CIDs are not the
glyph indices the page shows.

**Traps**

- The em. A bare table has no `head` table, so a font with 2048 units needs a `FontMatrix`. It is written where no dictionary of the font has one.
- The box. The table made from CFF2 outlines had no `FontBBox`, which the `head` table used to supply. Poppler takes from it how large the
  glyphs are, and puts large ones on whole pixels: without a box the letters of a heading moved by one.
- A charstring width that is not the one in `hmtx` is copied as it is, and the PDF states the `hmtx` one. veraPDF reports that (ISO
  19005-2, 6.2.11.5). No released font tried here has such a glyph; `HintingCffMatrix.otf`, made of random charstrings, does.

**Evidence.** One page with Latin, Serbian Latin and Cyrillic text, accents, ligatures, kerning and simulated bold and italic:

| Font | before | now |
|---|---|---|
| Source Sans 3 | 208,541 bytes | 18,484 |
| Source Code Pro | 96,038 | 14,846 |
| Inter (2048 units) | 233,730 | 18,237 |
| Inter Bold | 263,625 | 18,768 |

Poppler, MuPDF and pdf.js draw the old and the new page with the same pixels and read the same text from it. PDFium hints a font only
inside an OpenType wrapper (`CFX_Face` loads any other with `FT_LOAD_NO_HINTING`), so its anti-aliasing differs a little, by 2 to 3 % of
the ink, as it does for every other producer's `CIDFontType0C`. veraPDF 1.28.2 accepts the pages as PDF/A-2b, and now also as PDF/A-1b, which it refused before.

Tests: `CffFontEmbeddingTests`, `CffSubsetterFormatTests`, `Cff2ExportTests`, `ExportPublicApiTests`.

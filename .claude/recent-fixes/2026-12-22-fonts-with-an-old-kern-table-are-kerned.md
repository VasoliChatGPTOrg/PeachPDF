# A font that has its kerning only in the old `kern` table is kerned

The engine read kerning from `GPOS` alone, so a font without that table, or with one made for its marks only, was set with no kerning at all: Bitstream Vera, many
older TrueType fonts and the fonts that word processors embed. Browsers fall back to the `kern` table there. "AVATAR Toplo Večera" in Vera Sans at 24 pt was 261.9 pt
wide in the PDF and 249.2 pt in Chromium, and lines broke elsewhere.

- **`KernTable`** reads formats 0 (a sorted list of pairs) and 2 (classes) under both headers of the table, OpenType's and Apple's. The horizontal subtables add up; the
  vertical, cross-stream and variation ones are left out, and so are the minimum and override bits, which no shaper implements. The last subtable may state a wrong
  length, because fonts with more than 10,920 pairs cannot state the right one in 16 bits.
- **When it is used.** `GposPositioner.Apply` returns whether `GPOS` has a `kern` feature for the script of the run, be it an empty one or one that the settings turn off.
  Only without it does `KernTablePositioner` take the old table. The scripts of the Universal Shaping Engine, Khmer, Thai and Lao are left out as in browsers.
- **Which glyph gets the value.** The table names a pair as it stands on the page, so in a run that is reversed for display at the end the left glyph is the later one.
  The whole value goes on the advance of the left glyph, where the measuring of text already looks for it.
- **Pairs of a `GPOS` lookup.** `ApplyPairAdjustment` took the next glyph for the second of a pair whatever the flag of the lookup said, so an accent between two letters
  ended their kerning ("T́o" with a decomposed accent) even where the font ignores marks. It now goes by the flag and the mark filtering set, passes over the invisible
  characters that leave the run at the end, and finishes a pair that has values for its second glyph with both glyphs, as the specification has it.

**Traps.** `Span[5]` on a header that is cut off throws an `IndexOutOfRangeException` where the reader expects an `ArgumentOutOfRangeException`: `KernTable` reads whole
16-bit numbers for that reason. `GposTable.FindScript` takes the first script of a table for text of a script the table does not have, and the question whether it kerns
goes the same way.

**Evidence.** Eight texts (Latin, Serbian in both alphabets, Greek, accents, ligatures) in some 110 fonts against HarfBuzz 15: the four Vera fonts now place every glyph
where HarfBuzz does, and no text that agreed before differs now. Three lines in Vera Sans, one of them justified and one with `font-kerning: none`, end within 0.1 pt of
where Chromium's PDF ends them; poppler and PDFium draw them alike.

Tests: `KernTableTests`, `KernTableShapingTests`, `GposPairTests`.

# SVG text is placed by what is painted

Three defects in the placing of ordinary SVG text, all of which show in charts and diagrams:

- **`text-anchor` was not inherited.** It counted only on the element that begins a chunk, so `<g text-anchor="middle">` around the labels of an axis, the most common way to write it, did nothing, and
  neither did the anchor of a `<text>` whose lines are `<tspan x="…">`. It is a property like `direction` now, in `InheritedPaint` and in `css-properties.json`, with `initial` and animation.
- **The places of the characters were those of single letters.** Each was measured on its own, and then several were painted in one string, with the kerning and the ligatures of the font. A label was as
  wide as its letters apart and as narrow as its string, so the anchor was off by the difference (up to 9 pt), and so was the next `<tspan>`. `MeasureUnits` adds to every character what the font does between
  it and the next one, when the two are painted in one string (`AreSetTogether`).
- **Every line written as a `<tspan x dy>` of its own began with a space.** Of the white space between two tags the last character was kept, which is in front of the text of the next line. Now it is the
  first one, at the end of the line before (CSS Text 3 §4.1.1).

The anchoring moved behind the reordering (`AnchorChunks`), because the extent of a chunk is that of its characters in visual order, and what a `dx` moves is taken out while the characters change
places (`GlyphInfo.InlineShift`). Every chunk is reordered on its own, also under `sideways-lr`, and the start of one whose `direction` is `rtl` is its right end.

**Traps.** A batch in `PaintGlyphs` goes on as long as each glyph stands where the one before it ends (`StandsNextTo`), not as long as it has no attributes: after the reordering the attributes are on
other glyphs. A change to what is painted together has to be made in `AreSetTogether` too, or the places drift from the glyphs again.

**Evidence.** 36 cases of anchored, positioned, stretched and mixed text in FreeSerif and Liberation Sans against Chromium 158: within 0.1 pt, but for joined Arabic in a `textLength`, where only the unjoined letters are moved
apart here, a soft hyphen inside a word, which has a glyph here, the height of letters in two sizes (0.5 pt), and two pairs of Liberation Sans that Chromium does not kern (under 2 pt): the ones at the end of `1711` in a label from
right to left, and a space after Hebrew with the `A` after it, because it gives the space the script of the text before. The showcase of Arabic in SVG had `text-anchor="end"` with `direction="rtl"` for text that ends at the right; that is its start.

Tests: `SvgTextAnchorTests`, `SvgTextKerningTests`, `SvgTextWhitespaceTests`, `SvgTextLengthTests.TextFromRightToLeft_HasItsGapsBetweenItsLetters`. `SvgTreeBuilderTests` expected the kept space at
the beginning of a `<tspan>` in four tests; it is at the end of the text before it.

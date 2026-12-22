# Marks stay on their letters

Compared with HarfBuzz, marks were drawn in the wrong place in five cases. All of them showed in ordinary fonts (DejaVu Sans Mono, Liberation, FreeSans, Inter):

- **The second mark of a letter.** `ApplyMarkToBase` and `ApplyMarkToLigature` looked for the letter with the flag of the lookup. A lookup without the flag to ignore
  marks therefore took the first mark for the base of the second, found no anchor there, and left the second mark at the pen, after the letter: "x̣̂", "р̄́". The letter
  is now the nearest glyph before the mark that is no mark, whatever the flag says (`AttachedMarks.FindBase`), which is what HarfBuzz does.
- **A lookup that comes after the marks.** The offset of a mark counts from the pen, and it is worked out when the mark is attached. Kerning, a single adjustment or a
  cursive attachment that came later moved the pen, or the letter, and not the mark. `AttachedMarks.Follow` now moves the marks along; every place that changes an advance
  or an offset calls it. DejaVu Sans Mono takes the width from its marks with a lookup of its own after the one that places them.
- **The width of an attached mark.** `ZeroMarkAdvances` passed over the attached marks, so fonts with one width for all glyphs kept a whole empty cell for each: a
  vocalized Arabic word in DejaVu Sans Mono was 1.75 times as wide as it should be.
- **A placement in a run that is reversed for display.** The mirroring turned the sign of an offset round. A font that kerns by placement (Aref Ruqaa) moved
  letters to the wrong side; the pen is mirrored, an offset is not.
- **A mark without an anchor in such a run** was drawn one width to the right of its letter.

**Traps.** A new lookup that changes `XOffset`, `YOffset` or `XAdvanceDelta` has to call `AttachedMarks.Follow` with the change. A mark that a pair passes over and that has
no anchor is still drawn at the pen, not over its letter, unless it has a width that `ZeroMarkAdvances` takes away: that is what HarfBuzz does too.

**Evidence.** Letters with two or three marks and vocalized Arabic and Hebrew in 105 fonts against HarfBuzz: 199 texts placed alike before, 405 after. The rest differ because HarfBuzz
composes a letter and its accent into one glyph where the font has it, or puts marks in another order first, and in the Japanese fonts without any anchors, where it
places the marks by their outlines. 144 joined Arabic words in seven fonts agree completely.

Tests: `MarkPlacementTests` and `KernTableShapingTests.AMarkWithAnAnchor_StaysOverTheLetterThatTheOldTableKerns`.

# Reading the text of a page puts no space after an accent

`PdfPageSource.GetText` read "ка́ко" as "ка́ ко" when the accent is a glyph of its own, which has no advance and is drawn back over its letter. The reader took the place where the accent ends for
the end of the text so far, so the rest of the letter's width was a gap, and wide enough for a space. With letter spacing the accent stood so far back that it even began a new line. A search did
not find such a word.

- A glyph that stands for combining marks only, and ends before the letter does, leaves the end of the text where the letter has it.
- It may stand as far back as a wide letter begins (1.5 em), and the spacing that follows the letter does not count for it.

**Evidence.** Text that the engine writes with accents of their own, with and without letter spacing, reads back as it was written.

Tests: `PdfTextExtractionTests`.

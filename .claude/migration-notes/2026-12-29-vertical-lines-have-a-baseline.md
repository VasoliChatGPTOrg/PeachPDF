# Text in a vertical line is on the baseline of the line

**Before:** in `writing-mode: vertical-rl` and the other vertical modes each word was against the block-start edge of its line.

**Now:** the content of a line is on its central baseline, or on the alphabetic one where all text lies on its side. Text moves by half of what `line-height` has more
than the font, smaller text is centered on the column, and `vertical-align` moves text across it. An absolutely positioned box with no offsets starts at the edge of
the line and not of the word beside it. Upright characters are drawn in the font's `vert` forms.

**Checked:** `VerticalLineBaselineTests`, `TextOrientationIntegrationTests`, and printed pages of all vertical modes. Tests that had read the edge of a line from its
words (`MulticolWritingModeIntegrationTests`, `VerticalAtomicInlineTests`, `VerticalAbsoluteStaticPositionTests`, `VerticalWritingModeLayoutIntegrationTests`, `PositionedLayoutCoverageTests`) now read
it from the box or add the leading. To get the forms for horizontal text back: `font-feature-settings: 'vert' 0`.

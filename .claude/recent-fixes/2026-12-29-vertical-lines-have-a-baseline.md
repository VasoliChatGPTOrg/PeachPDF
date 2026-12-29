# A line of vertical text has a baseline

Three defects of one page of Japanese text set in columns.

**Ideographs were gone.** A free CJK font that many Linux systems have (WenQuanYi Zen Hei) has a `vmtx` table with a zero advance for 29415 of its 44579 glyphs. All
characters of a column fell in one place, each clipped to a cell of no height. `GlyphIndexToVerticalAdvance` now takes one em for a glyph that has a width and no
height.

**Everything hung on the block-start edge.** `CreateVerticalLineBoxes` put each word there, so smaller text, a fallback font and the `line-height` were all to one
side, and `vertical-align` made the line thicker without moving anything. `AlignVerticalLine` moves the words once the line is filled, onto the central baseline
(CSS Writing Modes 4 section 4.2), or the alphabetic one for `text-orientation: sideways` and the `sideways-*` modes. `LineBoxContributionOf` measures from the
same baseline, so the line is sized for where its content goes. A line's edges are no longer its words' edges: `CssLineBox.VerticalLineEdges` gives them, to the
column fragmenter and to the static position of absolute boxes.

**Punctuation stood in the wrong corner.** An upright character is now shaped with `vert`. The feature lists are kept per source list, because the shaper compares
them by reference.

# `vertical-align` of text by its line-height box, and of generated content

`top`, `bottom`, `text-top` and `text-bottom` aligned the letters of an inline; CSS 2.1 section 10.8.1 aligns the box as high as its `line-height`. The extents of an inline aligned to an edge of the line, with what is in it,
are now held for themselves (`CssLineBox.EdgeAlignedText`): they do not join the line's extent about the baseline, the line only grows until it holds them, and the inline is placed by its own baseline.

The value was read only from boxes with an element. A `::before`, `::after` or `::first-letter` has none, so its value was passed over in the walk up from the text and every such box stood on the baseline
(`CssLayoutEngine.HasStyleOfItsOwn`).

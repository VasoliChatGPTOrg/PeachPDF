# What content adds to the width and the line of a box

- `GetMinMaxSumWords` carried the unbreakable run in five `ref` parameters and added the padding of an inline box to every line in it (twice at a `<br>`) and its
  margins to none. `UnbreakableRun` holds the run; inline boxes put their edges into it where they begin and end (`OpenInline`, `CloseInline`), and only the decoration of
  the box that owns the line is added to each line.
- Every `inline-flex` is measured on its own. A flex row walked flat dropped the space before the text after it.
- `LeftMarginOfContribution`/`RightMarginOfContribution`: the walk used the margins laid out with, so `margin: 0 auto` contributed half of the free room of the widest
  possible box, and a percentage one a part of it.
- A picture with a `width` and a percentage `max-width` forced its `width` as the minimum although `ContributionOfAPercentageSizedElement` had said 0.
- Floats: `RowOfFloats` adds the width of a formatting context, columns, a block picture or inline content to the floats it stands beside. Before, the box was as wide as the
  widest of them, and what should stand beside the float went below it.
- The flow reserved only the closing edges of the box that holds the word itself. The word is mostly in an anonymous box inside (`<code>word</code>`), so the padding of
  `code` ran over the edge of the line. `InlineEndsAfter` names what closes behind a word; `WidthGluedAfterBox` ends with it.
- `BeginTheBoxesAroundOnTheLine` is what a wrapped word did for the boxes it begins, now for an atomic box too. With `box-decoration-break: clone` the opening edge was added
  twice there.
- A word that goes on in another element is hyphenated also at the start of a line, when the two together do not fit.
- Baselines: `LastOwnLineBaselineOf` skips a table, takes the bottom margin edge of a block that scrolls or hides its overflow, and the first item of a flex or grid
  container, each as Chromium.
- Not taken over from Chromium: a trailing `letter-spacing` counts in its widths, a closing padding behind a space hangs over the end of the line, and no room is reserved
  for the closing edge of a cloned box.

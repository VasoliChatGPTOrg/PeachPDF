# Widths as wide as the content, and inline edges at the end of a line

## Before

- A table column, a float or a flex or grid item with several padded `code`, `kbd` or similar elements was wider than its widest word, and one with margins on inline
  elements narrower.
- One that holds an element with `margin: 0 auto` and a `width`, or an `hr` with a `width`, took all the width there was.
- A picture with `width` and `max-width: 100%` did not become narrower in a table cell or a flex or grid item and pushed what stands beside it away.
- In a float or an item that holds a float and, beside it, a table, a box with a hidden overflow or text, the latter went below the float.
- The closing padding of an inline element at the end of a line ran over the edge of the block.
- An `inline-block` with a table or a scrolling block in it stood on the text of that block.

## Now

- The widths, the places where lines end and the baselines are those of browsers.
- Lines of text with padded inline elements can end a word earlier than before, and table columns can have other widths.

## Checked

49 cases in `ContentWidthContributionsTests`, `InlineEdgesAtLineEndsTests`, `BlocksBesideFloatsWidthTests` and `BaselinesThroughBlocksTests`, most of them measured in Chromium. The
differences that were left on purpose are in the recent-fixes note of the same date.

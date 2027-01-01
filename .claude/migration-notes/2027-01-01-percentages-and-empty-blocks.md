# Percentages refer to the right box, and the margins of empty blocks collapse

**Before:** `margin-top: 10%` on the first child of a `section`, `div` or `body` was lost. `padding` in percent in a table cell did not move its text and could widen the table past its container; in a grid item, or an absolutely positioned box, it was of the block the box is written in. A `table-layout: fixed` cell with a percentage and padding was too narrow (#2398). `width: calc(10% + 6pt)` narrowed a float or inline-block around it. `max-width` below the longest word did not hold an `inline-block`, `inline-flex` or `inline-grid`, and `min-width` did not hold an `inline-grid`. The margins of an empty block at the start of a box, or of one with `height: 0`, were added to those after it. A list mark stood beside the text of an item with padding, over a float beside it. A fixed box without offsets was at the top left of the page. An absolutely positioned box without offsets in vertical text was at the wrong side.

**Now:** each of these is as CSS 2.1, css-sizing-3 and css-grid-1 say. Books that state chapter title margins in percent get that space, and the text after it moves down.

**Checked:** `PercentageBasisTests`, `EmptyBlockMarginTests`, `ListMarkPlaceTests` and `FixedStaticPositionTests`, with places measured in Chromium.

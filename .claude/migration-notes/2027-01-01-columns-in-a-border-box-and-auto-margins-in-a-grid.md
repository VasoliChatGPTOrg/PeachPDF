# Columns stay inside the padding of a border box, and `margin: 0 auto` centers a grid item

**Before:** with `box-sizing: border-box` the columns of a multi-column container were as wide as if it had no padding and no border, and reached over its right edge; a `height` counted the padding as room for lines. `max-height` did not limit the columns. The margin below the last paragraph of the columns was added below the container. A flex or grid item with `columns` was measured as if all its text were in one column, so it was too high and its columns were not balanced. `auto` margins of a grid item were ignored: it was stretched, or stood at the start. Flex and grid content larger than its container began at the start whatever `justify-content` and `align-content` said, and `safe` and `unsafe` were read only before `center`.

**Now:** each of these is as css-multicol-1, css-sizing-3, css-grid-1 and css-align-3 say. Text in such columns breaks at other words, and what follows the columns can stand up to the height of that margin higher.

**Checked:** `MulticolContentBoxTests`, `GridAutoMarginTests`, `OverflowAlignmentTests` and `PercentageBasisTests`, with places measured in Chromium.

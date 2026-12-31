# Flex and grid rows with tables and code over pages; `vertical-align` on a block

**Before:** in a flex row the column of a `pre`, of `nowrap` text or of a table with a caption was too narrow, and its content ran over the column beside it. What stood below a flex or grid row whose table went over a page
was printed over the last rows of the table, or a gap was left above it. A heading before a row longer than a page stayed alone at the foot. A table whose header or first row had no room began on the next page while the
rest of its row stayed. The first margin in an item that begins a page was lost, and the last margin in a cell or a formatting context was carried over the foot. `vertical-align` on a paragraph, caption, list item, float or
flex item moved its text off its line.

**Now:** the columns are as wide as their longest line, what follows stands below the table, the heading and the row go on together, the margins are kept at the top and end at the foot. `vertical-align` on a block does nothing.

**Checked:** `RowsOfItemsOverPagesTests` and `VerticalAlignOfABlockTests`; of 200 random documents with flex and grid rows, 23 of which Chromium scales down, 149 have every word where Chromium prints it (113 before).

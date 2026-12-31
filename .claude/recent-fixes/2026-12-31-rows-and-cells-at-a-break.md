# Rows and cells of a table at the foot of a page or a column

Comparing the pages with Chromium's as pictures, and not only word by word, showed what a list of words cannot: backgrounds, lines and boxes of cells at a break.

A row stays whole when one of its cells has no room for what it begins with (`BelongsWholeOnTheNextPage`): a picture, a line, a paragraph that `orphans` and `widows` send on, a nested table. Before, that
cell stood empty beside the text of the others. The token of the cell says it (`CssBox.HasNoRoomForItsBeginning`); whether the rest of a paragraph is one line is measured where it stops, before the
rest is laid out (`HasOneLineLeft`).

Cells that began on an earlier page ended at their own text, not at the row's bottom, so colours beside each other ended at different heights. And a cell whose last line reached over the foot by a
fraction of a point lost its box on the next page: its own bounds covered that strip, and the emitter drew them in place of the continuation that layout had stated.

In columns, three more. The records inside a table, a flex row or a grid that goes on in the next column kept the page they had been worked out for (`RestatedInTheNextColumn` went down block tokens
only), so a picture without room in its cell skipped a column. A finished cell has no box in the column being filled, so its continuation was stated at the x of the column before
(`_leftOfFinishedCells`). And the spacing above the first row was added again in every column, but not to the text that goes on there.

`GetGridLineX` took the edge of any cell beside a line, also of one that spans over it, and `InsertSpacingBoxesForSpan` gave no placeholder to a row with fewer cells than columns before the span: the row
that ends the span then did not take its height. The lines of a header or footer group are painted after the whole table, with the table's own.

Checked against Chromium as pictures at 48 dpi: random long tables with coloured cells 88 of 100 alike (65 before), in columns 48 of 60 (7 before). The rest is the rounding of heights, and the
rows Chromium moves whole when only the padding below a cell has no room.

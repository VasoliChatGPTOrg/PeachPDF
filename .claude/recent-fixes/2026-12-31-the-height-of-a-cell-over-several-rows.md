# The height of a cell over several rows is shared among them

A cell that spans rows and is higher than they are together left all of the difference to the row it ends with, so the rows beside a long note were as narrow as their text and the last one took the rest.
CSS 2.1 section 17.5.3 leaves the rows open, and browsers agree on them: the rows (after the first) in which another span begins, else the rows with content by their height, those that state a height only
where all do, and the last row where all are empty.

`ShareTheHeightOfSpanningCells` works after the row that ends the span has been placed. Its bottom does not change, so nothing below it moves; rows and cells in between are moved, and content by its share of
what the cell gained. Rows of a page before are left out: what was laid out there stays.

`TryComputeRowHeightRedistribution`, for a table that states a height, gives nothing to rows that state one while there is another.

Against Chromium, as pictures: 26 of 60 random tables with spans alike before, 56 after; four sets together 231 of 240. The rest are tables with a stated height whose header or footer has a span, which Chromium
makes higher than stated.

# Table rows that go on over a page

Four things about a row whose cells do not end on the same page (`RowsThatGoOnTests`):

- A cell that ended on a later page than it began on kept the height of its text there, so its borders stopped beside the longer cells. It now gets the bottom of the row, or the foot of the page where the row
  stops at one (`RowAtTheFoot`); so do the empty continuations of cells that ended before.
- A cell with two forced breaks is laid out over all its pages in one pass, and counted as finished on the next one. The row then ended with the cell still going on, and what followed the table was printed
  over the rest of that cell. The row ends below finished cells as well.
- The content of a shorter cell was centred in the piece of the row on its first page. Browsers begin it at the top, since `middle` and `bottom` would be of a height no reader sees.
- `WithMovedBoxesFromTheirStart` (a page that is filled again for its notes) did not know the record of a flex column: a paragraph that had moved to the page whole was resumed at its last line, over its first.

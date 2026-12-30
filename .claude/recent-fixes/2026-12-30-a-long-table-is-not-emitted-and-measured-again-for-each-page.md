# A long table is not emitted and measured again for each page

A table of 320 rows on 160 pages took 12 s, one with `rowspan` on 180 pages 29 s: the time grew with the square and the cube of the pages.

- Aligning a cell moves its runs of text. The `Location` of an inline box is no place on a page, it is 0, and a move of it opened every page from the first one
  again. `OnBlockAxisRelocated` leaves inline boxes to the notice their rectangles and words give (`OwnGeometryTop`).
- Every pass over a table that goes on worked its column widths out again, which measures every cell. They are now in `TableSetup.Columns` and are taken over
  while the room is the same.

The same tables take 1.2 s and 2.5 s. `CatchUpSlotEmits` counts the pages that are emitted again.

# Rows beside a `rowspan` cell that goes on

- A `rowspan` cell longer than the page stopped the row that holds it, so the rows it spans waited for the page on which the cell ended, and the room beside it stayed empty. The row counts as stopped only
  for the cells that end in it now (`GoesOnBeside`). The cell stays open in the cursor (`TableRowCursor.RecordUnfinishedSpan`) with its break token, and the rows after go on beside it.
- When the page ends, before a row or inside one, the token of that break carries the open cells as well. `LayoutBodyRow` lays them out first on the next page (`ResumeTheOpenSpan`), for the row it
  re-enters. They are taken from the cursor and not from the `CssSpacingBox` in the row, so that a cell in the last column is found too.
- A row taken back (`Retract`) takes the open cells it added with it.
- The last row of a page ends with the open cell beside it (`StretchRow`), or its line would stand in the middle of the cell.
- Only for pages and horizontal text (`LeavesSpansOpen`): in the columns of a multi-column container the rows still wait.

Tests: `RowsThatGoOnTests.TheRowsBesideACellThatGoesOn_StayBesideIt`.

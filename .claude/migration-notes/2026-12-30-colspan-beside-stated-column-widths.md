# Colspan beside stated column widths

**Before:** a cell with `colspan` over columns with and without a stated width made the ones without too wide, or, when its first column had a width, not wide enough.

**Now:** the stated widths count towards the cell's room, and only what is missing goes to the other columns.

**Checked:** `TableColspanColumnSizingTests`, and the column widths of 23 tables against Chromium.

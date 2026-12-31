# One division of a table's room among its columns

The widths of the columns of a `table-layout: auto` table came out of a row of steps (stated widths, missing widths, shrink a point at a time, clip, spread, enforce minimums) that corrected one another, and
a table in a float or a flex item was measured by a second set of rules. `CssLayoutEngineTable.ColumnWidths.cs` replaces both for horizontal and vertical tables: `MeasureColumns` collects what each column
needs (least width, widest line or stated length, percentage), cells over several columns last and narrow spans first, and `Distribute` shares the room as css-tables-3 section 4.4.3 has it. The same
`Distribute` widens the columns under a spanning cell, and `WidestTable` over the same needs is the width of a table sized by its content.

A collapsed column takes part once, so that the table is as wide as with it, and its room is then offered to the visible ones until none of their lines breaks. A cell over it and others counts for the visible
ones only.

A cell's `min-width` and `max-width` are widths of its content, so its padding is added. A `max-width` limits what the content asks for and not the column of a table that states a width: the test
`TableCell_MaxWidth_CapsColumnWidth` had such a table, which a browser fills, and now has one without a width.

Against Chromium, random tables with every cell within 1.2pt: 27 of 60 before and 60 after without spans; with spans, limits, captions, in floats, flex items and cells 62 to 74 of 80. What is left is mostly
collapsed borders in boxes sized by their content, measured whole where Chromium counts halves (up to 4pt). Closes #2396, #2397, #2399 and #2416.

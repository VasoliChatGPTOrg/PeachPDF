# Table columns are divided as in browsers

**Before:** a table with percentage columns could be wider than its `width`; columns that all state a length and have no room shrank by the same amount; a table in a float or flex item was as wide as its widest
row; a spanning cell's stated width left out the spacing between its columns; a cell's `max-width` capped its column also where the table states a width.

**Now:** percentages are met first, then lengths, then the other columns, in proportion to what each still needs; a table sized by its content is the sum of its columns' widest cells; a cell's `max-width` limits
only what its content asks for.

**Checked:** 60 random tables without spans against Chromium: every cell within 1.2pt in 60, 27 before. 240 with spans and limits: 207.

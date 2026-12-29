# Tables in multi-column boxes break between rows

**Before:** a table in columns was cut wherever a column ended, its header and footer were not reliably repeated, and `break-*` on rows had no effect at a column's foot.

**Now:** whole rows go to the next column, with the repeated header and footer in each, and `break-inside: avoid`, `break-before: column` and the like on rows are honored. A document with such tables can have other page and column breaks.

**Checked:** `MulticolTableRowsTests`, `TableRowBreakInsideAvoidTests`.

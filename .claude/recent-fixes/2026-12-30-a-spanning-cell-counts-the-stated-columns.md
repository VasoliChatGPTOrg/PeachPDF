# A spanning cell counts the columns with a stated width

`GetColumnsMinMaxWidthByContent(onlyNans: true)` measures the columns that have no width yet. A spanning cell was looked at only when its first column was one of
them, and then the columns with a width counted as zero: a `colspan="3"` source line under one automatic and two 70px columns made the automatic one as wide as the
line. `SpreadSpannedWidth` now takes the stated widths off what the cell needs and shares the rest among the columns without one, and the cell is looked at when any
column it covers has none.

The minimum width of a spanning cell had two more rules of its own. `EnforceMinimumSize` compared it with the minimum widths of its columns and not with the widths they
had got, and `GetColumnMinWidths` gave the whole shortfall to the last column. Both now use `HoldTheSpanningCells`: what the columns have together is compared with
the cell, and what is missing goes to the columns without a stated width, or to all of them when each has one, in proportion to their widths.

A percentage column and a table with a width of its own that a `nowrap` cell does not fit into are still divided differently from a browser (23 and 195 px against 44 and
174).

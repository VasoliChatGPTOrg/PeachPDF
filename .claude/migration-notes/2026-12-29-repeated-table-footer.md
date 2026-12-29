# The repeated footer of a table is directly under its rows

**Before:** a repeated `<tfoot>` stood at the foot of the page, apart from the last row when the next one did not fit; the bottom line of a table with collapsed borders was cut there, and a table that ended exactly at the foot could be followed by an empty page.

**Now:** the footer is under the last row of the page, and the line below it has room. Where it had none, one row more goes to the next page.

**Checked:** `TableFooterUnderTheRowsTests`.

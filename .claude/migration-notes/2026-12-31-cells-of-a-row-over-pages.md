# The content of a shorter cell in a row over several pages begins at the top

**Before:** in a table row that goes on over the foot of a page, `vertical-align: middle` (the default of `td` and `th`) centred a shorter cell in the part of the row on its first page, and `bottom` put it at the foot. The borders of a cell that ended on a later page stopped at the end of its text.

**Now:** its content begins at the top of the cell, and its borders and background go on as far as the row. A row that ends on its page is aligned as before.

**Checked:** `RowsThatGoOnTests`; the same pages printed by Chromium.

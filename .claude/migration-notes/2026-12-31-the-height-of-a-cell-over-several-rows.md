# The height of a cell over several rows is shared among them

**Before:** the height that a `rowspan` cell needs beyond its rows went to the last of them. A table's stated `height` was shared among all rows, also those that state a height.

**Now:** it is shared as in browsers, among the rows with content in proportion to their height; rows that state a `height` keep it while there is another row to take it.

**Checked:** 240 random tables against Chromium, as pictures: 231 alike.

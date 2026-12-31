# Boxes sized to their content are narrower around a child that states its width

**Before:** a float, an `inline-block`, an absolutely placed box, a flex item or a table cell without a width was as wide as its child's `width` plus the child's padding and border, also with `box-sizing: border-box` and for a table. It was also at least as wide as the longest word in the child.

**Now:** with `box-sizing: border-box`, and for a table, the stated width is the whole width of the child. A word that is wider than the child runs over its edge. The `min-width` of a table cell counts when the columns share the width of the table.

**Checked:** 70 samples and 400 random tables against Chromium.

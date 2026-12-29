# Balanced columns keep the first and last lines of a paragraph together

**Before:** where columns are balanced, one line of a paragraph could stand alone at the foot or head of a column; the columns before a `column-span: all` box were not balanced on a page they went on to; a paragraph whose last line just fitted a column was moved to the next one.

**Now:** `orphans` and `widows` are kept where a higher column allows it, the columns before a spanning box are balanced on every page, and such a paragraph stays. Columns can end at other lines.

**Checked:** `MulticolLinesTogetherTests`.

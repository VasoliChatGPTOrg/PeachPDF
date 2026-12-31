# Last lines of a paragraph in the next column

**Before:** with `column-fill: auto`, and in columns that go on over several pages, a paragraph could end with one line at the top of the next column or page. A frame around a paragraph that went to the next column left an empty strip behind. With `column-fill: auto` the columns before a `column-span: all` box were not balanced.

**Now:** as many lines as `widows` asks for stay together (two by default), so a column can end a line earlier. The frame goes with the paragraph, and the columns before a spanning box are balanced.

**Checked:** `WidowsBetweenColumnsTests`; the same pages printed by Chromium.

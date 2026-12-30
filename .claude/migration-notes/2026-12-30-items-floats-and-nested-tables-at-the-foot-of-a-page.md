# Items, floats and nested tables at the foot of a page

**Before:** an inline-block with lines of its own was cut at the foot of a page, and lines of it were lost. A paragraph of a flex or grid item that went to the next page kept the blank foot of the page before between its lines, and the text after the container was printed over it. A float among text was moved whole or cut. In a cell of a table with a repeated header, a float or a table with a header of its own went on under that header, and the text after it was printed twice.

**Now:** an inline-block that fits a page goes there whole. A flex or grid container goes on with its first item when nothing of it is left on the page. A float goes on page by page, with at least `orphans` lines on the first. In a cell, floats and nested tables go on between the repeated header and footer of the table around them.

**Checked:** `ItemsAtTheFootOfAPageTests`, `InlineBlockForcedBreakTests`, `BlocksInARowUnderARepeatedHeaderTests`.

# Table captions at the foot of a page

**Before:** a caption that did not fit at the foot of a page was not drawn, or the first row stood on the next page without it. Inline-blocks, percentage widths and ruby in a caption were measured against the table before it had a width.

**Now:** a table without room for its caption, its header and its first row begins on the next page, with the headings kept with it. A caption below the rows goes to the next page when it has no room. The content of a caption is measured against the caption.

**Checked:** `TableCaptionPlacementTests`.

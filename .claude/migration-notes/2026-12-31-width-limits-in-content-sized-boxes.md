# Width limits of a child count in boxes sized to their content

**Before:** a float, inline-block, table column, flex or grid item around a box with `max-width` was as wide as that box's text without the limit, and `min-width` did not widen it. The narrowest width of a table column left out the side margins of the blocks in it. In a grid, a percentage width was of the area less the item's margins, border and padding; an item larger than its area always stood at its start; a padded item that was not stretched was too wide by its padding.

**Now:** the limits and margins count as css-sizing-3 section 5 says, percentages are of the grid area, and `center` and `end` move a larger item out over the edges of its area unless the alignment is `safe`. Tables and figures that hold a limited box get narrower.

**Checked:** `PictureAndSmallBoxGeometryTests.ContributedWidths` and `.GridItems` against Chromium.

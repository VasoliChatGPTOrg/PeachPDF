# The last line goes on with the edge of its box

A box with a border or a background whose last line just fitted the page left its bottom padding and border on the next page, a strip with nothing in it. `CssLayoutEngine.BreakBeforeALastLineWithoutItsEdge` asks, once the flow of a block has placed everything, whether the visible edges below its last line fit too. If they do not, it takes the break before that line; the widows rewind then brings the lines that must go with it. The edges of all boxes that end with the block count, up to a table cell, a box with a height of its own, a float or an item of a flexbox or grid.

A flexbox and a grid write the height of an item into the item before its final layout. `HeightBeforeItemPin` tells whether the author gave one, and an item stretched below its own text by a longer neighbour has no edge at its text.

The rewind showed two older faults of a flex row over pages of different widths. The bottom of an item was taken from its letters, so a line higher than they are was cut short. And a pass laid out again from the same token added the growth of the row to the container a second time.

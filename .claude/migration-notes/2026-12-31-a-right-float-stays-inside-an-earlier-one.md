# Right floats beside earlier ones, and tables a little wider than their block

**Before:** a `float: right` box could stand to the right of an earlier `float: right` box that was still beside it, in room left by a float above. A table without a `width` could be a few points wider than the block it is in, or go below a float it has room beside.

**Now:** the box goes to the left of the earlier one, or below it when there is no room (CSS 2.1 section 9.5.1 rule 2). The table is as wide as its block and breaks a line.

**Checked:** Chromium prints the 14 + 13 samples the same, but for one line whose words miss the room by less than a tenth of a point.

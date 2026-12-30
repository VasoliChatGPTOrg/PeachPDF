# An unbreakable block that would be broken again is not moved

A `break-inside: avoid` block that fits no page is relaxed by moving it to the next page, where more of it is together. The move was also made where it gains
nothing: a block already at the top of a page went to the next and left a blank page (it straddles there as well, and only the latch per pass stopped it), and
a block with its margin on one page and its first line at the top of the next was moved by that margin, after its lines had been broken over the pages. The line
at the foot then reached over it and was printed twice.

In a row of a table that repeats its header or footer every page is filled by a pass of its own. There the epilogue came after the last of them, on the wrong page
for laying the block out again, and what had been laid out for three pages was moved by the distance to the second. `LayoutBlockChildren` now ends the pass before
such a block (and the run chained to it) where it first breaks.

`MovingItDoesNotHelp` declines both. It is asked for `avoid` alone: monolithic content is moved only where it fits.

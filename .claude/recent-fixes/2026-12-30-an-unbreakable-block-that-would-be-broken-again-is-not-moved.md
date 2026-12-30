# An unbreakable block that would be broken again is not moved

A `break-inside: avoid` block that fits no page is relaxed by moving it to the next page, where more of it is together. The move was also made where it gains
nothing: a block already at the top of a page went to the next and left a blank page (it straddles there as well, and only the latch per pass stopped it), and
a block with its margin on one page and its first line at the top of the next was moved by that margin, after its lines had been broken over the pages. The line
at the foot then reached over it and was printed twice.

`MovingItDoesNotHelp` declines both. It is asked for `avoid` alone: monolithic content is moved only where it fits.

# Unbreakable blocks longer than a page

**Before:** a `break-inside: avoid` block that is longer than a page and begins at the top of one was moved to the next page, so a blank page (or one with its margin only) stood before it. In some documents a line of it was printed on two pages. In a table with a repeated header or footer such a block, or a nested table, that went over three pages had gaps between its lines and lines under the footer.

**Now:** it begins where it is and is broken at the page foot. One in the middle of a page still goes to the next first.

**Checked:** `UnbreakableBlockLongerThanAPageTests`.

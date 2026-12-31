# Rows, lines and headings at the foot of a page

**Before:** the last row of a table stood on a page whose foot had no room for the bottom border of the table or of the box around it, and an empty strip of the frame followed on the next page. A table was
moved whole when only blank `border-spacing` reached over the foot. `break-inside: avoid` on the first row of a table did nothing. A heading before a paragraph that begins with `<br>` was left alone at the
foot, and a heading at the top of a page before a block that hardly fits left that page empty. A `sub` at the foot was printed on both pages. An unordered list in two ordered ones had circles.

**Now:** the last row goes to the next page with the frame, the spacing ends at the foot of the page, the first row takes the table with it, the headings stay with what follows them and no page is left empty. The list has squares, as in browsers.

**Checked:** `WhatEndsAtThePageFootTests`, `NestedListMarksTests`; 1,946 of 2,100 random documents have every word where Chromium prints it.

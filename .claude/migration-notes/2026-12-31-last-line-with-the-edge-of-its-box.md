# The last line of a box at the foot of a page

**Before:** where the text of a box with a border or a background just fitted the page, only its bottom edge went to the next page, as an empty strip.

**Now:** the last line goes to the next page with the edge, and as many lines before it as `widows` asks for (two by default). A box of one line goes whole. Pages can end two lines earlier than before.

**Checked:** `LastLineWithTheEdgeOfItsBoxTests`; the same pages printed by Chromium.

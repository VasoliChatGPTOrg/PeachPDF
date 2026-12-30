# First lines of grid and flex items at the foot of a page

**Before:** a paragraph that is (or begins) a grid or flex item could leave one line at the foot of a page, or go on without the text beside it.

**Now:** the grid row or flex line goes to the next page whole when the page has no room for the first `orphans` lines of one of its items, for a heading with the lines
after it, or for a picture an item begins with. Text can therefore start on a later page than before.

**Checked:** `FlexGridRowFirstLinesTests`, and 60 documents beside Chromium's pages.

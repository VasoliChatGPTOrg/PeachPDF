# Balanced columns are lower

**Before:** columns with `column-fill: balance` could be higher than their content needed, with the first column long and the last one short.

**Now:** they are as high as an even share of the lines, within a third of a line. Content after a multi-column container moves up accordingly.

**Checked:** `BalancedColumnsHeightTests`, against Chromium for 48 combinations of paragraphs, margins and columns (43 the same, 25 before).

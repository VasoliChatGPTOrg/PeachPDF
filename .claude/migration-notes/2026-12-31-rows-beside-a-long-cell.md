# Rows stand beside a `rowspan` cell longer than the page

**Before:** when a cell with `rowspan` went on over the foot of a page, the rows after its first began on the page on which it ended, and the page beside it stayed empty. A table that went to the next page after a float was printed over the float there.

**Now:** the rows go on beside the cell on the page where it begins. The table takes the room beside the float, or goes below it. Tables with such cells take fewer pages.

**Checked:** `RowsThatGoOnTests.TheRowsBesideACellThatGoesOn_StayBesideIt`, `BlocksBesideFloatsAcrossPagesTests.ATableThatGoesToThePageOfTheFloat`; the same pages printed by Chromium.

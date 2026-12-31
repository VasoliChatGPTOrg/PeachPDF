# Backgrounds and borders of table cells that go on

**Before:** the background and the borders of a cell longer than the page were drawn behind the repeated header and footer of its table, and could hide their text. The empty box of a shorter cell reached into the footnotes. In columns such a cell had closed borders at the break. Under a header with fewer cells than the table has columns a collapsed border was missing. A cell with a table in it could be narrower than that table.

**Now:** the box of the cell is between the header and the footer, and above the notes. Its borders are open at a column break as at a page break. The line under the header is as long as the row below it. A cell is as wide as the table in it, so the columns around a nested table can have other widths.

**Checked:** `CellsThatGoOnBetweenRepeatedGroupsTests`, `NestedTableWidthTests`; the same pages printed by Chromium.

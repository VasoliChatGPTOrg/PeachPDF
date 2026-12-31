# Flexboxes and grids in columns, and boxes that go on in the next column

**Before:** a flexbox or grid that went on from one column to the next lost text, printed it twice or over other text, and its columns were not balanced. The side borders and the background of a box that went on ended at its last line in the column. What followed a container with `column-fill: auto` stood right under its content.

**Now:** the rows go on as Chromium prints them, and such a box is drawn down to the foot of the column. What follows a container with `column-fill: auto` that has begun its second column is on the next page.

**Checked:** `FlexAndGridRowsOverColumnsTests`; the same pages printed by Chromium.

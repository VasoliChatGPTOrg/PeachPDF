# The line a table cell stands on

The baseline of a cell was that of the first line found in it, also of the line that wraps a `display: block` picture, and a table in it counted by its first cell. CSS 2.1 section 17.5.3 takes the first line
box or the first row of a table. `FirstOwnLineBaselineOf` now passes over a picture on a block of its own, except in a flex or grid container, whose first item gives the baseline either way, and asks a table for
its first row. A cell with blocks of a height but no line stands on the bottom of its content.

34 of 34 samples stand as Chromium has them on a screen. In print Chromium leaves `baseline` cells at the top of the row and still gives the row the height of the shifted ones; that is not copied.

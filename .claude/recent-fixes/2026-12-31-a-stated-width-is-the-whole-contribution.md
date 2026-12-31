# A stated width is all a box adds to one that is sized to its content

Three faults in the measure of a box that is sized to its content (`CssBox.GetMinMaxSumWords`), all with a child that states its width:

- With `box-sizing: border-box` the padding and border of the child were added to its width, although they are part of it. The same went for a table, which is a border box by default: a `<table width="150" border="3">` in a float or a cell made that too wide by its border.
- The longest word in the child counted as the least width of the outer box, also when the child is narrower than the word. The word runs over the edge of the child; it does not widen what is around it (css-sizing-3 section 5.1).
- A table with collapsed borders was measured with the declared borders of its cells, before the conflicts between them are resolved. `CssLayoutEngineTable.SettleCollapsedBordersBeforeMeasuring` now settles them before the measure, with the model the layout uses. The width of the table and that of the box around it are the same number, so the tolerance for the difference is gone.

And one in `MeasureCell`: the `min-width` of a cell is also the least of its greatest width (css-tables-3 section 4.1), which is what the columns share the room by.

Found by random tables and boxes compared with Chromium: tables whose columns all have the same widths went from 62 to 75 of 80, small samples of border boxes from 20 to 40 of 40, and of words wider than their box from 17 to 30 of 30.

Tests: `ContentWidthOfBorderBoxesTests`.

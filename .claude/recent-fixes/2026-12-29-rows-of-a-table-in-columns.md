# Rows of a table in columns

A table in a multi-column box was broken against the page grid: rows were sliced at a column's foot, copies of the header and footer were doubled, missing or below the table, and the text after it was in two columns.

- The row loop asks the column it fills (`ColumnOf`) instead of the pages. A row that reaches out, that avoids breaks or has a forced column break before it ends the pass *before* the row (`TableRowCursor.StopBefore`); `StopTheColumnBefore` goes back over the rows kept with it. A footer copy stands directly under the rows, since the height of the columns is known only when all are filled.
- `TableBreakToken` carries what the next pass and the columns engine need: the copies of the finished passes, the collapsed lines, and the first row without a place. Rows not reached yet hold the places of the measurement and must not count into the height of a column.
- `HasNoRowYet`: only the caption or header is here. The break falls before the table, or before the box that begins with it.
- A cell over several rows that began in an earlier column adds nothing to the height of the row that ends it. Its box there is a continuation shell; if it still has content, that is not aligned (alignment moves *all* its lines, also those of the column before).
- A `CssSpacingBox` is a child of the table as well as of its row, so a walk over the table's children finds it for rows that are elsewhere. `DeepestBottomOf` made the column as deep as the measurement placed it.
- A column draws the in-flow boxes its snapshot holds and no others. What the fill did not place was read live, and where the region of a column was deeper than the page, it had the first lines of the next page.
- A word that starts in the gap before a column belongs to the column before the gap.
- A cell that stops is as high as what it kept (`BottomOfTheStopped`): the inline boxes behind the break still hold the places of the measurement, which made the row deeper than the column and aligned the cells beside it there.
- The last row of a column is as deep as the content a cell spanning on has in it, so the footer is below that.

Not about tables, found by the same check:

- `AddBoxesNotReached` counts words as the flow does, so without the outside marker of a list item. Counted, an inline box right before the end of a column was taken for one behind it and drawn by no column.
- The height a balanced column needs for the lines that stay together (`HeightForItsFirstLines`) is that of the lines, not a number of line heights: a line with an annotation is higher, and such a paragraph had one line in each column.

600 random documents with tables in columns: words lost or doubled in 196 before and 0 after, overlapping words 844 and 3 (a word wider than its column), documents with a blank page 93 and 1.

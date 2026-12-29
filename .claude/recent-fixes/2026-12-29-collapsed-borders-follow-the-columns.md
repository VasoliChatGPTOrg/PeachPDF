# Collapsed borders follow the columns of the table and of the page

A `direction: rtl` table places its cells from the right, but its collapsed borders were resolved and drawn as if the first column were
the leftmost one: the row lines were empty (their end was left of their start), the outer right line was missing, and a border stood on
the wrong side of its cell. `_columnsRunFromTheRight` now names the sides, picks the edge a column line is read from and turns the ends of
a row line around. A tie between two columns goes to the lower column number in both directions, because columns are numbered in the order
of the cells. An rtl table in a vertical writing mode still has its columns from the top.

A table that goes on in the next column of a multi-column box has rows beside one another. Its lines were read from the first row alone and
ran from the last row's place back to it. The body rows are now taken by the column they are in (`RowRunsByColumn`), each run with its own
lines, and the line two runs share is drawn in both. The copies of a repeated header or footer read theirs from their own snapshot.

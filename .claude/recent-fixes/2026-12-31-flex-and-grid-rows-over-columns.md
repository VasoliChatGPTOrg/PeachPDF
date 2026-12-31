# Flex and grid rows that go on from column to column

Over pages the items of a flexbox or a grid keep the place and height they were measured at, one page being below the other. A column begins again at the top beside the one before it, so that geometry was wrong there: what followed an item was lost, doubled or over other text, and the columns, whose height counts every item, were not balanced.

`RowsOverColumns` keeps the distances between the rows when the container is measured and places the rest of the rows by them in the next column: an item that goes on has an automatic height again, the rows below stand under it, and items that ended earlier get an empty box (`RecordContinuationShell`). The distances are stated in full on every attempt, never moved by a difference, because a column fill is repeated until the columns are even. A row that has not begun is placed in the next column by the container itself, not by the page grid's `LineRelocation`.

Two more rules came with it. A box that goes on fills its column (css-break-3 section 5.3), stated in `FragmentEmitter.EndContinuingBoxesAtTheFoot` after the fill, because only then is it known where balanced columns end. And a container with `column-fill: auto` that has begun a second column is as high as the page has room for.

Of 600 random documents with framed blocks, flexboxes, grids and floats in columns, 31 lost or doubled text before and 6 after (floats longer than a column); overlapping words went from 2213 to 25.

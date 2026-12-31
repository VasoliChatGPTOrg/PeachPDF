# The width of a table for a box sized to its content

A content-sized box (`CssBox.GetMinMaxSumWords`) took a table inside it for as wide as its widest row. The columns of a table are as wide as their widest cells, which can be in different rows, so the table
is wider than any of them, and it stood over the text of the next cell. `CssLayoutEngineTable.TryMeasureIntrinsicWidth` measures the table by its columns, with the placements the layout uses, and a caption
by its narrowest width only. Vertical tables and tables with boxes that are no part of a table are measured as before.

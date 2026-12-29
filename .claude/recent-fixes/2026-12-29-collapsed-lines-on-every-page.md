# The lines between columns stand on every page of a collapsed table

A `border-collapse: collapse` table with a `<thead>` that ran over several pages had its vertical lines on the last page only. Their start was read from
the header row, and that box stands where its last repeat put it. It is now read from the first row of the body, which shares that line.

A row that goes on across a break also drew its lines through the footer and the header repeated there, whose cells may span the columns.
`CutCollapsedBordersAtRowBreaks` cuts them at every repeated group.

The outer line of a repeated group is centred on the edge of its page. `KeepOnThePageOf` keeps the half that is on that page: the other half was drawn at
the foot of the page before, below a row that goes on.

Found by looking at printed pages. The segments of a table whose rows all fit, and of one page, had been right.

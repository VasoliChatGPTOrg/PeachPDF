# A repeated table footer is under the rows of its page

The footer a table repeats was pinned to the foot of the page also where the next row had not fitted, so a gap of up to a row's height separated it from the
table it closes. `TakeBreakBeforeRow` now puts it under the last row. Where a cell goes on on the next page the rows fill the page, and the footer is at the foot.

With collapsed borders half of the last line is below the footer or the last row, and nobody had left room for it: the line was cut at the foot of the page, and
a table that ended there reached into the next page by that half, which made an empty page behind it. `RepeatedFooterHeight` contains the half line now, and
`RoomBelowRow` says for pages and columns alike what a row needs below it.

A cell over several rows is drawn down to the top of that footer on the pages its span passes (`RepeatedFooterTopIn`): its fill, and the background of the row group
behind it, went on under the footer to where it had stood at the foot.

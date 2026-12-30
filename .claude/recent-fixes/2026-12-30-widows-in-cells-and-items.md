# Widows in cells and items, and in paragraphs over several pages

`widows` was left alone for a box its engine places (a cell, a grid or flex item), for paragraphs inside one, and for a paragraph over more than two pages. The rewind that gives lines up
(`HtmlContainerInt.TryRewindForWidows`) followed the resumption record only through block links. It now follows the records of rows as well (`TableBreakToken`, `FlexBreakToken`,
`GridBreakToken`, `FlexColumnBreakToken`), collects the requests of all parts of a row, and runs the pass again once.

A pass that is run again has to forget what the discarded run **recorded** with the emitter, not only what it did to the boxes: the copy of a repeated header is recorded per page, so the header
was drawn twice. `ForgetRecordedByPassesFrom` is what every re-entry calls now (footnotes, keep-with-next, widows). `ItemContentCommit` must not pin an item's height in the
second run: the first has left it at the height of nothing, and the measured height is in the pin already.

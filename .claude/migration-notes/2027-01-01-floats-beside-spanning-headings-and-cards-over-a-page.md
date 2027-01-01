# Floats beside headings that span the columns, and cards over a page

## Before

- A document with a hidden element, a float or an absolutely positioned box directly before, between or behind boxes with `column-span: all` could not be laid out: an exception ended it.
- A float between two such boxes was lost, and a spanning heading stood beside the picture at the end of the columns above it.
- A box in columns behind a forced page break lost its top margin.
- The row below a flex or grid item with `overflow: hidden` was printed over the item where its content went on over a page.
- A flex or grid item that is a flexbox or a grid itself left its empty box at the foot of the page when its first content had no room there.

## Now

- The document is laid out, every float is printed once, and the heading begins below the floats.
- The margin stays at the top of the new page.
- The item ends with its content, and the rows below follow it.
- The row goes to the next page with what the item begins with.

## Checked

Places of 87 pages measured in Chromium (`BoxesBesideSpanningHeadingsTests`, `FloatsAtTheEndOfColumnsTests`, `MarginsBehindAPageBreakInColumnsTests`, `CardsThatHideTheirOverflowTests`).

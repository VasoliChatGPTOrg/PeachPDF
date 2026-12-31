# A row goes on when an item has no room for its first lines

`orphans` in block flow is a break before the paragraph, taken by its parent. The parent of a paragraph that is a grid or flex item is an engine, which commits the items
of a row one by one where it put them, so the item kept its one line, and a picture or a heading in an item went on alone while the text beside it stayed.

The break point is the one above the row (css-break-3 section 3.1), so `LineRelocation`, which already moves a row holding something that may not be cut, asks each item for
the bottom of its first content (`CssBox.BottomOfTheFirstContent`) and moves the row when the page does not hold it and the next one does. It reads the lines the measuring
layout made: `FlowTop` and the extent of a line, not `LineBottom`, since the rectangles of a moved item's own box may have been moved twice.

A table answers with its caption or its first body row. A multi-column block and a nested grid or flex container answer null: what they begin with is not known before they are laid out for real.

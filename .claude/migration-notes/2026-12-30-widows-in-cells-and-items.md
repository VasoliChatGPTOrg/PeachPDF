# Widows in cells, items and long paragraphs

**Before:** one line of a paragraph could stand alone at the top of a page when the paragraph was in a table cell or a grid or flex item, or went over more than two pages.

**Now:** the page before it gives up a line, as `widows` (2 by default) asks and as browsers do. Set `widows: 1` for the earlier breaks.

**Checked:** `WidowsInPartsOfARowTests`, against the places in Chromium's PDF.

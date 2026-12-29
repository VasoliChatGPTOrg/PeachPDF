# Each layout decides the room for footnotes anew

A document with `target-counter(…, page)` is laid out again once the pages are known. Each of these layouts began with the room the one before had kept for
footnotes. What a page is filled with depends on the room it is filled with first, so the pages came out differently every time, often in a cycle of two,
and the printed numbers were those of a layout that was not the last. A book of five hundred pages had most of its contents one page off.

`BeginFootnotePages` now drops that room as well. The same content gives the same pages however often it is laid out, and the numbers settle after the
second layout. Starting from the old room had saved no time: it was mostly wrong, and pages were filled again to correct it.

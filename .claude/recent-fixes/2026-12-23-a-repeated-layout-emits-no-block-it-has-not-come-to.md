# A repeated layout emits no block it has not come to

A document whose left and right pages have side margins of their own is laid out two or three times, until every block has the width of the page it is on. The
time of that grew with the square of the page count: half a book took 1.0 million box visits in `FragmentEmitter.BuildDraft`, and the whole book of 217 pages 3.8
million.

## What was wrong

Pages are emitted while layout is under way. In a repeated layout every block still stands where the layout before had put it, so a page being emitted found
blocks there that this layout had not come to yet, and froze them. When layout came to such a block and wrote its place, the block had fragments to take back:
`InvalidateEmittedFragmentsFor` opened its page and every page after it again. That happened at nearly every page, and each opened page is a walk of the tree.

Commit 8ffecbd8 had met the same thing with footnotes, whose passes are repeated layouts too, and left the blocks out, but only in a document with footnotes and
without positioned boxes. Neither condition is part of the reason. A block that waits for the layout in progress (`CssBox.AwaitsThisLayout`) now yields no
fragment in any document, except in the pass that ends the layout.

- `NeverTouchedThisLayout` alone does not say that a block waits: a write that does not change the value is not a write, so in a layout over a settled document
  a block that has been laid out can look untouched. The generation of the box's own pass (`BeginLayoutPass`) is asked as well.
- The reference walk of the pruning check (`PEACHPDF_VERIFY_FRAGMENT_PRUNING`) asks the same question. It compares conclusions drawn from earlier walks with a
  walk without them, and this is not such a conclusion. Without it the reference walk would freeze the stale blocks that the check is not about.

## What the stale blocks had hidden

In a first layout no block has a place before layout comes to it, so everything that puts a box on a page already emitted has to open that page itself:
`InvalidateEmittedFragmentainersReceiving` for absolutely positioned boxes, `InvalidateEmittedFragmentsForPlacement` for the others. The second one did not do it
inside a column. A fixed box nested in a multi-column container was missing on every page before the container, and a block that a negative margin pulled to the
page before was drawn nowhere. In a repeated layout the two came out right, by way of the stale block that had been frozen and was taken back.
A column names its page as its slot, so the question is the same there, and it is asked now.

## Evidence

- 216 documents printed with the engine before and after, about half of them laid out once and half repeatedly: fixed and absolute boxes and negative margins
  in 13 kinds of containers, footnotes, floats, named pages, tables with repeated headers, columns, flex, grid. Page counts, text and pixels are the same in
  all but two: a fixed box and a pulled-up block, both in columns, which are drawn now where they were missing.
- `ALayoutThatIsRepeated_VisitsNoMoreBoxesThanTheFirst` counts visits: 75,500 in three layouts where it was 228,000 (`StaleSlotReopeningCostTests`).
  The book of 217 pages takes 0.2 million visits, and doubling its length doubles them.
- `BoxesPlacedOnEmittedPagesTests`: 3 of its 48 cases fail with the old engine, 6 when only the emitter is changed.

A block that a negative margin pulls above the top of its column on the *same* page is still not painted: a column's fragment region begins at the top of the
column ([accepted gap](../accepted-gaps/a-block-pulled-above-the-top-of-its-column-is-not-painted.md)).

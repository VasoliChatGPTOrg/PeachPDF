# Parts of a row go on where a browser has them

Six defects of what stands in a flex or grid item or in a table cell at the foot of a page. Random nested documents found them; each is small.

- **An empty sized inline-block** has no word, so the flow never asked whether its line still fits. It takes a place of its own in the inline order now
  (`TakesAPlaceWithoutWords`), which `AddBoxesNotReached` counts as well: the two must agree, or a box is taken to be on the wrong side of the break.
- **A margin at the head of a page** inside an item or a `flow-root`. The head of a page reads as the end of the one before, so a break was requested into the page being
  filled. The record equalled the one the pass was handed, and the driver laid the remainder out in one piece, lines cut by the feet included. There is no break inside
  such a box to shorten a margin at (`BeginsThePageBeingFilled`).
- **A table beside longer content**: the row resumes on the latest page any part of it asks for, later than the page the table's record names. `OnThePageBeingFilled` corrects the
  record, since the rows took the named page and the lines the filled one.
- **A float in an item** that goes on over the page. The item had ended by then, so what follows was placed at the height it was measured with. It ends its pass with a record past its
  last child, as a cell does (`AFloatGoesOnAfterItsContent`), and `ContentBottomOf` asks for the float's bottom. Not by cutting the row into strips: the float has left the header's
  room itself, and strips would leave it again.
- **The height of a cell that goes on** began at the estimate of the pass that stopped in it, where items not reached yet stood at provisional places. It starts from nothing now.
- **An annotation in a note** was asked for by the line it is on, which is above the line of its base; the first line of a continued note lost it.

An item that begins with a float is asked for the float, not for the text below it: that text may be a page further down (`BottomOfTheFirstContent`).

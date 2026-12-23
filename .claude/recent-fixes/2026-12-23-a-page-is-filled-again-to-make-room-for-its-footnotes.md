# A page is filled again to make room for its footnotes

Text was printed over footnotes. In 96 generated books with notes it was so on 84 of 1,044 pages with notes, and in 24 books whose chapters begin on a new
page on 84 of about 502.

## What was wrong

A page learned how much room its notes need only after the whole document had been laid out. The document was then laid out again with that room, and so on
until the rooms stopped changing or ten layouts were spent. Three things were wrong with it:

- **It did not settle.** A call at the foot of a page makes room, moves to the next page by it, the room goes, and the call comes back. Each change moves
  everything behind it, so in a long book some page is always changing. After the tenth layout the rooms were those of the layout before.
- **A page reached by a forced break had no room.** The room was put into the pass's `FragmentainerContext` for the slot the pass opened with. A forced break
  steps the pass on to further pages without ending it.
- **The last row of notes was counted twice**, so that a blank strip as high as the last note stood under the notes of every page.

## The load-bearing idea

When a pass over a page ends, and before its page is emitted, the driver looks at the calls it placed (`HtmlContainerInt.FootnotePages.cs`). The calls that
stay are those up to the first whose line does not end above the notes of all calls up to it. The page then keeps so much room that this line is the first
without any. The pass is put back (`DiscardPass`) and run again. What the second run places is what the first placed above that line, so one further run is
the rule. The rest of the document is not laid out yet, and nothing behind the page has to move.

From the first decision on, the room of a page only grows. Giving room back would bring back the call that left because of it.

`FragmentainerContext.KeepsPageReservations` asks each page for its own room, for whichever slot the question is about.

## Traps found by running it

- **A pass that is run again needs its corrections again.** Orphans, widows and `break-inside: avoid` each correct a break once per layout. The discarded run
  had spent them, and in the second run lines were stacked on each other at the top of the page. `PassRewind.RollBackTo(rearm: true)` gives them back. The
  other callers of `RollBackTo` must not do so: they are the corrections.
- **A box can leave the page before while the pass runs.** A paragraph that would leave one line on the page before is moved whole. The token the pass was
  entered with still counts its lines there. `WithMovedBoxesFromTheirStart` begins before that box instead. It must not look inside columns, where a box that
  goes on has another place on every page.
- **A call may have no page with room.** In a tall box that cannot break, or in columns, moving does not help. A call that has moved twice gets no more room,
  which is what makes such a document end.
- **A raised number stands above its line.** In the first line of a page its top is on the page before (`FootnoteAnchorOf`, `CssRect.TopWithinLine`).

- **The call of a block stood at the end of its paragraph.** `LocateCall` joined the text before and after a block-level source into one run and then put the
  call behind both, so a note went to the page its paragraph ends on. It now stands between them.
- **A line at the very top of a page can begin a rounding error above it.** The page of a call is `SlotStartingAt` of its line, not `PageIndexOf`.

## What was not done

Notes at the foot of a column (`float-reference: column`) still settle over whole layouts. Without the doubled row a dense case needs thirteen of them, so
the bound went from ten to sixteen. A note taller than a page still overflows it.

## Evidence

The same 120 books: no text over notes, no lines on each other, no letter lost, and fewer pages, 1,365 → 1,327 and 546 → 532. `FootnotePagesIntegrationTests`
has eight kinds of books. Two fixtures changed: the column tests had two calls in two columns only because the column was cut short by the doubled row,
and `StaleSlotReopeningCostTests` now counts runs of a page where it counted layouts of the document.

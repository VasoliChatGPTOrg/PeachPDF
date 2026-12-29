# A footnote goes on at the foot of the next page

A note taller than the room beside its call ran out of the page, and what was below the page's edge was printed nowhere.

The notes of a page are still laid out whole, off to the side (`StackFootnoteBodies`). `FootnoteStack` finds the places between two lines at which
that stack can be cut, and `HtmlContainerInt.FootnoteContinuation.cs` decides how much of it each page shows. A page shows what goes on from the page
before first, then the notes of its own calls. The same function (`ShareOfFootnotes`) answers while the pages are filled and for the areas that are
drawn, so the two cannot disagree. The fragments of a cut body are built from one layout of it, with a window (`MarginBoxContentFragmentBuilder.Build`
with `from` and `to`); nothing is laid out a second time at another height.

What may be surprising:

- A line whose note does not fit is moved to the next page only where that leaves little of the page blank. Otherwise the note is cut.
- Notes that go on take at most three quarters of a page that has text as well. Without a limit there would be pages with no room for a line.
- A forced break steps past pages that notes go on to (`CssBox.StepPastSlotsOnTheWrongSide`), and those pages have no text. The side a `right` or
  `left` break asks for is looked at behind them.
- A pass can take a whole paragraph over from the page before, when too few of its lines were left (`widows`). The page before has then decided about
  notes it no longer has, and is settled again (`PagesBeforeLostCalls`).
- `::footnote-marker` was an inline sibling of the paragraphs of a note. It has an anonymous block now, like other inline content beside blocks;
  without it the paragraphs were placed from the top of the note area whatever note they belonged to.

Books made at random, of paragraphs, lists, tables and boxes in one piece with notes of every length between them, showed what the first tests did not:

- A break decision about a box that fits "on the next page" has to ask with the room the notes leave there, and a box that begins its page and is too
  tall because of its own notes gains nothing by moving on: they go with it. It was moved once more for each pass, and a page number was skipped.
- A box is not moved to a page behind the one being filled when notes go on there. It was laid out again on that page with no pass left to break it,
  and the rest of the document followed without page breaks.
- When a pass is run again, what it has not reached yet still has its height from the run before. The marker of a list item asked that height
  whether the item had begun on this page (`HoldsAWaitingWord`).
- The marker of an item whose first paragraph went to the next page stood at the foot of the page before, also in documents without notes.
- A request for fewer lines above a break (`widows`) is void once a box around the paragraph has moved to the next page in the same pass.

Each of the corrections was switched off by itself against `EveryLineOfAMixedBookIsPrintedOnce`, which fails without any one of them.

A paragraph laid out again from the start dropped its lines, but not the parts of its inlines on them where the flow stopped before those inlines. The pass
that went on added new ones, and the underline of a link stayed where its line had been. `CreateLineBoxesPass` resets them together with the lines now.

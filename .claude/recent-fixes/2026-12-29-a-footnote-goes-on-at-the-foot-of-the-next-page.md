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

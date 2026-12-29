# A box that begins a line goes with the line

Found with random documents full of ruby bases, which are inline-blocks; ordinary inline-blocks had the same defects. A line stopped at a page's or column's foot is dropped and laid out again in the next
one. Its words are marked (`AwaitsTheNextFragmentainer`), and its inline-blocks were not:

- **Left behind, with the background.** `SetAsideAtomicLineUnitsOf` suppresses the boxes with lines of their own of a dropped line, and the column snapshot leaves out what is suppressed.
- **Lost.** `widows` begins the next page at `CssLineBox.StartOrdinal`, which the first *word* of a line overwrote; a box before it was skipped. And the pruning took a suppressed box for one that has
  nothing left, so later pages never asked for it.
- **Twice.** A paragraph of a column that goes to the next page whole (its first line does not fit, or `widows` cannot be met) stayed in the columns it had been laid out in, because the walk that finds what
  is beyond a column stops at the inline record. An inline-block the flow had not reached kept the place the measurement gave it, which can lie over the column.
- **Off the sheet.** The declared width of the first inline-block of a page was added to the cursor in the pass that only walked past the boxes before it.

`BreaksBeforeAnAtomicInlineThatStraddles` works in columns too: it asked only for the page's foot.

Evidence: 1600 random horizontal documents, 0 lost, doubled or overlapping words (104 of 600 before). `InlineBoxesAtAPageOrColumnEdgeTests`.

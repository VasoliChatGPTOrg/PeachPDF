# Headings, boxes kept whole and columns at the foot of a page

## Before

- A heading at the end of a box (`<header><h2>…</h2></header>`, a list item, a flex row with a date) stayed alone at the foot of the page.
- A box whose heading went to the next page left an empty strip of its background behind; so did columns with room for one line.
- Nested `break-inside: avoid` boxes longer than a page, and tables beside them, could lose words or print them twice or over each other.
- An absolutely positioned label beside a heading stood at the top of the page, or stayed on the page before.
- An item of a column flexbox that began a page lost its padding and its first margin.
- A row sized to its content (`float`, `inline-flex`, a table cell) did not count a stated `flex-basis`.
- Text below columns of which the first is the longest began half a leading too high.

## Now

- The heading goes with what follows its box, and a box goes with the heading that begins it.
- Every word is printed once. The label stands where it is written. The inset stays.
- The row is as wide as its bases, within `flex-grow`, `flex-shrink`, `min-width` and `max-width`.
- The serialization of a zero percentage keeps its unit: `0%`, not `0` (the initial `background-position` is `0% 0%`).

## Checked

Places of 126 pages and rows measured in Chromium (`HeadingsAtTheFootOfAPageTests`, `BoxesKeptWholeOverPagesTests`, `LabelsBesideAHeadingOverPagesTests`,
`ColumnsAtTheFootOfAPageTests`, `ItemsOfAColumnOverPagesTests`, `WidthOfAFlexRowFromItsBasesTests`).

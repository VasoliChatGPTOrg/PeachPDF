# Page breaks at the edge of flexboxes, grids and tables, and headings before what is divided

## Before

- `break-before: page` in the first item of a flexbox or a grid, or in the first row or cell of a table, and `break-after: page` in the last one, ended the item or the
  cell alone or had no effect.
- A heading stayed alone at the foot of a page when the box, table, row, flexbox or columns below it asked not to be divided and was higher than a page, or than
  the page below the heading.
- A heading that began a list item or another block in columns ended a column, with its text in the next one.
- A box with a background, a padding or a border began at the foot of a page with an empty strip when its first item, row or column had no room there.
- In a row of a table that repeats its header or footer, what followed a block of a stated height that reaches over the foot was printed over the block or the header.
- What followed a cell, an item or a `flow-root` was printed over a float that stands behind a forced break in it, and the repeated footer was printed twice on the last
  page of the table.

## Now

- The break is the container's: it goes to the next page whole, or what follows it does.
- The heading begins the page, or column, with what it is the heading of. A box that fits no page is divided below its heading.
- The box goes on to the next page with its first content, also where the two are higher than that page: it is divided there, and not left behind empty.
- What follows is below the block, and below the float.

## Checked

Places of 118 documents (`ForcedBreaksAtTheEdgeOfAContainerTests`, `HeadingsBeforeWhatIsDividedTests`, `HeadingsAtTheStartOfABoxTests`,
`EdgesAtTheFootOfAPageTests`, `BoxesOverTheFootUnderARepeatedHeaderTests`, `FloatsBehindAForcedBreakTests`, `RowsOverPagesThatAreFilledAgainTests`), all but two of them
measured in Chromium's print.

Three tests said the opposite and were changed after the same documents were measured in Chromium's print: a container and a heading were left behind when they did
not fit the next page with the whole box below them (`EarlyBreakLayoutIntegrationTests`, `KeepWithNextIntegrationTests`), and a row of a table was divided inside a
paragraph of three lines (`RowsThatGoOnTests`).

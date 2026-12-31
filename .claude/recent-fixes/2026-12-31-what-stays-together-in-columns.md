# What stays together in columns

Part of [#450](https://github.com/VasoliChatGPTOrg/BookProof/issues/450). Found by comparing the pictures of random book-like documents in two columns with those Chromium prints.

**Boxes that avoid a break.** The first height tried for balanced columns was an even share of the content. A row, a list item or a box with `break-inside: avoid` higher than that was divided to
balance the columns. `CssLayoutEngineColumns.TallestUndividedIn` is the least height now: what is monolithic, what avoids a break inside it, and for a row the header and footer repeated around it. A box
no column has room for is divided wherever it stands and does not count.

**Headings.** A break before the first box of a container is one before the container, and `CssBox` stated it there without the headings above, unlike the arms for a box that overflows its column.
`RunHeadThatFitsWith` finds them. For a box that avoids a break inside it the fill stops before its height is known, so `ColumnBreakFallsBefore` left the headings where they were; the measurement the
columns are filled after records that height (`CssBox.UndividedHeight`). A flexbox or a grid none of whose items has a line in the column is passed on whole (`BeginsWithItemsThatAllGoOn`), and the first
child of a container that avoids breaks takes the container with it. Headings that have no room in a column with what follows them stay where they are.

**Columns that end on a later page.** They are filled at the full height first, then at an even share and up. When only the full height was enough, the height between it and the last one that was not was
never tried, and the columns were left unbalanced.

Chromium divides a box that avoids breaks when it and its heading together are higher than a column. Here the heading stays and the box goes on whole, as on pages.

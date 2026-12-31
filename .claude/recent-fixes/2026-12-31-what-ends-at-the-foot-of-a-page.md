# What ends at the foot of a page

Part of [#450](https://github.com/VasoliChatGPTOrg/BookProof/issues/450). Found by comparing random documents with tables, lists, code and figures with the pages Chromium prints.

**Rows.** `CssLayoutEngineTable.RowAtTheFoot` treats a row that ends within `PageBoundaryEpsilon` of the foot as one that ends on the page: it went on with an empty part, which lost its bottom line and
its `vertical-align`. `EdgeBelowTheRows` is what has to stand below the last row (the border and padding of the table and of the framed boxes that end with it, and the repeated footer), so that the row
goes on with it. The spacing below a row is a place to break for a table without repeated groups too, and is cut at the foot; it counted as part of the table, which was moved whole. A first row that must
not be broken starts the table again on the next page (`TakesTheTableToTheNextPage`), since nothing but a caption or a header would stay above it.

**Lines.** `CssRect.BottomWithinLine` counts how far a `sub` is lowered (`CssLayoutEngine.LoweringOf`), and `FragmentEmitter.ClaimsLine` does not give the page after it the letters that hang below their
line. A line ended by a line break before anything stood on it has no word that could ask for room, so `BreakBeforeABlankFirstLine` asks for it.

**A heading that begins its page.** Margins above it are not content: `EarlyBreak.BeginsThePage` keeps a break before it from leaving its page empty (css-break-3 section 4.4). A box that must not be broken
is broken below such a heading; a picture goes on without it.

Chromium leaves the last row on the page where the framed box around the table began on an earlier page, and draws the rest of the frame alone on the next one. The row goes on with the frame here in both cases.

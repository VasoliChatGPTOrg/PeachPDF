# Flex and grid rows with tables and code over pages

Part of [#450](https://github.com/VasoliChatGPTOrg/BookProof/issues/450). Found by comparing random documents with the pages Chromium prints.

**Measuring.** An item is measured where the container stands, and a table in it was broken over the pages there: the row got a height with gaps of a layout that was not kept. `HtmlContainerInt.MeasuresWithoutPages`
turns the page grid off for the measurement, so that only the commit breaks the content.

**Committing.** A table is laid out over several pages in one pass and leaves the pass on the last of them. `LineRelocation.StepToTheLine` takes each line, and `StepBackTo` each item of it, to the page it begins on.
`ItemContentCommit.GrewOverAPage` finds an item that became longer than measured without a break token, so that `GrowCutLine`, `GrowCutItem` and `GrowCutRow` move what is below. An item that was lower than its content
from the beginning (`MeasuredLowerThanItsContent`, a container with `max-height`) keeps its height.

**What begins a page.** `BottomOfTheFirstContent` knows the first row of a table. `GoesToTheNextPageWithItsItems` moves the container when all its first items have been moved, since a container longer than a page has no
epilogue in the pass that begins it, and the heading above it stayed alone. An item that begins exactly at the top of a page keeps the margin of its first child, which is not beside the break.

**Margins at the foot.** `CssBox.BottomWithItsMargin` cuts the last margin in an item, a cell or a formatting context at the foot of the page (css-break-3 section 5.2). Chromium carries the rest on out of a cell.

**Widths.** The narrowest width of text that does not wrap is its longest line (`AreInOneNoWrapRun`). The box that draws the grid of a captioned table is an earlier layout's own, and made the second measurement of the table fail.

**A block that is not to be broken, longer than a page.** Its epilogue runs in the pass that completes it, pages after the one it began on, and laid it out at the top of the second page in a pass that filled the last one. It
now asks for the pass that placed it (`RequestPassRewind`).

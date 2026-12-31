# The text of page margin boxes is laid out as a block

A margin box had its own small text painter: a string, one font, one line, and widths that were a third of the side for every box without one. Each property of text that a book states for its running heads would have needed
its own branch there, and long heads ran over the box beside them.

`MarginBoxContents` now makes a real block box of the resolved `content` for every page: the root element's inherited text properties, then those of the `@page` rule, then the box's own (`DomParser.ApplyTextDeclarations`),
laid out by the line layout of the document and painted by `FragmentPainter`. The narrowest and widest widths of the same boxes are what `MarginBoxRenderer.ShareSide` divides a side by (css-page-3 section 5.3.2), and
`element()` boxes give theirs in the same way, so the fragments that `HtmlContainerInt.LayoutMarginBoxes` makes and what `PagePainter` paints use one geometry.

Things worth knowing:

- The contents depend on the page (counters, named strings), so they are measured per page and not once.
- `writing-mode` is not taken from the root element. A browser does take it; a vertical book's running heads would then all lie on their side, and books that want that say so in the rule.
- Text taller than its box begins at the box's start edge whatever `vertical-align` says, as in Chromium: a head that is too long keeps its first line.
- A page with no margin box writes no artifact. The user agent's sheet has an `@footnote` rule in `@page`, which is among the rules of every page.

Tests: `MarginBoxTextLayoutTests` (places measured in Chromium), and the `MarginBoxRenderer*Tests`.

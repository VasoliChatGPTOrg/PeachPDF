# The backgrounds of all blocks are painted before all text

A block was painted whole, text included, before the next one. Text that runs over the edge of a block with a `height`, or that a negative margin brings under a
later block, disappeared under the background of that block. A browser shows it, because CSS 2.1 Appendix E paints the backgrounds of all in-flow blocks first
(step 4), then the floats (step 5), then all text (step 7).

`FragmentPainter.PaintLayer` now makes two sweeps over the in-flow blocks, `FlowPhase.Backgrounds` and `FlowPhase.Content`, with the floats between them. What paints as
one unit (an inline block, a flex item, a picture) is skipped in the first and painted whole in the second. The sweeps are made only where the order shows:
`ShowsTheOrderOfItsFlow` walks the flow once and looks for text over a later background or a float. Everywhere else the content stays in document order, for
those who read the text out of the page. In a tagged document the first sweep is one artifact.

`StackingOrder.OrdersItsOwnFlow` names the boxes the floats are ordered in. A float in a plain wrapper is now ordered against the text of the whole scope, so the
recorded limit about such floats and the special case for floats with negative margins (`OrdersItsOwnFloats`) are gone, and so is the pass for blocks that hold only
inline content (`ActsAsInline`). `LayerOf` ignores a `z-index` on a box that is not a stacking context.

The box of a word reaches up to about 0.15pt below its line through rounding. `MeetingDepth` keeps that from counting as an overlap.

Tests: `FlowPaintOrderTests`, `TextOverTheNextBlockPdfTests`. 34 samples against Chromium; printing time of a table of 2500 rows and of 1667 pages of text is the same.

# Blocks with a formatting context of their own stand beside floats

**Before:** a block with `overflow` other than `visible`, `display: flow-root`, a flex or grid container, an `hr` or a `fieldset` after a float took the whole width and lay under it; a table without a width went below the float. A box with `clear` and padding was moved to the right by its padding. Flex and grid containers in right-to-left text, or with `margin-left: auto`, stood on the left; one with `writing-mode: vertical-rl` in a horizontal block stood on the right. Lines of small boxes in a block with `max-width` ran on to the width of its container. A grid without children had no size of its tracks.

**Now:** such a block is narrowed to the room beside the float, or goes below when it does not fit, and the other boxes stand where CSS 2.1 sections 9.5.2, 10.3.3 and 10.4 and css-grid-1 section 5.1 have them. Documents with floated pictures beside code, tables or rules have other line breaks.

**Checked:** `PictureAndSmallBoxGeometryTests.BlocksBesideFloats`, `.AutomaticTableWidths`, `.ContainersInTheirBlock` against Chromium, `BlocksBesideFloatsAcrossPagesTests`, `GridWritingModeDirectionTests.VerticalRl_GridIsPlacedAtTheContainingBlocksInlineStartEdge`.

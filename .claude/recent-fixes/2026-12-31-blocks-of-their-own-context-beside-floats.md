# Blocks with a formatting context of their own keep clear of floats

CSS 2.1 section 9.5 asks for the border box, not only the lines, of an in-flow table, block-level replaced element or new formatting context to stay out of the floats beside it. Only a table was moved, and only below the float; a `pre` with `overflow: auto`, an `hr`, a flex or grid container or a `fieldset` lay under the float with its background and border, and its lines, which do not see floats outside their context, were printed over it.

`CssBox.FindRoomBesideFloats` asks for the room after the block has been placed as if there were no float, and `RoomBesideFloats` keeps the answer: its width resolution, its inline start and its lines read it. A table asks once its columns are known (`CssLayoutEngineTable.TakeRoomBesideFloats`), first with nothing, then with its smallest width.

The height is not known when the place is chosen. A block that turns out to lie on an earlier float that begins lower (`HtmlContainerInt.FloatsPushedDown`, floats that stand below the content they are written in: `clear`, no room, or moved to the next page) is laid out again with that height, at most five times. One that goes on on the next page is taken to fill it, because a pass that has ended cannot be made narrower later.

Two neighbours were found on the way. `clear` set the box to its own content edge, so padding moved it to the right. And a page that is filled again because of its footnotes began in the middle of a table in a cell although that table had moved to the page whole, so its first lines were laid out twice: `WithMovedBoxesFromTheirStart` now follows the cells of a row and the items of a flex or grid container too.

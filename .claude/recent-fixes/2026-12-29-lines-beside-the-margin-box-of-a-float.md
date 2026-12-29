# Lines beside a float are shortened by its margin box

The lookups for the floats beside a line compared the line's top with the float's border box, so a line level with a `margin-top` ran over the space above a
picture and was cut by the picture itself when it was taller than the margin. They use `FlowOuterTopEdge` and `FlowOuterBottomEdge` now, which end at the page
boundary: without that the `margin-bottom` of a float at the foot of a page made the first line of the next page short.

Two older defects came to light when random documents were compared by the words that overlap (132 pairs in 600 documents before, none now):

- `ShiftEmptyLineBelowCrowdingFloats` gave up when the line would have come below the foot of the column and left the words where there was no room, over the next
  column. `GoesOnWithItsFloats` lets it move when the line and its floats fit the next column or page; the word then straddles and the usual break follows. At
  the top of the last place there is it still gives up, or the same question would come back for ever.
- `RightFloatAt` had no counterpart of the column test in `LeftFloatAt`: a float of the second column continued on the next page gave its left edge as the end
  of the lines of the first column.

A line may now lie over a float with a negative margin, and the stacking context painted the float after the paragraph with its text. `StackingOrder.OrdersItsOwnFloats`
lets the block paint such floats itself. It does so only for a float that ends inside the block, as one that hangs out belongs over the backgrounds of later blocks.

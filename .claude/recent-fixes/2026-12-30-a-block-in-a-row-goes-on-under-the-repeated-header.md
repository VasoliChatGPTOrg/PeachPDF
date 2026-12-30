# A block in a row goes on under the repeated header

In a table that repeats its header, a line of a cell that has no room ends the pass, and the pass for the next page reserves the room of the header
(`ReserveResumeContent`). A block that is moved whole did not end the pass: the mover stepped the pass over to the next page and laid the block out at its top.
No room was taken there, so the block was under the header, its row ended too high, or the row was drawn in strips that cut the lines after the block.

In such a row (`FragmentainerContext.HeaderRoomOnTheNextPage`) the movers now state a break before the block, or before the heading above it
(`EndsThePassForABreakBefore`), and `ResolveBlockChildOffset` places it under the header. A block that already begins its page is not sent on, and
`FitsInFragmentainer` takes the header's room off, so a block that fits no page under the header is cut and does not go from page to page.

A paragraph that begins exactly at the foot of a page crosses no boundary, so nobody asked for the heading above it, which stayed at the foot when `orphans` was 1.
`BeginsTheNextPageWithWhatIsAboveIt` asks for it, inside tables and outside.

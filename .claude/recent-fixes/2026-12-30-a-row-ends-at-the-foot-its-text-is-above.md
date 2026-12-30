# A row ends at the foot its text is above

A line is placed on a page where its text fits, so its leading may reach over the foot, and so may a margin or the padding of the cell. A first or resumed row is
not moved for that, and one that still fits a page is not cut into strips either. The row loop then took the row's bottom for the place of the next one: a point
or six below the top of the next page, in a band "reached" without a break, so no header was drawn there. A row higher than a page had a strip of an empty cell
under the header instead.

`EndTheRowAtTheFootItsTextIsAbove` ends the cells at the foot where nothing seen reaches over it. The spacing after a row (`border-spacing`) did the same through
`BandReached`; the loop now asks it only when the row itself reaches over. Both only where the table repeats a group: without one there is nothing to draw.

`BottomOfWhatIsSeenIn` leaves out the height of flex and grid items, which the container sets, and takes a float by its box: the room a float leaves at a page
foot is in its height and not in its lines.

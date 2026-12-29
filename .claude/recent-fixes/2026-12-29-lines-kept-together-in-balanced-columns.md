# Lines kept together in balanced columns

A balanced container fills its columns several times, each time at another height, and four things were wrong with what an attempt left behind or measured.

The orphans correction of a paragraph is made once per layout. An attempt that was thrown away had used it up, so the attempt that counted left one line at a
column's foot. `PassRewind.RollBackTo` is now asked to give such decisions back (`rearm`), as it was already for a layout resumed part-way.

Nothing asked for `widows` in columns: the last two lines of a paragraph on a new page stood in a column each. `CssLayoutEngineColumns.HeightOfItsLastLines`
reports how much higher the columns have to be for the whole paragraph to end before the break, and the fill is repeated at that height, as it is for the first
lines of a paragraph.

A run that ends before a `column-span: all` box was only balanced on the page the container starts on. It ends there as surely as the last run does.

A paragraph was moved to the next column when the space below the letters of its last line reached over the foot, although the line itself was allowed to stay.
`CssBox.BottomOfItsText` leaves that space out, as `SlotItsTextEndsIn` does for a page. A block with a height of its own still has to fit with all of it.

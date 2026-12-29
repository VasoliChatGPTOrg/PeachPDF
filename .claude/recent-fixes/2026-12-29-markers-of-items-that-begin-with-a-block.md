# A list marker stands on the first line of its item, on the page of that line

The marker of an item that holds a paragraph or a nested list took the top of the item instead of the baseline of the first line, so it stood above the
text wherever the line is higher than the font. `CssBoxMarker.FirstLineBaselineOf` now goes into the block the item begins with.

At the foot of a page such a marker stayed behind when the text of the item went to the next page, alone or cut in two. The pass asked the boxes whether
they had kept anything, and a nested list layout had not come to yet looked kept, since its words do not say they are waiting. The break record is asked
first (`BreaksBeforeAnyContent`). That is also what makes the wider walk for the baseline safe in columns.

`AParagraphsTopMargin_CollapsesThroughTheItem_SoTheMarkerSharesItsFirstLine` had the item's top as the lower bound of the marker. On the baseline of a line
with `line-height: normal` it is half a leading from it, which the test beside it already allowed for.

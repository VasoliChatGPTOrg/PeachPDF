# What a table meets on the page it goes to

- A table moved off the foot of a page before its first row (`MoveTheTableOffAFootWithoutRoomForItsFirstRow`) was translated there with the columns and the place it had above. A float written before it is
  usually on that page already, and the table lay over it. When the floats at the new place differ, the table asks to be laid out again there (`CssBox.StartAgainAt`), which the parent's loop does as for an
  early break. The header and footer are out of the tree at that point and go back first: a table that is laid out from the start takes them from its children.
- The footer repeated under the rows of a page stood below the last row, over the text of a cell that spans on into a row forced to the next page. The rows of the page end below such cells now
  (`EndThePageBelowTheOpenSpans`).

Tests: `BlocksBesideFloatsAcrossPagesTests.ATableThatGoesToThePageOfTheFloat`, `TableFooterUnderTheRowsTests.Footer_IsUnderTheTextOfACellOverSeveralRows_…`.

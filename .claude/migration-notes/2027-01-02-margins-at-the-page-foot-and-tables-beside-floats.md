# Margins at the foot of a page, tables beside floats of the next page

## Before

- The layout of a document did not end where a table stood beside a picture that had floated to the next page.
- The header of a table beside a float that begins the next page was printed twice, over its caption.
- A picture in a line stayed on a page that had no room for its bottom margin, and so did a float.
- The bottom border of a block was counted twice where an empty block or a float stood between it and the next text.
- A `text-indent` in `em` was rounded to a tenth of a point.
- The last row of a table went to the next page where the line-height is lower than the font, or where a cell of the row is empty, although it had room.
- The line between a heading and a picture as high as the page left the heading alone on its page.
- A table with a caption and no rows was 0 wide.

## Now

- The layout ends, and these stand where browsers put them. Documents with such pictures, floats and tables can have other page breaks than before.

## Checked

29 cases in `MarginsAtThePageFootTests`, `LastRowsAtThePageFootTests`, `TablesWithOnlyACaptionTests`, `TablesBesideFloatsOfTheNextPageTests` and `TextIndentPrecisionTests`, the
places measured in Chromium. Two places differ on purpose: the headings of a table stay with its first row.

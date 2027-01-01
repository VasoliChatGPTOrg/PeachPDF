# Low columns at the foot of a page, and headings that begin columns

## Before

- A box with `break-inside: avoid`, a table, list item, flexbox or grid that avoids a break, and a paragraph with too little room for its `orphans` were divided at the foot of the page when
  they were the first in a later column.
- A short balanced container that begins with a heading left the heading alone in the first column and put the text in the second.
- A heading that spans the columns and begins the container went to the next page alone and left an empty strip of the container's background.
- A heading or a caption in columns in a table cell, below a repeated table header, was not printed on the next page.
- Rows of a grid or flexbox could be printed over the last lines of the columns in the row above.
- The caption of a table in a list item in columns was printed in another column than its table, or twice.

## Now

- What begins a column goes to the next page whole where the columns there have room for it.
- The columns are as high as the heading and what stays below it need. A paragraph of three lines stays whole with `orphans` and `widows` of 2, so it may leave the second column empty.
- The container goes with the heading. Each word is printed once, and rows begin below the columns above them.

## Checked

Places of 84 pages measured in Chromium (`BoxesKeptWholeInLowColumnsTests`, `HeadingsThatBeginColumnsTests`, `ColumnsMeasuredApartFromThePageTests`, `CaptionsInListItemsInColumnsTests`,
`SpanningHeadingsBelowARepeatedHeaderTests`), and four by hand where Chromium leaves the spanning heading behind (`SpanningHeadingsAtTheFootOfAPageTests`).

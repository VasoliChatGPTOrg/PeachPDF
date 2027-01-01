# The room of columns

`CssLayoutEngine.GetBoxWidth` returns the width `box-sizing` names, and every other engine reads the content width off `ClientRight` afterwards. The columns engine used the returned number itself, so with `border-box` the columns were laid out over the padding. Random documents with `* { box-sizing: border-box }` had shown text that wrapped at other words for a long time, and each was taken for a rounding difference; cutting one down to a container with nothing but padding showed the 5.4pt at once.

The measuring pass of a flex or grid item has no fragmentainer and asks for no page breaks. Columns divide their content with the same break machinery, so nothing divided there and all of it went into the first column. Columns reached with no fragmentainer current are now the root of their own breaks for every box, not only for floats and inline-blocks.

Chromium gives balanced columns an even share of the content including the margins at both ends, and the container that height. A margin that does not fit the share is cut at the foot of the last column. That is why a paragraph of two lines with a margin below it makes a container of two lines, and two such paragraphs one of two lines and a margin.

Not copied: Chromium divides a paragraph of three lines two and one between balanced columns although `orphans` and `widows` are 2.

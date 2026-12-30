# A first row whose padding reaches into the repeated footer

The checks at the foot of a column asked every row but the first whether it leaves room for the repeated footer. The first row was only held back when the text of its cells had no room; where the padding
alone reached over, the row stayed and the footer was drawn over its lower edge. `TakesTheTableToTheNext` asks the first row too when the table has something above it in the column and room for
header, row and footer from the top of the next one.

A paragraph that holds only an empty inline-block was also taken for an empty block (`IsMarginCollapseThrough`), and the next paragraph was laid over its line.

# Moving a box does not place its words

`CssRect.Top` clears `AwaitsTheNextFragmentainer`: being positioned is what makes a word the current page's. `CssBox.OffsetTop` sets `Top` too, on every word below
the box it moves, so a word no pass had reached was taken for one placed at the distance of the move. A table with a footnote in its first row is moved off a page
foot while its later rows wait for the next pass, and the words of their last line were printed on the page the table left. `OffsetTop` keeps the flag.

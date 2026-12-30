# Balanced columns begin at an even share

`CssLayoutEngineColumns` began its fills at the height at which the children fit whole, or at an even share when that was more. Paragraphs divide, so the first fill
that held everything was often too high (4 + 4 + 4 lines as 8 and 4), and each growth by a fifth passed over the height that was wanted (31 lines as 18 and 13).

The fills now begin at an even share, at least one line high. A fill that does not hold everything is made again one line higher, twice, then at the height for whole
children, then by a fifth. Once a height was enough, the space down to the last one that was not is halved, at most three times and not below a third of a line. When
such a try fails, the last fill is the one known to be enough.

Columns with a float are not refined: a float is placed where the columns it was tried in left room, so the same height filled again can put it in another column.

A paragraph that leaves too few of its last lines in a column still makes the columns higher; a browser takes a line back from the column before it instead (9 + 1
lines in three columns: 5 and 5 here, 4, 3 and 3 there).

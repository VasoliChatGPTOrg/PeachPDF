# Columns that start at the top of a page

A multi-column box keeps the margin of its first child inside its first column. When the box itself started at the top of a
page - behind a forced break - that margin was measured from the foot of the page before, read as a margin that crosses out
of a page, and answered with a break before the child: the first column stayed empty and the text began in the second.

The test for a crossing now leaves out a first child at the head of the column being filled. The columns share the band of
their page, so nothing above that place belongs to them.

# Margins and page breaks beside a box that spans the columns

The columns before a `column-span: all` box, the box itself and the columns behind it are filled one after the other, each from a
record that names its first child and the place it begins at. That place was the bottom of the segment before it and nothing else:
the margins of a spanning heading were lost, and with them the space between it and the text on both sides.

`CssLayoutEngineColumns.MarginsBetweenSegments` now works the place out. The text of the columns is in formatting contexts of its own,
so only the margins of two spanning boxes in a row collapse (css-multicol-1 §6.1).

A child that is given its place is not asked whether a forced break falls before it, because the pass before has usually answered
that. For the first child of a segment nobody had: `break-before: page` on a heading or behind it did nothing. `ColumnSegmentHead`
says which child is meant. The box behind a run is also reached while the run is filled, so a retry of the fill opens it again;
without that the second attempt took the break for one already made.

A spanning heading that ends a page while the columns behind it have no room there moves on with them, if `break-after: avoid` asks for
it, as the default style sheet does for headings.

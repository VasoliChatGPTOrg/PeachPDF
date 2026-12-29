# A list is indented at its inline start, and a box that holds its own words records its lines

The default sheet now indents lists with logical properties, so a right-to-left list has its indent and its markers on the right (`CssBoxMarker.PerformLayoutImp`). A
logical property allocates `BoxRareState`, which a `ul` now has; the `li`s, of which there are many more, still have none. The text of an outside marker is on no line, so
nothing puts it in display order: `MarkerFragmentPainter.PaintText` does it itself.

`FlowBox` places the words a child holds directly without a call of its own for that child. Only such a call recorded `FirstHostingLineBox` and `LastHostingLineBox`, so
generated content and inside markers had neither. `CssLineBox.UpdateRectangle` then left their horizontal padding and border out of the painted box, and
`MeasureInlineBoxEdges` dropped their margins from a line in display order. The word loop now records both.

A `::marker` selector is matched before the display of its element is known, so a marker can be made for a box that is no list item. `EnsureListItemMarkers` removes it.

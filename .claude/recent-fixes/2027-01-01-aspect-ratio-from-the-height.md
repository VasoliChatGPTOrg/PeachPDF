# Where a preferred ratio enters layout

`CssLayoutEngine.AspectRatio.cs` holds the ratio of boxes that are not replaced. `PreferredRatioOf` is the only reader of the property; `WidthFromHeightAsync` gives the
width of a definite height with its automatic minimum, `WithinTheHeightLimits` carries `min-height` and `max-height` over, and `ContributeThroughTheRatio` does both for a
box that is sized to its content. `GetBoxWidth`, the atomic inline-blocks, the flex engine (base size, automatic minimum, cross size in a column) and the grid engine (row
measurement, placement) call these.

A width that comes from the height is a stated one for everything that derives a line's edge from the containing block: `LineContentRightOf` and
`IsOrdinaryUnconstrainedBlock` ask `HasAWidthOfItsHeight`. The box alone was right before they did, and text aligned to its end stood at the edge of the container.

An item stretched by the only line of a row with a definite height has that height already while the container's own width is sought, so `StretchedHeightInARow` answers for
the contribution of a picture and of a box with a ratio. The flex engine re-measures a picture after it asked for its minimum without the stated width: the fragment
tree was right, and the page showed the picture at the size it was last measured. The contribution has to be read before that, because measuring writes it again.

A scroll container with a ratio keeps its height when its text needs more; Chromium lets it grow when it prints a flex or grid item, and not on screen.

# Cells that go on, between the repeated header and footer

A cell's box is one rectangle in the document, and a page shows the part of it that falls there, from edge to edge: the part under the repeated header and footer was drawn too, and its background hid their
text. The emitter now looks up the header and the footer recorded for that page or column (`FragmentEmitter.BetweenTheRepeatedGroups`) and states where the piece begins and ends (`SliceGeometry.BeginsAt`,
`CutAt`); the painter clips to that.

In columns the edges at a break were closed. The record of what continues (`CssLayoutEngineColumns.ContinuingPast`) followed only a single chain and left out the parallel flows of table cells and flexbox
or grid items. The box of a cell that ended earlier was recorded by page alone, so the second column of a page overwrote that of the first; it is recorded by column too.

The line under a repeated header with fewer cells than the table has columns ended with its last cell, or was not drawn at all: the places of the lines were read from the cells of the header only. The
column widths say where the others are.

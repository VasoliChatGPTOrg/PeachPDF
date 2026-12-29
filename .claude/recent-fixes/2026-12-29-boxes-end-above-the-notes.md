# A box that goes on to the next page ends above the notes

The text of a page ends above its footnotes and page floats, but the background and borders of the boxes around the text went on to the edge of the page, behind
the notes: a tinted box, the lines of a table, the bar beside a quotation. A page break is otherwise made by the page clip, and there is none at the top of the
notes. The emitter now states the place (`SliceGeometry.CutAt`), `BoxDecorationGeometry.For` clips there, and the collapsed borders of a table end there.
A box that ends on the page, or is placed absolutely, is not cut.

The rows of a table were held against the whole page. One without room for a line above the notes began there with nothing in it, an empty strip, and its text was on
the next page without the line above it. `RoomTheFootKeepsIn` takes the notes off the page for both tests of the row loop, so such a row moves whole.

The repeated footer of a table stood at the foot of the page, on the notes; it stands above them now. A page laid out again because its notes need more room
kept the header and footer copies of the pass that was given up, and their lines were drawn where they had stood. `DropTheGroupsOfAnAbandonedPass` takes them
out when a pass goes on from a page.

The line repeated above the first row of a page is placed inside the page. Centred on its edge, half of it was drawn at the foot of the page before.

A table inside a row of a table with repeated groups still draws its vertical lines through the groups of the outer one, as before.

Found by looking at printed pages.

# Floats that go on from column to column

A float in a column was laid out in one piece, so one longer than the column overflowed it, and one without room was put off only when it stood between blocks. A picture in a paragraph went to the next page with its text.

A float and the text beside it are parallel flows (css-break-3 section 2), so a break in a block now carries the floats beside it: `BlockBreakToken.Floats` names each float, the record it goes on from (null for one left whole) and its distance from the inline start. The next column begins with them (`CssBox.FloatsOverColumns.cs`). Things that are easy to get wrong:

- The float belongs to the block whose formatting context it is in, not to its parent: the parent may end in this column while the float goes on. The parent then keeps its place, and is moved beside the float only while the float is laid out.
- A float left whole takes no room in the column it left. Its place is put below the column, or the text after it stays indented beside nothing.
- The floats of a column are drawn from the capture of that column (`CapturedInstance.Floats`), and nowhere else on the page.
- A container with nothing left but floats still fills columns on the next page.
- A box that keeps clear of floats has a width that depends on the floats beside it. When one before it was left to the next column, it goes there too. Chromium leaves its first lines behind instead.

Balancing starts from the lowest float as well as from the text.

Two older defects in the same documents: a flex or grid item over the columns of two pages kept the height of all of its lines, so its frame had pages of its own (`RowsOverColumns.BeginWith` puts its bottom back to its top), and a line wrapped beside a right float without room for the word stayed there, while beside a left one it moved below.

With both of these a multi-column container that holds a float in a table cell loses no words any more, so it is divided into columns like any other (#1884). A sweep of 1,152 documents (both sides, three widths, four heights, with and without text in the float, before and after it) finds every word once.

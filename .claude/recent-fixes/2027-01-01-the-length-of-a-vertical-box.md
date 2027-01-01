# The length of a vertical box

Along its lines a vertical box behaves as a horizontal one does in width: it has a stated length, takes that of its container, or is as long as its content. The third case was the one without an owner. Each engine had its own answer, and columns, flex lines, grid tracks and percentages took the page or zero. `CssBox.VerticalExtent.cs` now states the length before the content is laid out (`StateInlineExtentOf`), and a box that is as long as its content is laid out twice when something in it depends on the result: once against the room it may take, once against what the first pass used.

That second pass is skipped where nothing can change, for a box of one block of plain lines without floats. Percentages in the second pass are of the length the first one found, as in Chromium, although CSS calls them cyclic.

`FragmentRegion.Contains` asked that a box overlap the page in both directions. A word longer than its vertical column overlaps the strip across the lines and may begin beyond it along them, so it was in no fragment. Relaxing the test for every rectangle made the captions of tables without rows vanish from the page although the fragment tree held them: a box without height that counts as contained is emitted as a line, and the painter does not descend into a line. Only a rectangle with a height passes the relaxed test.

`clear` looked at the floats the block itself had placed. The floats of an earlier block are now found as the lines beside them find them, by walking back through the formatting context (`DomUtils.VerticalFloatsBefore`), and placing a float asks the same question.

Not copied: Chromium puts the box of a vertical multi-column container further by the end margin of its last block.

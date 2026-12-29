# Lines beside a float are shortened by its margin box

**Before:** a line was beside a float when its top was level with the float's border box. A line level with the `margin-top` had its full length, and one level with
a negative `margin-bottom` was still short.

**Now:** the margin box counts (CSS 2.1 section 9.5), up to the page boundary. Text can wrap differently beside floats with vertical margins. Words that a negative margin
lets over a float are painted over it. In columns, a line with no room beside or below a float goes to the next column or page with the float.

**Checked:** `LinesBesideTheMarginBoxOfAFloatTests`, `WordsAroundFloatsKeepTheirRoomTests`, and printed pages beside Chromium's. The test
`LineBelowACrowdingFloat_WithNegativeMarginBottom_ClearsItsBorderBox` asked for the border box and is now `…_BeginsAtItsMarginEdge`. To get the old wrapping: use
`padding` or `position: relative` for the space above the float in place of `margin-top`.

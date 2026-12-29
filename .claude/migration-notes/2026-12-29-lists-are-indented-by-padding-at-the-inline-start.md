# Lists are indented by padding at the inline start

**Before.** The user-agent style sheet indented `ul`, `ol`, `dir`, `menu` and `dd` with `margin-left: 40px`, and the margin of a marker was `margin-right: 5px`. A list with `direction: rtl` was indented on the left, with its markers at the left end of the page and none of the room for them on the right. `ul { margin: 0 }` took the indent away and put the markers outside the list, and `ul { padding: 0 }` left it.

**Now.** The HTML Standard's rendering section (lists): `padding-inline-start: 40px` for `ul`, `ol`, `dir` and `menu`, `margin-inline-start: 40px` for `dd`. The markers of a right-to-left list are on its right, and their text is in display order (`.1`). A document that resets only the margin of its lists keeps the indent, one that resets only the padding loses it, as in browsers; one that resets both, or neither, and runs left to right is unchanged. A background or border on a list now reaches over its markers.

**Also.** A box whose `display` is not `list-item` has no marker: `li { display: inline; list-style-position: inside }` printed one. The box of generated content (`::before`, `::after`) that holds padding or a border is as wide as both: the horizontal ones were left out of its background and border.

**Checked.** The rule was in the first commit of the engine (`2beb0d7f`) and in every version of the sheet since; the history of this fork does not hold the release tags.

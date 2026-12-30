# Items over several grid tracks

An item over several columns gave what it needed to every content-sized or flexible column in equal parts, and one over several rows gave all of it to the last row. A
heading over the whole of `grid-template-columns: auto 1fr` therefore made the first column 143pt wide instead of 8.5pt, and a tall picture beside two rows stretched only the second.

The columns now follow css-grid-2 sections 12.5 and 12.5.1 with one small class per column (`GrowingColumn`: the least, the most, and the largest share asked for). The items go
in groups: by the number of columns they are over, and those over a flexible column last. Everything a group asks for is planned before any of it is applied, so nothing
depends on the order of the items. The rows have the same rule in `PlanGrowthOfSpannedRows` with one size per row, because the engine measures a row's content only once.

Three things that follow from the specification and are easy to lose again:

- A measured grid (the narrowest and widest a table cell or float may give it) keeps its flexible columns at their base for the min-content width (section 12.7.1). A table with a grid
  of `fr` columns in a cell was wider than the page because the widest heading was counted as unbreakable room.
- `fit-content(L)` has the `auto` minimum. Two tests stated that it cuts a `width: 200pt` item to 50pt; Chromium has 200pt there, and the tests now use a scroll container.
- The automatic minimum of an item is no more than a stated maximum of its track (section 6.6), so the content sticks out of `minmax(auto, 40pt)`.

Chromium does not keep section 12.7.1 for `1fr 1fr` with an item over both; the engine does. Items stretched in a row lower than their content still keep the content's height.

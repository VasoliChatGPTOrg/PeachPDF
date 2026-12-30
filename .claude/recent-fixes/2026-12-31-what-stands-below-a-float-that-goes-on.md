# What stands below a float that goes on on the next page

A table with no room beside a float is placed at the bottom edge of the float (`PlaceBesideFloats`). Where the float went on over the foot of the page that place is on the next one, and the table engine,
still in the pass of the page before, took it back to the top of that page: over the rest of the float. Other blocks got the break before them from `PlaceAndSizeBlockChild`, but only where the float was a
sibling of theirs. As the first child of a wrapper a cleared paragraph began at the top of the page and a block of its own formatting context was lost.

`CssBox.RequestBreakBelowFloats` asks for the break in both cases now, and `IsBelowAFragmentedFloat` finds the float anywhere before the box in its formatting context. The gap the float leaves is a break
point of its own (css-break-3 section 3.1, class C), so `EarlyBreak.NamesAPropagatingBreakBefore` no longer hands the break of a first child on to the block around it: its border begins on the page it is on.

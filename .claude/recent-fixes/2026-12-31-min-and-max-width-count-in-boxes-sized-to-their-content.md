# `min-width` and `max-width` count in boxes sized to their content

The walk that measures intrinsic widths (`GetMinMaxSumWords`) carries one running line through a whole subtree and folds a child's stated `width` in afterwards. The child's
limits were folded in only together with that width, so `<td><div style="max-width:60pt">…` or a floated figure with a limited caption was as wide as the unlimited text.

- `CssBox.MeasureWidthContribution` is now the one place that turns a box into its contribution (css-sizing-3 section 5.1): stated width or content, then the limits. Flex rows and
  wrapping columns, floats, inline-blocks and grid items ask it; each had its own copy with other omissions.
- A block with a definite limit is measured on its own and competes as one line of that width. All others stay in the flat walk, which is what keeps nested documents linear.
- The margins of a block travel in the decoration its lines inherit instead of in `marginSum`, which only the widest width read. The narrowest width of a cell was short by them.

Grid items: a percentage counts as `auto` in the contribution and refers to the area itself, not to what the item's margins and edges leave of it. A picture stretched to its rows gets
its width from them, so the columns are sized a second time (css-grid-1 section 12.1); `TakesItsWidthFromItsRows` keeps every other grid at one pass.

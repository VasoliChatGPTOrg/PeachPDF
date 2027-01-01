# `aspect-ratio` gives a width as well as a height

## Before

- A block in normal flow, a float, an inline-block and a flex or grid item with an `aspect-ratio` and a `height` were as wide as the room or their content, and
  `min-height` and `max-height` did not touch their width.
- A box whose height came from its ratio was not made higher by text that needed more room; the text ran over what followed.
- An `<svg>` with a `viewBox`, no size of its own and a width in percent was not printed in a float, an inline-block, a table cell or a flex item.
- `max-height` of a flex item in a column of automatic height did not count in the height of the column.
- A percentage `max-height` of a flex item in such a column left the item no room, and what followed was printed over it.
- A picture with a percentage width in an `inline-flex` box was printed less than 1pt wide.

## Now

- The width follows the height through the ratio in all of them, within the limits of both, and is no less than the content unless the box scrolls or states
  `min-width`.
- Such a box grows with its content unless it scrolls or states `min-height`.
- Such a drawing counts as 300px wide where the size of the box is that of its content, as in browsers.
- `max-height` counts, and a percentage of an unknown height is none.
- The picture is as wide as its percentage says.

## Checked

Places of 94 documents measured in Chromium (`SizesOfAnAspectRatioTests`, `AspectRatioOfFlexAndGridItemsTests`, `SvgWithOnlyAViewBoxTests`).

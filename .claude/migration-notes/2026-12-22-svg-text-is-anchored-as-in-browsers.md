# SVG text is anchored as in browsers

- `text-anchor` is inherited, so it can be stated on a `<g>`, on the `<svg>` or on a `<text>` whose lines are `<tspan>` elements with an `x` of their own. A drawing that had one there without an effect changes: its labels are now centered or end at their `x`.
- With `direction="rtl"`, `text-anchor="start"` is the right end of the text and `end` the left one. A drawing that used `end` to have such text end at the right has to say `start`, or nothing.
- The width of anchored text has the kerning and the ligatures of its letters in it, and a line that is a `<tspan>` of its own no longer begins with a space.

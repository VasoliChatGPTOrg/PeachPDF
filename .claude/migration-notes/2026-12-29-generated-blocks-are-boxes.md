# Generated blocks are painted and sized as blocks

Before: the background and border of a `::before`/`::after` with `display: block`, a float or `position: absolute` were drawn round its text, one piece for each line,
whatever `width` and `height` said. With `display: flex` or `grid` the text was missing.

Now: they are those of its border box, as for an element with the same style. A block without a `width` is as wide as its container, so a background that used to
end with the text goes to the edge. Use `display: inline-block` or `width: fit-content` for the former look.

Checked: `GeneratedBlockBoxTests`, and the change to `FragmentEmitterTests.BoxOwningItsOwnLines_IsNotTreatedAsAnInlineSlice`, which now finds one rectangle.

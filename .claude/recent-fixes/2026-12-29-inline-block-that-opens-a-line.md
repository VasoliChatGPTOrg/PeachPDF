# An inline-block without a width is fitted on its line as one box

An `inline-block` whose content fits one line inside it is flowed into the lines of its parent. With a declared width it was measured before that, and the line was closed
when it did not fit. With no width it was left to its words: the first word that did not fit opened the next line, and that line had no room for the margin, border and
padding the box has above its text, so the box was drawn over the line above. A box of several words was also cut between two of them. Both kinds are now measured first
(`ResolveAtomicInlineBlockWidth`), unless white space does not permit wrapping.

The rectangle of such a box is also extended by the leading of its own `line-height` before the line is aligned (`ExtendInlineBlockRectanglesToLineHeight` in
`FinalizeLineBoxes`), not after it. The leading is a part of the margin box the extent of the line is taken from (CSS 2.1 §10.8.1). Done after, two lines of boxes with a
`line-height` larger than the font touched or overlapped by half the leading.

# A line is put in order with its spaces and boxes

`ApplyBidiReordering` took the words of a line by their own levels, reversed the runs and then guessed for every gap which of the two words it belonged to. A line has more in it than words, and each of the
other things has a level of its own:

- **The spaces.** In a right-to-left line the year and the Latin word of `1781 Kritik` are both of level 2 and the space between them is of level 1: two runs, with the year on the right. By the words
  alone they were one run, read from the left. The space beside a Latin phrase went to the wrong end of it, so two words stood together. The same goes for two numbers in a row and for two isolates.
- **Images, drawings, formulas, form controls, inline blocks, inline tables and inline flex boxes.** Each is one neutral character of the paragraph. They had the level of their own `direction` or none,
  stood up to 100 pt from their place and turned the order of the words around them. An inline block with several words had them reordered with those of the line around it.
- **The margins, borders and padding of an inline box** that is split by the reordering: the left ones belong beside the word of the box that is seen furthest left (CSS 2.1 §8.6), not the first one.

`CssBidiParagraphResolver` now keeps the level of what stands between two words (`CssBox.SeparatorLevels`, `CssRect.SeparatorLevel`) and that of a box (`CssBox.PlaceholderLevel`), and `LineReordering`
lays the line out once more from its left, words, boxes and spaces taking turns, each with the width the flow gave it. Horizontal lines and columns use the same code. What else came with it:

- **A justified line with a box on it.** Only the words were moved apart, so the box stayed where it was and the next word was up to 50 pt away from it, in left-to-right text too. `ApplyJustifyAlignment` goes
  through the same items (`LineItemsOf`), and the spaces before and after a box are justification opportunities.
- **An `inline-flex` box filled from the right** (`direction: rtl`, or `row-reverse`) has no width of its own when its items are placed. They were placed at the right edge of the line, and stayed there when the
  box had shrunk to them, past the edge of the page or over other text.
- **Columns.** The space after an inline element was lost (`to <i>abc</i> hi` read `to abchi`), a space at the end of a column took room, so the column broke one word early, and the padding of a box
  at the start of a column was moved out of it. In a right-to-left `sideways-lr` column the Latin words were up to 100 pt off.
- **The page number after a `leader()`.** Text beside a leader had no levels at all and was reversed as a whole in a right-to-left paragraph: `17` was printed as `71` in a table of contents.
- **The space glyphs** that are written for the reader of the text (`FragmentPainter.PrecedingWordEdge`) are in the gap they stand for, also where the direction changes.

**Traps.** A line item is a word or a box with lines of its own; the words of such a box are listed by the line around it as well (`IsAtomicLineUnit`), so go through `LineItemsOf` and not through `Words` when
something is moved along a line, and move a box with `MoveAlongTheLine`. A space at the end of a line has the level of the paragraph (rule L1) and takes no room (css-text-3 §4.1.2).

**Evidence.** 139 lines in Liberation Sans, horizontal and in columns, printed and compared glyph by glyph with Chromium 158: every glyph stands within 0.1 pt of its place in the line there, but for up to 0.6 pt in columns
with padding, in a formula and in an override, one column with `text-orientation: upright` (a space is as wide as in horizontal text there), and four lines with a synthesized bold, whose glyphs are drawn twice and
were not compared. Before, 100 of them were more than 0.6 pt off.

Tests: `LineReorderingTests`, which shows every line as a picture; `CssBidiParagraphResolverTests`. The levels themselves: [2026-12-22-isolates-are-resolved-as-their-control-characters.md](2026-12-22-isolates-are-resolved-as-their-control-characters.md).

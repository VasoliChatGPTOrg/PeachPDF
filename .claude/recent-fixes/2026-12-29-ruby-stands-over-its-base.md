# Ruby annotations stand over their base

`rt` was ordinary small text after the base, so 漢かん字じ was read as one word of the line. `DomParser.WrapRubyColumns` now puts every base and its annotation into an anonymous
`inline-block` (`CssBox.IsRubyColumn`), and `CssLayoutEngine.Ruby.cs` arranges the two once the ordinary layout has measured them.

**The column has the height of its base.** The annotation overflows it upwards. If it were part of the height, every line with an annotation would be higher than the others, and Japanese books
set `line-height` so that it is not. What the space above the line does not hold is added to the line (`before`), except what the line above leaves free, and except above the first line of a
page: there the line goes down, or the annotation would be drawn in the margin.

**An annotation belongs to the page of its base**, not to the page its own coordinates fall on (`RubyRiseOf` in the emitter). Without it an annotation of the first line was claimed by the page before. Its letters may reach a little below a tight line, which is not taken for a box that the foot of the page cuts (`IsInSlicedContent`): both pages drew the last ruby of a page.

**Overhang is a negative margin** of the column (`LetRubyOverhang`), and is taken back at the start and end of a line. Punctuation is kept with the base as with a character
(`GluedRunLengthAfter`, css-text-3 section 5.1): a column is an atomic inline, and there is a break opportunity on both sides of one otherwise.

Not done: dividing a base between lines, `rtc`. See the accepted gap.

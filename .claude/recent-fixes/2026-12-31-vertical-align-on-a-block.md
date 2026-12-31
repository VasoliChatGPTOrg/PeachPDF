# `vertical-align` on a block moves nothing

`EffectiveVerticalAlignOf` walks from the text up to the box that has the style. For text directly in a block that is the block itself, whose value was then applied to its own lines: `p { vertical-align: top }` drew the
words at the top of the line box, without the leading above them. Only the cell and the inline-block were left out. The owner of the line is now left out whatever its `display` is: its value says how it sits in the line of
its parent, and a block sits in none (CSS 2.1 section 10.8.1).

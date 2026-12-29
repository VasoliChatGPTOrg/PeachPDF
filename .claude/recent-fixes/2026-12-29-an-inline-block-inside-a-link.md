# An inline-block with lines of its own inside an inline element

`<a>text <span style="display:inline-block">…</span></a>`: aligning the line moved the inner box as itself and once more with the element around it, so it stood above or below the line; and the element's
background, border and underline left it out. The line now moves each box with lines of its own once (`IsAtomicLineUnit`), and `CoverAtomicLineUnits` extends the rectangles of the elements around it, at the
height of their own text, as browsers do. `InlineBlockInsideAnInlineElementTests`.

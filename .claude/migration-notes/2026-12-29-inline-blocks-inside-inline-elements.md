# Inline-blocks inside inline elements, and at the top of a page or column

**Before:** an `inline-block` with lines of its own inside a link, `<b>` or `<u>` stood off the line and outside the element's background and underline. One that began the first line of a page or column could be left on the page before, drawn on both, or missing.

**Now:** it is on the line, the element's background, border and underline reach around it, and it goes to the next page or column with its line. Pages can break one line earlier than before.

**Checked:** `InlineBlockInsideAnInlineElementTests`, `InlineBoxesAtAPageOrColumnEdgeTests`.

# `vertical-align` and pictures of generated content

**Before:** `vertical-align` on `::before`, `::after` and `::first-letter` did nothing. Text with `top`, `bottom`, `text-top` or `text-bottom` was aligned by its letters, without its line spacing. `content: url()` was drawn
20 by 20 units unless the box had a size, and cut at that; pictures in a list with strings were not drawn, in page margin boxes either. `list-style-image` was drawn in a square as high as the text, and cut at that. `content: "x" / "text"` was
dropped. A tall `::marker` before an item that begins with a paragraph went over the line above.

**Now:** the property works on the pseudo-elements, and text is aligned by the box of its `line-height`. A picture in `content` or `list-style-image` has its natural size, on the baseline, and the line makes room for it: give a
large picture a smaller file, an SVG with a size or a `background-image` where the old size is wanted. The text after the slash is not shown.

**Checked:** `GeneratedContentInALineTests`, `MarginBoxRendererImageTests` and `BaselineAlignmentLayoutIntegrationTests`; the lines of about 200 small documents against Chromium.

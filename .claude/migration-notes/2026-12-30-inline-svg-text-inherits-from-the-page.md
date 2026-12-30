# Text in an inline SVG looks like the text around it

**Before:** text without a `font-family` was in the library's default font whatever the page used, and never bold, italic, spaced or right to left because of the page. In an SVG image text without a
`font-size` was 11 units.

**Now:** it inherits these from the element the `<svg>` is in. To keep a figure apart from the page, give the `<svg>` its own `font`. In an SVG image the size is 16.

**Checked:** three pages of figures (fonts on the svg, a group, the text and in style sheets; direction, vertical text, letter case, spacing) against Chromium.

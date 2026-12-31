# Multi-column text: boxes that avoid breaks, and headings

**Before:** balanced columns divided a table row, list item or box with `break-inside: avoid` when an even share of the text was lower than it, and a heading stayed alone at the foot of a column when a
figure, a box that avoids breaks, a flex row or a grid followed it.

**Now:** balanced columns are at least as high as the highest box that must not be divided, and a heading begins the next column with what follows it. Columns that end on a later page are balanced there.

**Checked:** 60 random documents in two columns against Chromium: 51 alike as pictures, 47 before.

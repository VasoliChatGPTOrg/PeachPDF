# Floated pictures in indented paragraphs

**Before:** a picture with `float` or `display: block` was drawn to the right by the `text-indent` of the text around it, and a floated one lower by its own top margin.

**Now:** it is drawn where its box is, and the text beside it no longer runs into it.

**Checked:** `PictureLaidOutForItselfTests`, and pages beside Chromium's.

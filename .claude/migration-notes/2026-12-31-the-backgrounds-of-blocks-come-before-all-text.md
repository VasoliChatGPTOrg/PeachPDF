# Text that runs over its block is no longer covered by the next block

**Before:** where text ran over the edge of its block (`height`, negative margins), the background of the block after it covered the text.

**Now:** the backgrounds and borders of all blocks of a stacking context are painted first, then the floats, then the text, as in browsers. On such a page the fills of
several blocks follow each other in the content stream before any text. The text itself is in document order also on pages with floats beside it; it was
in the order of the painting passes there.

**Checked:** 34 samples against Chromium.

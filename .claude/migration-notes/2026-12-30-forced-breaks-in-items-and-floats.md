# Forced breaks in flex and grid items and in floats

**Before:** after a `break-before: page` inside a flex or grid item, the content that follows the container was printed on the page before, beside or under the part the break left there. In a table cell the rows after it were too. In a float at the start of the document the break could be lost.

**Now:** what follows is under the part that goes on.

**Checked:** `ForcedBreaksInItemsAndFloatsTests`.

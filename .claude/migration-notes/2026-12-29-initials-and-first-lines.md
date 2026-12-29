# Initials, first lines and tight line-height

**Before:** `.opening p::first-line` (any selector with a combinator, also before `::selection`) applied to every element. A page held one line fewer when only the letters of
its last line, taller than their `line-height`, crossed the foot, and marks above the letters of a page's first line were cut off. An initial could go to the next page
without the lines beside it.

**Now:** the whole selector has to match. A line goes to the next page when its line box does not fit; text with a `line-height` lower than the font can have one line more per page. The
lines beside an initial go with it. `section::first-line` and `section::first-letter` reach the paragraph the section begins with, dashes and the punctuation after a letter are part of it,
a floated first letter is as high as its `line-height` says, and `cap` and `ex` are measured from the letters of a font that records no height for them.

**Checked:** `FirstLettersAndFirstLinesTests`, `InitialsAndFirstLinesAcrossPagesTests`, and printed pages beside Chromium's. The test
`BlockBoundary_DoesNotSplitIntoNestedBlockDescendant` asked for the text after the nested block and is now `…_TheFirstLetterIsThatOfTheBlockItBeginsWith` (css-pseudo-4 §2.1.1).
A stylesheet that relied on a `::first-line` rule applying everywhere needs the selector without the ancestors.

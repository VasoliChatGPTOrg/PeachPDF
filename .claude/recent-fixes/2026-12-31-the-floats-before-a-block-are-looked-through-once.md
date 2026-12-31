# The floats before a block are looked through once for all its lines

The lookups for the floats beside a line (`DomUtils.GetLastLeftIntersectingFloatBox`, `GetLastRightIntersectingFloatBox`) are made for every word, twice for the top and
the foot of the line, and each looked through every float before the block. A book with an initial or a picture in every paragraph took time by the square of
its length: 375 such paragraphs 4.4 s, 750 12.3 s, 1500 50 s. With `FloatsBeforeTheLines` it is 2.5, 3.2 and 5.4 s.

The walk from the block whose lines are laid out upwards gives the same floats for all its lines, as nothing before the block moves meanwhile. The list keeps
those that reach below the first line asked for, in the order of the walk, so both lookups find what they found. The part of the walk inside the block (a float in an
earlier inline box) is still made each time. With relative offsets the list belongs to one frame (`RelativeChainOffset`), not to one reader: keyed by reader it was
collected again for every other word.

Two more costs of the same kind were in the lines of one long paragraph: `BubbleRectangles` and `HasInlineRelativeBox` went through all the boxes of the block for each
line. The first starts from the words of the line now, the second is asked once. A paragraph of 8000 inline boxes: 24.3 s before, 7.4 s now.

A right float that hangs out of an earlier formatting context (`display: flow-root` with a `height`) no longer narrows the lines after it; the lookup for left floats
stopped at such a box already.

Checked: the words of 2068 sample and random documents are in the same places as before. Tests: `FloatLayoutRegressionTests`.

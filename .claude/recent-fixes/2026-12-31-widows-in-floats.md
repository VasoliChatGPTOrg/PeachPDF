# Widows in floats and absolutely positioned boxes

A float or an absolutely positioned box is filled page by page by a loop of its own (`CssBox.LayoutBlockChild`), inside one pass of the page around it. A paragraph in it that asked for more lines on its
last page (`RequestWidowsRewind`) asked the pass around the float, whose record does not name the paragraph, so nothing was done. The loop now opens a list of requests for each of its passes, with the
record that pass is entered with, and runs a pass again itself.

The lines before the break are counted by their tops now. By their bottoms, a line that is kept although it reaches over the foot by less than half a point counted for the next page, and a paragraph of two
lines went there whole.

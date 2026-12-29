# Initials and first lines as books set them

Paragraphs with a floated first letter, `initial-letter` and a first line in small capitals were printed beside Chromium's, and 800 random ones were checked for
words that no page draws or two draw (57 before, none now).

**The first line.** Words are cut for synthesized small capitals only while they are on the first line (`CutWordsForFirstLineCaps`), and put together again
(`BeforeFirstLineCaps`) when they leave it. A part made of a word that waits for the next column waits too: without the flag the column's snapshot took it at 0,0.
`GetPseudoSubjectRules` asked only whether a selector *ends* in `::first-line`, so `.opening p::first-line` styled every paragraph; the walk over the other compounds is now
`CompoundsBeforeTheLastMatch`, shared with the ordinary match. It holds for `::selection` and `::highlight()` too.

**Which page a letter is on.** Four places took the page of a line from the top or the bottom of its *ink*. With a `line-height` lower than the font the ink reaches
over both ends of the line: a letter at the top of a page belonged to the page before as well, and a line that fits a page was moved off it. All four ask the line now
(`CssRect.TopWithinLine`/`BottomWithinLine`, `InkRiseAboveOwnLine`). The bottom is that of the whole line, not of the word's inline box alone: a large word beside
small ones makes the line deeper than either.

**The page's clip.** It is there for boxes sliced over pages and also cut the mark of "Š" on the first line. `FragmentPainter.PageEdges` takes it off for one word when its
line is on the page and no other clip is in effect; words in a row share the change, as every one begins the text anew in the output. Extending the clip for the whole page would show the slices of the neighbouring page.

**A raised letter** is a float with a negative margin. Its line box was as high as its font and began above the page the text was on, and the float code moved
it there once more. The line box is now the letter's cap height. For a hand-made initial with a small negative `margin-top`, `CssLineBox.TopForItsPage` says that the
page is that of the float's margin box.

**The lines beside a letter** are counted into `OrphansOf`, so the letter does not go to the next page without them. The same count gave balanced columns a floor: the
even share of a short rest could be lower than the padding and the first line of the paragraph at its head (`HeightForItsFirstLines`), and the column showed the padding alone.

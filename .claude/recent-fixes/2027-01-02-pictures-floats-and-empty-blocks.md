# Pictures as blocks, blocks beside and below floats, empty blocks

- A picture with `display: block` is an inline box in a generated block. `GiveToTheBlockAround` (`DomParser`) gives the block its margins, `clear` and `column-span`: they
  were ignored on the inline box, and its margins did not collapse. Beside a float the block is as wide as its container and only the picture keeps clear, so
  `FindRoomForThePicture` leaves the place in `PictureLeftBesideFloats` and the line of the block begins there. Not for a picture that floats itself, which has such a block too.
- `KeepsClearOfFloats` is the one test for what stands beside a float and not behind it. A box of another writing mode than its parent is a formatting context
  (`EstablishesIndependentFormattingContext`); vertical children are placed by the floats before them along the lines, and a vertical table once its cells are laid out.
- A block that floats push down has a place for a break above it: `FloatsPushItBelowTheTopOfItsContainer` stops `AnchorForBreakBefore`. Without it the container, which
  begins above the float, was asked to move, could not, and the block was cut at the foot.
- `MayHaveClearance`: the margin of a first child with `clear` was never in the group of its parent, also with no float in its way.
- The extent of a line counts the margin box of a picture, `text-top` and `text-bottom` the font of the parent.
- A line with a picture nearly as high as the page: `BlankBetweenLines` measured from the top of the line box and took the picture's own room for a blank, and widows moved
  a paragraph that began its page already. That left an empty page and two lines over one another.
- Empty blocks: `FoldOwnAdjoiningBlockEndMargins` stopped at an empty last child, so the margin of the one before it was added. `LastChildWithContent` walks on. An empty block
  put in its place by a break or by clearance (`IsEmptyInItsOwnPlace`) has the margin at its top above that place, which `AdjoiningMarginSet.Above` takes off again.
- An empty list item gets a generated line (`GiveAnEmptyListItemALine`) in the parser, so paging needs nothing of its own. The word stands for an empty inline, so a second run of
  the pass adds none.
- Different from Chromium on purpose: pages are not scaled down for content that is too wide; a break on an inline element is honored; the 3 points of descent under a picture as high as the page do not
  go to the next page alone; margins of an empty block in an empty list item are not taken twice; a small block without text does not make its item as high as the marker's line.
- Random documents with pictures that print each word where Chromium does: 149 to 186 of 300, 269 to 279 of 291 and 273 to 278 of 320. Those without pictures are unchanged (435 of 700).

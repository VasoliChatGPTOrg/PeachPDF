# Pictures as blocks, blocks beside and below floats, empty blocks and list items

## Before

- `clear` and `column-span` on a picture with `display: block` did nothing, its margins did not collapse, and beside a float it stood below it or was centered over the whole width.
- A block that began below a float and did not fit the page was cut at its foot, and a block with `break-inside: avoid` left the picture that floats in it on the next page alone.
- Blocks with another `writing-mode` stood behind floats.
- A picture or `inline-block` as high as the page was cut where it stood. One nearly as high, with margins, left an empty page and printed two lines over one another.
- The margins of an empty block at the end of a block, at the top of a page or below floats were added to those around it.
- An empty list item had no height, so its number was printed over the next one.

## Now

- These stand where browsers put them. A picture as high as the page or higher begins a page.
- Documents with such pictures, empty paragraphs or empty items can have other page breaks than before.

## Checked

60 cases in `PicturesBesideFloatsTests`, `PicturesInALineTests`, `VerticalBlocksAndFloatsTests`, `PicturesAsHighAsThePageTests`, `BlocksBelowFloatsAtTheFootTests`, `EmptyListItemsTests` and
`MarginsOfEmptyBlocksTests`, measured in Chromium; 44 of them fail without the change.

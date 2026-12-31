# Pictures in a `content` list

A `content` list with a `url()` was either the one picture, which was the generated box's own word (20 by 20 unless the box had a size), or text without the pictures. The items are now boxes in the generated box
(`CssContentEngine.SetPartsOfTheContent`): an anonymous box with a `ContentImage` for each picture, one with text for what stands between. A page number or a named string found after layout changes the text of those boxes.
An element, a `::marker` and `list-style-image` keep the picture as their own word, measured as an `<img>`'s is. A lone gradient has no natural size and still fills the generated box.

A page margin box, which has no boxes, draws the list as one line (`MarginBoxRenderer.DrawParts`); a picture has the place of a U+FFFC in the text, so the bidirectional algorithm orders it with the rest.

The word of a marker is laid out after the item's content, so the first line asks for its height beforehand (`OutsideMarkerExtentOf`), also when that line is in a block the item begins with.

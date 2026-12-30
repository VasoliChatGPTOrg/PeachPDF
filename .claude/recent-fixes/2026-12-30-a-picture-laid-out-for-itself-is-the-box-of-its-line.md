# A picture laid out for itself is the box of its line

A floated `<img>` or `<svg>` runs the inline flow over itself: its block and the owner of its one word are the same box. Two rules made for a picture among text applied
to it. `GetLineTextIndent` gave it the `text-indent` it inherits, so in a book whose paragraphs are indented every floated picture was drawn over the text beside it
(also a `display: block` one, whose wrapper inherits the indent). And the picture's line was sized and aligned by the picture's margin box, although those margins are
outside the box that owns the line, so it was drawn lower than its box by its top margin.

The box had the right place in both cases, and the tests asked for the box. `PictureLaidOutForItselfTests` asks where the picture's word is, which is what is painted.

# A stretched operator of a formula is read from the page

An operator stretched with the font's MATH table (an arrow over a letter, a tall bracket, a large sum, the sign of a root) is drawn by glyph index and had no
text: search and copying gave U+200B for each of its parts. With a font without a MATH table the same operator is ordinary text, so whether it was found depended on
the installed fonts.

`MathBox.Text` now holds the operator for `MathPaintKind.Glyphs` too, and `MathRenderer` gives it to the one glyph nearest the baseline. `CharacterMapInfo.AddPlacedGlyph`
returns a code per glyph and text, since the part that lengthens an arrow is drawn several times and only once for the arrow. The sign of a root is drawn before what is
under it.
